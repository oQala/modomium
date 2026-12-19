#!/usr/bin/env python3
"""Translation tables of the mod's UI (Modomium/Lang/<game language>.json), checked against the C# source.

Texts to translate are read from Modomium/**/*.cs (by lang_csharp.py): the first argument of L.T( and L.N(, of new SettingLabel(,
and of new ConfigDescription( when it carries a SettingLabel. It must be a string literal (several joined with +
allowed). "// i18n: ..." comment lines right above the line holding the call are shown to translators.

  lang.py check [--strict]       errors in the source or in a table fail (tools/build.sh runs it before compiling)
  lang.py template <language> [--all]
                                 numbered list of the texts the language still lacks (all of them with --all)
  lang.py import <language> <file>
                                 reads the numbered translations of a filled template into Lang/<language>.json

Translated languages: the game's officially supported ones (LANGUAGES); any other game language shows the English
texts. --strict (release) also requires a table for each of them. Python 3 standard library only.
"""
import argparse
import hashlib
import json
import os
import re
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))  # python3 -I leaves the script's folder out
from lang_csharp import scan_file  # noqa: E402

# Languages officially supported by the game but English (the source language: no table), by their Localization names
LANGUAGES = [
    "French", "Italian", "German", "Spanish", "Russian", "Turkish", "Polish", "Portuguese_Brazilian", "Chinese",
    "Chinese_Trad", "Japanese", "Korean", "Ukrainian",
]
FRENCH = re.compile("[àâäçéèêëîïôöùûüÿœæÀÂÄÇÉÈÊËÎÏÔÖÙÛÜŸŒÆ«»]")
TAG = re.compile(r"<[^<>\s][^<>]*>")
ITEM = re.compile(r"\{\d+(,-?\d+)?(:[^{}]*)?\}")


class Entry:
    def __init__(self, text):
        self.text = text
        self.places = []
        self.notes = []
        self.formatted = False


# ---- Source model ---------------------------------------------------------------------------------------------------

class Source:
    def __init__(self, root):
        self.root = root
        self.entries = {}
        self.errors = []
        for path in sorted((root / "Modomium").rglob("*.cs")):
            if {"bin", "obj"} & set(path.relative_to(root).parts):
                continue
            scan_file(path, path.relative_to(root).as_posix(), self.add, self.errors.append)

    def add(self, text, where, notes, formatted, kind):
        if FRENCH.search(text):
            self.errors.append(f"{where}: this text looks French; write it in English")
        items = placeholders(text)
        if kind == "T" and formatted != bool(items):
            self.errors.append(f"{where}: " + ("arguments given but no {0} in the text" if formatted
                                               else "{0} in the text but no argument given"))
        elif kind != "T" and items:
            self.errors.append(f"{where}: {items[0]} in a text that {kind} never formats")
        entry = self.entries.setdefault(text, Entry(text))
        entry.places.append(where)
        entry.notes += [n for n in notes if n not in entry.notes]
        entry.formatted |= formatted

    def keys(self):
        return list(self.entries)

    def set_id(self):
        return hashlib.sha1("\n".join(self.keys()).encode("utf-8")).hexdigest()[:12]


# ---- Text rules ------------------------------------------------------------------------------------------------------

def placeholders(text):
    """Sorted format items ({0}, {1:0.0}...) of a text; '{{' and '}}' are literal braces."""
    return sorted(m.group(0) for m in ITEM.finditer(text.replace("{{", "").replace("}}", "")))


def format_ok(text):
    """True if string.Format accepts the text (escaped braces, well-formed items only)."""
    rest = ITEM.sub("", text.replace("{{", "").replace("}}", ""))
    return "{" not in rest and "}" not in rest


def mismatch(entry, translation):
    """Why a translation does not fit its English text, None if it does."""
    if not translation.strip():
        return "empty translation"
    if placeholders(translation) != placeholders(entry.text):
        return f"format items {placeholders(translation)} instead of {placeholders(entry.text)}"
    if sorted(TAG.findall(translation)) != sorted(TAG.findall(entry.text)):
        return f"tags {sorted(TAG.findall(translation))} instead of {sorted(TAG.findall(entry.text))}"
    if entry.formatted and not format_ok(translation):
        return "stray { or } (write {{ or }} for a literal brace)"
    return None


# ---- Tables ----------------------------------------------------------------------------------------------------------

def lang_dir(root):
    return root / "Modomium" / "Lang"


def read_table(path):
    """Ordered {english: translation}; raises ValueError on a malformed file."""
    def pairs(items):
        seen = {}
        for key, value in items:
            if key in seen:
                raise ValueError(f"key repeated: {key!r}")
            seen[key] = value
        return seen
    try:
        table = json.loads(path.read_text(encoding="utf-8"), object_pairs_hook=pairs)
    except json.JSONDecodeError as e:
        raise ValueError(str(e))
    if not isinstance(table, dict) or not all(isinstance(v, str) for v in table.values()):
        raise ValueError("expected an object of strings")
    return table


def check_table(source, path):
    errors = []
    name = path.stem
    if name not in LANGUAGES:
        return [f"{path.name}: not a translated language (names: {', '.join(LANGUAGES)})"]
    try:
        table = read_table(path)
    except ValueError as e:
        return [f"{path.name}: {e}"]
    missing = [k for k in source.keys() if k not in table]
    extra = [k for k in table if k not in source.entries]
    for key in missing[:10]:
        errors.append(f"{path.name}: missing {key!r} ({source.entries[key].places[0]})")
    if len(missing) > 10:
        errors.append(f"{path.name}: {len(missing) - 10} more missing")
    for key in extra:
        errors.append(f"{path.name}: {key!r} is no longer in the source")
    for key, value in table.items():
        problem = mismatch(source.entries[key], value) if key in source.entries else None
        if problem:
            errors.append(f"{path.name}: {key!r}: {problem}")
    if missing:
        errors.append(f"{path.name}: complete it with: tools/lang.py template {name}, then import")
    return errors


def command_check(source, strict):
    errors = list(source.errors)
    tables = sorted(lang_dir(source.root).glob("*.json"))
    for path in tables:
        errors += check_table(source, path)
    if strict:
        present = {p.stem for p in tables}
        errors += [f"no table for {name} (Modomium/Lang/{name}.json)" for name in LANGUAGES if name not in present]
    for message in errors:
        print(f"lang: error: {message}", file=sys.stderr)
    print(f"lang: {len(source.entries)} texts, {len(tables)} tables ({', '.join(p.stem for p in tables) or 'none'})"
          + (f", {len(errors)} errors" if errors else ""))
    return 1 if errors else 0


# ---- Template and import ---------------------------------------------------------------------------------------------

def escape(text):
    return text.replace("\\", "\\\\").replace("\n", "\\n")


def unescape(text):
    out, i = [], 0
    while i < len(text):
        if text[i] == "\\":
            code = text[i + 1:i + 2]
            if code not in ("n", "\\"):
                raise ValueError(f"unknown escape \\{code} (only \\n and \\\\)")
            out.append("\n" if code == "n" else "\\")
            i += 2
        else:
            out.append(text[i])
            i += 1
    return "".join(out)


def check_language(name):
    if name not in LANGUAGES:
        raise SystemExit(f"lang: {name!r} is not a translated language (names: {', '.join(LANGUAGES)})")


def existing_table(source, name):
    path = lang_dir(source.root) / f"{name}.json"
    if not path.exists():
        return {}
    try:
        return read_table(path)
    except ValueError as e:
        raise SystemExit(f"lang: {path.name}: {e}")


def command_template(source, name, everything):
    check_language(name)
    table = existing_table(source, name)
    keys = source.keys()
    todo = [k for k in keys if everything or k not in table or mismatch(source.entries[k], table[k])]
    print(f"# Modomium translation template: {name} ({len(todo)} of {len(keys)} texts)")
    print(f'# Write the {name} text on the "N:" line under each "en:" line, on one line. Keep {{0}}, {{1}}... and')
    print("# <tags> exactly as in English; write a line break as \\n and a backslash as \\\\. An empty line is skipped.")
    print("# Lines starting with # are only for you. Keep the set line. Then: tools/lang.py import "
          f"{name} <this file>")
    print(f"set: {source.set_id()}")
    for number, key in enumerate(keys, 1):
        if key not in todo:
            continue
        entry = source.entries[key]
        more = f" (+{len(entry.places) - 1} more)" if len(entry.places) > 1 else ""
        print(f"\n[{number}] {entry.places[0]}{more}")
        for note in entry.notes:
            print(f"# i18n: {note}")
        print(f"en: {escape(key)}")
        print(f"{number}: {escape(table.get(key, ''))}")
    return 0


def read_filled(path, source):
    """{number: translation} of a filled template; raises SystemExit on any problem."""
    lines = Path(path).read_text(encoding="utf-8").splitlines()
    ids = [l.split(":", 1)[1].strip() for l in lines if l.startswith("set:")]
    if ids != [source.set_id()]:
        raise SystemExit("lang: " + ("no set line in the file (copy it from the template)" if not ids else
                                     "the English texts changed since this template was made: make a new one"))
    filled, errors = {}, []
    for index, line in enumerate(lines, 1):
        m = re.match(r"(\d+):(.*)$", line)
        if not m or not m.group(2).strip():
            continue
        number = int(m.group(1))
        if not 1 <= number <= len(source.entries) or number in filled:
            errors.append(f"line {index}: number {number} unknown or repeated")
            continue
        try:
            filled[number] = unescape(m.group(2)[1:] if m.group(2).startswith(" ") else m.group(2))
        except ValueError as e:
            errors.append(f"line {index}: {e}")
    if errors:
        raise SystemExit("\n".join(f"lang: error: {e}" for e in errors))
    return filled


def command_import(source, name, path):
    check_language(name)
    keys = source.keys()
    filled = read_filled(path, source)
    errors = [f"{n}: {mismatch(source.entries[keys[n - 1]], text)}" for n, text in sorted(filled.items())
              if mismatch(source.entries[keys[n - 1]], text)]
    if errors:
        print("\n".join(f"lang: error: {e}" for e in errors), file=sys.stderr)
        return 1
    table = existing_table(source, name)
    stale = [k for k in table if k not in source.entries]
    table.update({keys[n - 1]: text for n, text in filled.items()})
    ordered = {k: table[k] for k in keys if k in table}
    target = lang_dir(source.root) / f"{name}.json"
    target.parent.mkdir(parents=True, exist_ok=True)
    temp = target.with_suffix(".json.tmp")
    temp.write_text(json.dumps(ordered, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    os.replace(temp, target)
    print(f"lang: {name}: {len(filled)} imported, {len(ordered)} of {len(keys)} texts"
          + (f", {len(stale)} no longer in the source removed" if stale else ""))
    return 0


def main(argv):
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--root", type=Path, default=Path(__file__).resolve().parent.parent, help=argparse.SUPPRESS)
    sub = parser.add_subparsers(dest="command", required=True)
    sub.add_parser("check").add_argument("--strict", action="store_true")
    template = sub.add_parser("template")
    template.add_argument("language")
    template.add_argument("--all", action="store_true")
    imp = sub.add_parser("import")
    imp.add_argument("language")
    imp.add_argument("file")
    args = parser.parse_args(argv)
    source = Source(args.root)
    if args.command == "check":
        return command_check(source, args.strict)
    if source.errors:
        return command_check(source, False)
    if args.command == "template":
        return command_template(source, args.language, args.all)
    return command_import(source, args.language, args.file)


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))

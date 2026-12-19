"""Reads the translatable texts out of the mod's C# source, for tools/lang.py.

A small lexer, not a C# parser: it finds L.T( L.N( L.Lookup( new SettingLabel( new ConfigDescription( in code (not in
comments or strings) and decodes their first argument when it is made of string literals joined by +.
"""
import re

CALLS = {("L", "T"): "T", ("L", "N"): "N", ("L", "Lookup"): "Lookup",
         ("new", "SettingLabel"): "SettingLabel", ("new", "ConfigDescription"): "ConfigDescription"}
NOTE = "// i18n:"
STRING_START = re.compile(r'(\$@|@\$|\$|@)?"')


def tokenize(src):
    """(kind, value, line) tokens of C# code: 'str' (decoded literal), 'istr' (interpolated), 'id', 'p' (punctuation).
    Comments and char literals are skipped."""
    tokens, i, line, n = [], 0, 1, len(src)
    while i < n:
        c = src[i]
        start = STRING_START.match(src, i) if c in '$@"' else None
        if c == "\n":
            line += 1
            i += 1
        elif c.isspace():
            i += 1
        elif src.startswith("//", i):
            end = src.find("\n", i)
            i = n if end < 0 else end
        elif src.startswith("/*", i):
            end = src.find("*/", i + 2)
            end = n if end < 0 else end + 2
            line += src.count("\n", i, end)
            i = end
        elif c == "'":
            i = skip_char(src, i)
        elif start:
            prefix = start.group(1) or ""
            if "$" in prefix:
                value, end = None, skip_interpolated(src, start.end() - 1, "@" in prefix)
            else:
                value, end = read_string(src, start.end() - 1, "@" in prefix)
            tokens.append(("istr" if "$" in prefix else "str", value, line))
            line += src.count("\n", i, end)
            i = end
        elif c.isalpha() or c == "_":
            m = re.match(r"\w+", src[i:])
            tokens.append(("id", m.group(0), line))
            i += len(m.group(0))
        else:
            tokens.append(("p", c, line))
            i += 1
    return tokens


ESCAPES = {"n": "\n", "t": "\t", "r": "\r", "0": "\0", "\\": "\\", "\"": "\"", "'": "'", "a": "\a", "b": "\b",
           "f": "\f", "v": "\v"}


def read_string(src, i, verbatim):
    """Decodes the string literal whose opening quote is at i; returns (value, index after the closing quote)."""
    out, j = [], i + 1
    while j < len(src):
        c = src[j]
        if c == '"':
            if verbatim and src.startswith('""', j):
                out.append('"')
                j += 2
                continue
            return "".join(out), j + 1
        if c == "\\" and not verbatim:
            code = src[j + 1]
            if code == "u":
                out.append(chr(int(src[j + 2:j + 6], 16)))
                j += 6
            elif code == "x":
                m = re.match(r"[0-9a-fA-F]{1,4}", src[j + 2:])
                out.append(chr(int(m.group(0), 16)))
                j += 2 + len(m.group(0))
            else:
                out.append(ESCAPES.get(code, code))
                j += 2
            continue
        out.append(c)
        j += 1
    return "".join(out), j


def skip_char(src, i):
    """Index after the char literal starting at i."""
    j = i + 1
    while j < len(src) and src[j] != "'":
        j += 2 if src[j] == "\\" else 1
    return j + 1


def skip_interpolated(src, i, verbatim):
    """Index after the interpolated string whose opening quote is at i (holes may hold strings and braces)."""
    j = i + 1
    while j < len(src):
        c = src[j]
        if c == '"' and not (verbatim and src.startswith('""', j)):
            return j + 1
        if (c == "\\" and not verbatim) or src.startswith(('""', "{{", "}}"), j):
            j += 2
        elif c == "{":
            j = skip_hole(src, j + 1)
        else:
            j += 1
    return j


def skip_hole(src, j):
    """Index after the '}' closing the interpolation hole that starts at j."""
    depth = 0
    while j < len(src):
        c = src[j]
        start = STRING_START.match(src, j) if c in '$@"' else None
        if start:
            prefix = start.group(1) or ""
            skip = skip_interpolated if "$" in prefix else (lambda s, k, v: read_string(s, k, v)[1])
            j = skip(src, start.end() - 1, "@" in prefix)
            continue
        if c == "'":
            j = skip_char(src, j)
            continue
        if c in "([{":
            depth += 1
        elif c in ")]}":
            if depth == 0:
                return j + 1
            depth -= 1
        j += 1
    return j


def split_args(tokens, start):
    """Arguments of the call whose '(' is tokens[start]: list of token lists, and the index after ')'."""
    args, current, depth, k = [], [], 0, start + 1
    while k < len(tokens):
        kind, value, _ = tokens[k]
        if kind == "p" and value in "([{":
            depth += 1
        elif kind == "p" and value in ")]}":
            if depth == 0:
                if current or args:
                    args.append(current)
                return args, k + 1
            depth -= 1
        elif kind == "p" and value == "," and depth == 0:
            args.append(current)
            current = []
            k += 1
            continue
        current.append(tokens[k])
        k += 1
    return args, k


def literal(arg):
    """Value of an argument made of string literals joined by +, None otherwise."""
    if not arg or len(arg) % 2 == 0:
        return None
    for index, (kind, value, _) in enumerate(arg):
        if index % 2 == 0 and kind != "str":
            return None
        if index % 2 == 1 and (kind, value) != ("p", "+"):
            return None
    return "".join(value for _, value, _ in arg[::2])


def calls(tokens):
    """(kind, args, line) of every call that lang.py looks at."""
    for k, (kind, value, line) in enumerate(tokens[:-3]):
        if kind != "id" or value not in ("L", "new"):
            continue
        if value == "L":
            if tokens[k + 1][:2] != ("p", "."):
                continue
            name, paren = tokens[k + 2], k + 3
        else:
            name, paren = tokens[k + 1], k + 2
        key = (value, name[1])
        if name[0] == "id" and key in CALLS and tokens[paren][:2] == ("p", "("):
            yield CALLS[key], split_args(tokens, paren)[0], line


def scan_file(path, rel, add, error):
    """Calls add(text, "file:line", notes, formatted, kind) for each text found, error(message) for each misuse."""
    src = path.read_text(encoding="utf-8")
    lines = src.split("\n")
    for kind, args, line in calls(tokenize(src)):
        first = args[0] if args else []
        text = literal(first)
        where = f"{rel}:{line}"
        if kind == "Lookup":
            if text is not None:
                error(f"{where}: L.Lookup takes a text declared elsewhere; use L.T for a literal")
            continue
        if kind == "ConfigDescription" and not any(t[1] == "SettingLabel" for arg in args for t in arg):
            continue
        if text is None:
            what = "an interpolated string" if first and first[0][0] == "istr" else "not a string literal"
            error(f"{where}: the text of {kind} is {what}; write the English text as a literal"
                  + (" and pass values as {0}, {1}... arguments" if kind == "T" else ""))
            continue
        add(text, where, notes_above(lines, line), kind == "T" and len(args) > 1, kind)


def notes_above(lines, line):
    """Notes of the "// i18n:" comments right above the given (1-based) line; a "//" line below one continues it."""
    index = line - 2
    while index >= 0 and lines[index].strip().startswith("//"):
        index -= 1
    notes = []
    for text in (raw.strip() for raw in lines[index + 1:line - 1]):
        if text.startswith(NOTE):
            notes.append(text[len(NOTE):].strip())
        elif notes:
            notes[-1] += " " + text.lstrip("/").strip()
    return notes

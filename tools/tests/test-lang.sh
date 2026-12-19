#!/bin/bash
# Tests tools/lang.py on a fake repository built in a temporary folder: extraction (literals joined by +, notes, calls
# in comments and strings ignored, interpolated strings with nested quotes, ConfigDescription only with a SettingLabel),
# source errors (non-literal, interpolated, L.Lookup on a literal, {0} without arguments and the reverse, French text),
# table errors (missing, extra, format items, tags, stray brace, empty, repeated key, language not supported), --strict,
# and the template/import round trip (set check, refused translations, stale keys removed).
# Usage: tools/tests/test-lang.sh
set -u
TOOLS="$(cd "$(dirname "$0")/.." && pwd)"
T=$(mktemp -d "${TMPDIR:-/tmp}/modomium-lang-test.XXXXXX")
LANG_PY="python3 -I $TOOLS/lang.py --root $T/repo"
fails=0

check() {  # name, then test commands joined by &&
    local name=$1
    shift
    if eval "$*"; then echo "ok   $name"; else echo "FAIL $name"; sed 's/^/     /' "$T/out"; fails=$((fails + 1)); fi
}
run() { "$@" >"$T/out" 2>&1; }
said() { grep -qF -- "$1" "$T/out"; }
src() { mkdir -p "$(dirname "$T/repo/Modomium/$1")"; cat >"$T/repo/Modomium/$1"; }
table() { mkdir -p "$T/repo/Modomium/Lang"; printf '%s\n' "$2" >"$T/repo/Modomium/Lang/$1.json"; }

# A clean repository: one feature with UI texts
reset() {
    rm -rf "$T/repo"
    mkdir -p "$T/repo/tools"
    src Features/Chest/ChestButton.cs <<'EOF'
// L.T("In a comment") is not a call
/* L.T("In a block comment") neither */
internal static class ChestButton
{
    private const string Doc = "L.T(\"In a string\")";
    public static void Show(int count, bool manual)
    {
        Log($"{(manual ? "manual \"quoted\"" : "auto")} {count}");
        // plain comment
        // i18n: on a narrow button
        // i18n: second note line
        // continued below
        label = L.T("Auto chest: " + "yes");
        tip = L.T("Stored: {0}", count);
        title = L.Lookup(Layout.Title);
    }
}
EOF
    src Features/Chest/ChestConfig.cs <<'EOF'
internal static class ChestConfig
{
    public static void Bind(ConfigFile config)
    {
        Enabled = config.Bind("Chest", "Enabled", true,
            new ConfigDescription("Makes chests manual.", null, new SettingLabel("Enabled")));
        Other = config.Bind("Chest", "Other", 1, new ConfigDescription("Not in the window " + Unit, null));
        Plain = config.Bind("Chest", "Plain", "", "Plain .cfg text, not extracted.");
    }
}
EOF
}
FR='{ "Auto chest: yes": "Coffre auto : oui", "Stored: {0}": "Rangé : {0}", "Makes chests manual.": "Rend les coffres manuels.", "Enabled": "Activé" }'

reset; run $LANG_PY check
check "clean source without tables accepted" 'said "lang: 4 texts, 0 tables (none)" && ! said error'
reset; table French "$FR"; run $LANG_PY check
check "complete table accepted" 'said "lang: 4 texts, 1 tables (French)" && ! said error'

reset; run $LANG_PY template French
check "template: joined literals, notes, formatted text, nothing from comments or strings" \
    'said "en: Auto chest: yes" && said "# i18n: on a narrow button" && said "# i18n: second note line continued below" \
     && ! said "plain comment" && said "en: Stored: {0}" && said "[4] Modomium/Features/Chest/ChestConfig.cs:6" && ! said "In a" \
     && ! said "Not in the window" && ! said "Plain"'

reset; table French '{ "Auto chest: yes": "Coffre auto : oui", "Stored: {0}": "Rangé : {0}", "Enabled": "Activé" }'
run $LANG_PY check
check "missing key refused" 'said "French.json: missing '"'"'Makes chests manual.'"'"'" && said "template French"'
reset; table French "${FR% \}}, \"Gone\": \"Parti\" }"; run $LANG_PY check
check "extra key refused" 'said "'"'"'Gone'"'"' is no longer in the source"'
reset; table French "${FR/Rangé : \{0\}/Rangé : \{1\}}"; run $LANG_PY check
check "altered format item refused" 'said "format items ['"'"'{1}'"'"'] instead of ['"'"'{0}'"'"']"'
reset; table French "${FR/Coffre auto : oui/<b>Coffre auto : oui</b>}"; run $LANG_PY check
check "added tag refused" 'said "tags ['"'"'</b>'"'"', '"'"'<b>'"'"'] instead of []"'
reset; table French "${FR/Rangé : \{0\}/Rangé : \{0\} \}}"; run $LANG_PY check
check "stray brace in a formatted text refused" 'said "stray { or }"'
reset; table French "${FR/Activé/ }"; run $LANG_PY check
check "empty translation refused" 'said "'"'"'Enabled'"'"': empty translation"'
reset; table French '{ "Enabled": "Activé", "Enabled": "Oui" }'; run $LANG_PY check
check "repeated key refused" 'said "key repeated"'
reset; table English '{}'; table Klingon '{}'; table Swedish '{}'; run $LANG_PY check
check "table for English, a game language not supported or an unknown language refused" \
    'said "English.json: not a translated" && said "Swedish.json: not a translated" && said "Klingon.json"'
reset; table French "$FR"; check "exit status 0 when clean" "$LANG_PY check >/dev/null 2>&1"
reset; table French "${FR/Activé/}"; check "exit status 1 on an error" '! '"$LANG_PY"' check >/dev/null 2>&1'

reset; src Features/Chest/Bad.cs <<'EOF'
class Bad
{
    void A(string name, int n)
    {
        a = L.T(name);
        b = L.T($"Hello {name}");
        c = L.Lookup("Literal");
        d = L.T("Count: {0}");
        e = L.T("No item", n);
        f = L.N("Value {0}");
        g = new SettingLabel("Activé");
    }
}
EOF
run $LANG_PY check
check "source errors: non-literal, interpolated, Lookup on a literal, format items, French" \
    'said "Bad.cs:5: the text of T is not a string literal" && said "Bad.cs:6: the text of T is an interpolated" \
     && said "Bad.cs:7: L.Lookup takes a text declared elsewhere" && said "Bad.cs:8: {0} in the text but no argument" \
     && said "Bad.cs:9: arguments given but no {0}" && said "Bad.cs:10: {0} in a text that N never formats" \
     && said "Bad.cs:11: this text looks French"'

reset; table French "$FR"; run $LANG_PY check --strict
check "--strict: missing supported languages refused, only those" \
    'said "no table for German" && said "no table for Portuguese_Brazilian" && said "no table for Ukrainian" \
     && ! said "no table for French" && ! said "no table for English" && ! said "no table for Swedish" \
     && said "12 errors"'

# Template and import round trip
reset; table French '{ "Enabled": "Activé", "Gone": "Parti" }'
$LANG_PY template French >"$T/fr.txt"
check "template lists only what is missing" 'grep -q "(3 of 4 texts)" "$T/fr.txt" && ! grep -q "en: Enabled" "$T/fr.txt"'
sed -e 's/^1: $/1: Coffre auto : oui/' -e 's/^2: $/2: Rangé : {0}\\nsuite/' "$T/fr.txt" >"$T/fr-filled.txt"
run $LANG_PY import French "$T/fr-filled.txt"
check "import: translations added, line break decoded, stale key removed, gap left" \
    'said "French: 2 imported, 3 of 4 texts, 1 no longer in the source removed" \
     && grep -qF '"'"'"Stored: {0}": "Rangé : {0}\nsuite"'"'"' "$T/repo/Modomium/Lang/French.json" \
     && ! grep -q Gone "$T/repo/Modomium/Lang/French.json"'
cp "$T/repo/Modomium/Lang/French.json" "$T/before.json"
sed -e 's/^3: $/3: Rend {0} manuels./' "$T/fr.txt" >"$T/fr-bad.txt"
run $LANG_PY import French "$T/fr-bad.txt"
check "import refuses a translation with an extra format item and writes nothing" \
    'said "3: format items" && cmp -s "$T/before.json" "$T/repo/Modomium/Lang/French.json"'
src Features/Chest/New.cs <<<'class New { void A() { x = L.T("New text"); } }'
run $LANG_PY import French "$T/fr-filled.txt"
check "import refuses a template made before the texts changed" 'said "the English texts changed"'
grep -v '^set:' "$T/fr-filled.txt" >"$T/fr-noset.txt"; run $LANG_PY import French "$T/fr-noset.txt"
check "import refuses a file without the set line" 'said "no set line"'
run $LANG_PY template Swedish
check "no template for a language the game does not officially support" 'said "not a translated language"'

rm -rf "$T"
[ "$fails" = 0 ] && echo "all passed" || { echo "$fails failed"; exit 1; }

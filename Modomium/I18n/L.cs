using System;
using System.IO;
using System.Reflection;
using System.Text;
using HarmonyLib;

namespace Modomium.I18n
{
    /// <summary>
    /// UI text in the game's language. The code holds the English text; each language the game officially supports
    /// has a flat table <c>Modomium/Lang/&lt;game language name&gt;.json</c> embedded in the DLL, keyed by that English
    /// text (list in tools/lang.py). Only the current language is loaded; any other language, and anything missing,
    /// stays in English.
    /// <para>
    /// <c>tools/lang.py</c> reads the English texts from the source: <see cref="T(string)"/> and <see cref="N"/> take a
    /// string literal only (concatenation with <c>+</c> allowed, no interpolation). <c>// i18n: …</c> comment lines
    /// right above the line holding the call are shown to translators. Text set once and left on screen (button, label, tooltip)
    /// must be set again on <see cref="Changed"/>. Logs and console commands stay in English, never through here.
    /// </para>
    /// </summary>
    internal static class L
    {
        /// <summary>Raised after the player changed the game language: set every displayed text again.</summary>
        public static event Action Changed;

        // Localization.instance builds itself on first use (prefs, platform locale): never forced from here, which
        // may run before the game is ready. Until the game has made it, texts stay in English.
        private static readonly FieldInfo s_localization = AccessTools.Field(typeof(Localization), "m_instance");
        private static string s_language;  // null: not read yet
        private static LangTable s_table = LangTable.Empty;
        private static IFormatProvider s_numbers = NumberFormat.Point;

        /// <summary>Name of the game language ("French", "German"…), "" until the game has made its Localization.</summary>
        public static string Language
        {
            get
            {
                _ = Table;  // reads the language once the game has made its Localization
                return s_language ?? "";
            }
        }

        /// <summary>The translation of an English text (literal only).</summary>
        public static string T(string english) => Table.Translate(english);

        /// <summary>
        /// The translation formatted with <paramref name="args"/> (<c>{0}</c>, <c>{1}</c>…, decimal separator of the
        /// game language: <see cref="Numbers"/>). Never build plurals around it: write "Items stored: {0}", not
        /// "{0} item(s)".
        /// </summary>
        public static string T(string english, params object[] args) => Table.Format(english, args, s_numbers);

        /// <summary>
        /// How the game language writes numbers (<see cref="NumberFormat"/>), for a number formatted outside
        /// <see cref="T(string, object[])"/>: <c>value.ToString("0.##", L.Numbers)</c>.
        /// </summary>
        public static IFormatProvider Numbers
        {
            get
            {
                _ = Table;  // reads the language on first use
                return s_numbers;
            }
        }

        /// <summary>
        /// Marks a literal for extraction and returns it unchanged: for texts stored now and displayed later through
        /// <see cref="Lookup"/> (tables of labels, tab titles…).
        /// </summary>
        public static string N(string english) => english;

        /// <summary>
        /// The translation of a text declared elsewhere (<see cref="N"/>, <c>SettingLabel</c>, the description of a
        /// <c>ConfigDescription</c> carrying a <c>SettingLabel</c>). Takes a variable, never a literal.
        /// </summary>
        public static string Lookup(string declared) => Table.Translate(declared);

        internal static void Install()
        {
            Localization.OnLanguageChange = (Action)Delegate.Remove(Localization.OnLanguageChange, new Action(OnLanguageChange));
            Localization.OnLanguageChange = (Action)Delegate.Combine(Localization.OnLanguageChange, new Action(OnLanguageChange));
        }

        internal static void Unload()
        {
            Localization.OnLanguageChange = (Action)Delegate.Remove(Localization.OnLanguageChange, new Action(OnLanguageChange));
            Changed = null;
            s_language = null;
            s_table = LangTable.Empty;
            s_numbers = NumberFormat.Point;
        }

        private static LangTable Table
        {
            get
            {
                if (s_language == null && s_localization?.GetValue(null) != null)
                    Load(Localization.instance.GetSelectedLanguage());
                return s_table;
            }
        }

        /// <summary>
        /// <c>Localization.SetLanguage</c> raises the event after storing and loading the new language, so it is
        /// read here directly. Each listener runs on its own: one failing does not keep the others in the old language.
        /// </summary>
        private static void OnLanguageChange()
        {
            Load(Localization.instance.GetSelectedLanguage());
            if (Changed == null)
                return;
            foreach (Action listener in Changed.GetInvocationList())
            {
                try { listener(); }
                catch (Exception e) { Plugin.Log.LogError($"Translations: listener {listener.Method.DeclaringType?.Name} failed: {e}"); }
            }
        }

        private static void Load(string language)
        {
            s_language = language ?? "";
            s_table = LangTable.Empty;
            s_numbers = NumberFormat.For(s_language);  // with or without a table: numbers follow the game language
            using (Stream stream = typeof(L).Assembly.GetManifestResourceStream("Modomium.Lang." + s_language + ".json"))
            {
                if (stream == null)
                    return; // English, or a language without a table
                try
                {
                    using (var reader = new StreamReader(stream, Encoding.UTF8))
                        s_table = LangTable.Parse(reader.ReadToEnd());
                    Plugin.Log.LogInfo($"Translations: {s_language}, {s_table.Count} texts");
                }
                catch (FormatException e)
                {
                    Plugin.Log.LogError($"Translations: Lang/{s_language}.json unreadable, English used ({e.Message})");
                }
            }
        }
    }
}

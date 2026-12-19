using BepInEx.Configuration;
using Modomium.I18n;

namespace Modomium.Features.SettingsMenu
{
    /// <summary>
    /// Tag of a <c>ConfigDescription</c>: short label of a setting in the Modomium window. A setting without this tag
    /// is not shown there (it stays adjustable in the .cfg). Label and description are written in English, as in the
    /// .cfg, and translated by the window when shown (<c>tools/lang.py</c> extracts both).
    /// </summary>
    internal sealed class SettingLabel
    {
        /// <summary>English label, also the translation key.</summary>
        public string Label { get; }
        /// <summary>The setting only takes effect at the next game start.</summary>
        public bool RestartRequired { get; }
        /// <summary>
        /// The effect shows on the rendering while the slider is dragged: the window then fades out
        /// (<see cref="SliderPeek"/>). False for durations, ranges, densities… where nothing shows right away.
        /// </summary>
        public bool LivePreview { get; }
        /// <summary>Fine tuning rarely needed: placed under "Advanced settings", folded when the window opens.</summary>
        public bool Advanced { get; }

        public SettingLabel(string label, bool restartRequired = false, bool livePreview = false, bool advanced = false)
        {
            Label = label;
            RestartRequired = restartRequired;
            LivePreview = livePreview;
            Advanced = advanced;
        }

        /// <summary>Translated label, with the restart note when needed.</summary>
        public string Display => RestartRequired ? L.T("{0} (requires restart)", L.Lookup(Label)) : L.Lookup(Label);

        /// <summary>The tag of a setting, null if it has none (not in the window).</summary>
        public static SettingLabel Of(ConfigEntryBase entry)
        {
            foreach (var tag in entry.Description.Tags)
                if (tag is SettingLabel label)
                    return label;
            return null;
        }
    }
}

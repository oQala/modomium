using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.AmbientOcclusion
{
    /// <summary>Ambient occlusion settings.</summary>
    internal static class AmbientOcclusionConfig
    {
        public static ConfigEntry<bool> Enabled { get; private set; }
        public static ConfigEntry<float> Intensity { get; private set; }

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("AmbientOcclusion", "Enabled", true,
                new ConfigDescription("Adjustable ambient occlusion (SSAO) intensity, relative to the one the game picks for "
                    + "the environment and the time of day.",
                    null, new SettingLabel("Enabled")));
            Intensity = config.Bind("AmbientOcclusion", "Intensity", 0.8f,
                new ConfigDescription("Multiplier of the vanilla intensity (0: no occlusion, 1: game unchanged, 0.8 by default).",
                    new AcceptableValueRange<float>(0f, 1f), new SettingLabel("Intensity (× vanilla)", livePreview: true)));
        }
    }
}

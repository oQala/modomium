using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.SkillTooltip
{
    /// <summary>Settings of the skill effects shown in numbers.</summary>
    internal static class SkillTooltipConfig
    {
        public static ConfigEntry<bool> Enabled { get; private set; }

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("SkillTooltip", "Enabled", true,
                new ConfigDescription("Skills window: the tooltip of each skill shows its effect in numbers at the current "
                    + "level and at level 100.",
                    null, new SettingLabel("Enabled")));
        }
    }
}

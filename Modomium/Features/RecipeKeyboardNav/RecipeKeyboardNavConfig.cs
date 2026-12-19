using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.RecipeKeyboardNav
{
    /// <summary>Settings of keyboard navigation in the recipe list.</summary>
    internal static class RecipeKeyboardNavConfig
    {
        public static ConfigEntry<bool> Enabled { get; private set; }

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("RecipeKeyboardNav", "Enabled", true,
                new ConfigDescription("Up/down arrow keys change the selected recipe at any crafting station.",
                    null, new SettingLabel("Enabled")));
        }
    }
}

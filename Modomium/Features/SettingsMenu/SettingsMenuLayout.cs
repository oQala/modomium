using System.Collections.Generic;
using BepInEx.Configuration;
using Modomium.I18n;

namespace Modomium.Features.SettingsMenu
{
    /// <summary>
    /// Tabs of the Modomium window: .cfg sections grouped by tab (in order of importance), and the title of each
    /// section. Every section with a setting tagged <see cref="SettingLabel"/> must be in a tab.
    /// </summary>
    internal static class SettingsMenuLayout
    {
        public sealed class Tab
        {
            /// <summary>English title, also the translation key: shown through <see cref="L.Lookup"/>.</summary>
            public string Title;
            public string[] Sections;
        }

        public static readonly Tab[] Tabs =
        {
            // i18n: tab titles of the mod settings window (this one and the next four), short like the game's tabs
            new Tab { Title = L.N("Crafting"), Sections = new[] { "CraftFromChests", "ItemFlight", "FoodRecipeSort", "FoodMarker", "RecipeKeyboardNav", "UpgradeDiff", "DarkPrepTable" } },
            new Tab { Title = L.N("Inventory"), Sections = new[] { "ChestFill", "QuickStash", "ManualChest", "StackDrag", "HotbarSlots", "UtilitySlots", "PickupFilter" } },
            new Tab { Title = L.N("World"), Sections = new[] { "MapExplore", "MinimapSize", "MapZoomToCursor", "FastPortal", "PortalRange", "SharedSleep", "SlopeWalk", "SpiritCaller", "Grappling", "ButcherKnife", "EitrRadiation" } },
            new Tab { Title = L.N("Display"), Sections = new[] { "FirstPerson", "SmoothShading", "AmbientOcclusion", "CleanLens", "TooltipStyle", "SkillTooltip", "LoadingArt" } },
            new Tab { Title = L.N("Menus"), Sections = new[] { "StartupSkip", "ContinueButton", "MenuDoubleClick", "FocusClick", "PasswordReveal", "ServerWake", "Updater", "AutoJoin" } },
        };

        private static readonly Dictionary<string, string> s_sectionTitles = new Dictionary<string, string>
        {
            // i18n: section titles of the mod settings window (this one and the following), one per mod feature
            { "CraftFromChests", L.N("Craft from chests") },
            { "ItemFlight", L.N("Flying ingredients") },
            { "FoodRecipeSort", L.N("Recipe sorting") },
            { "FoodMarker", L.N("Food markers") },
            { "RecipeKeyboardNav", L.N("Keyboard recipe navigation") },
            { "UpgradeDiff", L.N("Stat changes on upgrade") },
            { "DarkPrepTable", L.N("Dark preparation table") },
            { "ChestFill", L.N("Fill chests from the top") },
            { "QuickStash", L.N("Quick stash") },
            { "ManualChest", L.N("Manual chests") },
            { "StackDrag", L.N("Stacks with the mouse") },
            { "HotbarSlots", L.N("Hotbar slots 9 and 0") },
            { "UtilitySlots", L.N("Several utility items") },
            { "PickupFilter", L.N("Auto-pickup filter") },
            { "MapExplore", L.N("Map discovery radius") },
            { "MinimapSize", L.N("Minimap size") },
            { "MapZoomToCursor", L.N("Map zoom to cursor") },
            { "FastPortal", L.N("Fast portals") },
            { "PortalRange", L.N("Portal activation range") },
            { "SharedSleep", L.N("Sleep when half are in bed") },
            { "SlopeWalk", L.N("Slopes without sliding") },
            { "SpiritCaller", L.N("Spirit Caller summons") },
            { "Grappling", L.N("Grappling hook") },
            { "ButcherKnife", L.N("Precise butcher knife") },
            { "EitrRadiation", L.N("Harmless Eitr radiation") },
            { "FirstPerson", L.N("First-person view") },
            { "SmoothShading", L.N("Smooth shading") },
            { "AmbientOcclusion", L.N("Ambient occlusion") },
            { "CleanLens", L.N("No stains over bright lights") },
            { "TooltipStyle", L.N("Tooltip style") },
            { "SkillTooltip", L.N("Skill effects in numbers") },
            { "LoadingArt", L.N("Loading screen artwork") },
            { "StartupSkip", L.N("Fast startup") },
            { "ContinueButton", L.N("Continue button") },
            { "MenuDoubleClick", L.N("Double-click in menus") },
            { "FocusClick", L.N("Ignore the focus click") },
            { "PasswordReveal", L.N("Server password") },
            { "ServerWake", L.N("Wake up Nodecraft servers") },
            { "Updater", L.N("Updates") },
            { "AutoJoin", L.N("Auto join (dev)") },
        };

        /// <summary>Translated title of a section, its .cfg name if it has none.</summary>
        public static string SectionTitle(string section) =>
            s_sectionTitles.TryGetValue(section, out var title) ? L.Lookup(title) : section;

        /// <summary>Load-time guard: a tagged section left out of every tab would show nowhere.</summary>
        public static void WarnOrphans(ConfigFile config)
        {
            var placed = new HashSet<string>();
            foreach (var tab in Tabs)
                placed.UnionWith(tab.Sections);
            var warned = new HashSet<string>();
            foreach (var pair in config)
            {
                var section = pair.Key.Section;
                if (SettingLabel.Of(pair.Value) != null && !placed.Contains(section) && warned.Add(section))
                    Plugin.Log.LogWarning($"SettingsMenu: section \"{section}\" has tagged settings but is in no tab "
                        + "(SettingsMenuLayout.Tabs): missing from the Modomium window");
            }
        }
    }
}

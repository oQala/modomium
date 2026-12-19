using HarmonyLib;

namespace Modomium.Features.SettingsMenu
{
    /// <summary><c>Menu.Start</c> sets <c>m_instance</c>; the Settings button is wired by then.</summary>
    [HarmonyPatch(typeof(Menu), "Start", new System.Type[0])]
    internal static class SettingsMenuMenuPatch
    {
        private static void Postfix(Menu __instance)
        {
            if (SettingsMenuConfig.Enabled.Value)
                ModomiumMenuButton.AddToMenu(__instance);
        }
    }

    /// <summary><c>FejdStartup.Start</c>: after <c>Awake</c>, which filled <c>m_menuButtons</c> from <c>m_menuList</c>.</summary>
    [HarmonyPatch(typeof(FejdStartup), "Start", new System.Type[0])]
    internal static class SettingsMenuStartupPatch
    {
        private static void Postfix(FejdStartup __instance)
        {
            if (SettingsMenuConfig.Enabled.Value)
                ModomiumMenuButton.AddToMainMenu(__instance);
        }
    }

    /// <summary>Diagnostics (DumpHierarchy): state of the tabs once the game has wired them.</summary>
    [HarmonyPatch(typeof(TabHandler), "Init", new[] { typeof(bool) })]
    internal static class SettingsMenuTabHandlerPatch
    {
        private static void Postfix(TabHandler __instance)
        {
            if (SettingsMenuConfig.DumpHierarchy.Value && __instance.GetComponentInParent<Settings>() != null)
                ModomiumSettingsWindow.LogTabs("after TabHandler.Init", __instance);
        }
    }

    /// <summary>Replaces the vanilla tabs with ours when the window is opened from a Modomium button.</summary>
    [HarmonyPatch(typeof(Settings), "Awake", new System.Type[0])]
    internal static class SettingsMenuSettingsPatch
    {
        private static void Prefix(Settings __instance)
        {
            ModomiumSettingsWindow.OnSettingsAwake(__instance);
        }
    }
}

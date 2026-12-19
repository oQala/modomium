using HarmonyLib;

namespace Modomium.Features.ContinueButton
{
    /// <summary>Adds the button to the main menu and remembers the kind of game started.</summary>
    internal static class ContinueButtonPatch
    {
        /// <summary><c>Start</c> comes after <c>Awake</c>, which filled the menu; profiles are loaded.</summary>
        [HarmonyPatch(typeof(FejdStartup), "Start", new System.Type[0])]
        private static class StartPatch
        {
            private static void Postfix(FejdStartup __instance)
            {
                if (ContinueButtonConfig.Enabled.Value)
                    ContinueMenuButton.AddToMainMenu(__instance);
            }
        }

        /// <summary>Leaving for the game: <c>m_startingWorld</c> is true for a hosted world, false for a server.</summary>
        [HarmonyPatch(typeof(FejdStartup), "TransitionToMainScene", new System.Type[0])]
        private static class TransitionPatch
        {
            private static void Prefix(FejdStartup __instance)
            {
                LastSession.Remember(__instance);
            }
        }
    }
}

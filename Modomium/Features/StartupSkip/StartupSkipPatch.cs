using HarmonyLib;

namespace Modomium.Features.StartupSkip
{
    /// <summary>
    /// The logos are shown by the <c>SceneLoader.LoadSceneAsync</c> coroutine if <c>_showLogos</c>, which <c>Awake</c>
    /// forces to true: it is set back to false right after (Start runs the coroutine next). The intro video has its
    /// vanilla option (Gameplay tab, "SkipIntroCinematic"): nothing left to do here.
    /// </summary>
    [HarmonyPatch(typeof(SceneLoader), "Awake", new System.Type[0])]
    internal static class StartupSkipLogosPatch
    {
        private static void Postfix(SceneLoader __instance)
        {
            if (StartupSkipConfig.SkipLogos.Value)
                __instance._showLogos = false;
        }
    }
}

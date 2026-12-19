using HarmonyLib;

namespace Modomium.Features.VrWindow
{
    /// <summary>
    /// While a headset session runs, the HUD's black/loading screen (<c>Hud.m_loadingScreen</c>: connection, death,
    /// sleep, teleport) appears and disappears at once instead of fading (vanilla: 1 s, death 9.5 s, sleep 3 s, see
    /// <c>Hud.GetFadeDuration</c>); <see cref="ScreenProfile"/> follows it in the same frame. <c>UpdateBlackScreen</c>
    /// only uses <c>dt</c> to move the screen's alpha towards its target, so a huge step completes it in one frame.
    /// No game logic reads that alpha or the fade duration (FastPortal waits for a full black screen: it just no longer
    /// has to). Paused game (dt = 0, vanilla fade frozen too): left as is.
    /// </summary>
    [HarmonyPatch(typeof(Hud), nameof(Hud.UpdateBlackScreen), new System.Type[] { typeof(Player), typeof(float) })]
    internal static class InstantLoadingScreenPatch
    {
        private const float InstantStep = 1e4f;

        private static void Prefix(ref float dt)
        {
            if (dt > 0f && VrWindowMode.SessionActive)
                dt = InstantStep;
        }
    }
}

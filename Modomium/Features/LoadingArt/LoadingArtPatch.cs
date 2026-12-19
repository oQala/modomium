using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace Modomium.Features.LoadingArt
{
    /// <summary>
    /// Startup screen (game logo + loading indicator on black): artwork right below the logo in its own hierarchy, so
    /// what is behind it (vanilla black background) stays behind and what is in front stays in front.
    /// </summary>
    [HarmonyPatch(typeof(SceneLoader), "Awake", new System.Type[0])]
    internal static class LoadingArtStartupPatch
    {
        private static void Postfix(SceneLoader __instance)
        {
            LoadingArtDownloader.StartIfNeeded(); // first entry point of the game: once per session
            if (!LoadingArtLibrary.Available)
                return;
            Transform logo = __instance.gameLogo.transform;
            LoadingArtView.Apply(LoadingArtView.Install(logo.parent, logo.GetSiblingIndex()));
        }
    }

    /// <summary>
    /// "Loading" screen of the menu, shown while the main scene loads synchronously: prepared in Awake, image drawn
    /// as soon as <c>TransitionToMainScene</c> runs (Start / Join) and reserved for the in-game screen that follows (a
    /// single image per game load). The menu's <c>startmenu_fadeout</c> clip ("FadeOut" trigger, set by
    /// TransitionToMainScene) activates <c>m_loading</c> itself and fades its CanvasGroup from 0 to 1 in 1.5 s, well
    /// before LoadMainScene (waiting for the server backend, sometimes 10 s): the image must therefore be in place by
    /// then, otherwise the artwork without a sprite draws as plain white until the load, and the last image presented
    /// before the synchronous freeze is that one. The LoadMainScene prefix stays as a fallback (hierarchy found or
    /// created again: after a hot reload in the menu, Awake is not replayed).
    /// </summary>
    [HarmonyPatch(typeof(FejdStartup))]
    internal static class LoadingArtMenuPatch
    {
        [HarmonyPostfix, HarmonyPatch("Awake", new System.Type[0])]
        private static void AwakePostfix(FejdStartup __instance)
        {
            if (LoadingArtLibrary.Available && __instance.m_loading != null)
                LoadingArtView.Install(__instance.m_loading.transform, 0);
        }

        [HarmonyPrefix, HarmonyPatch("TransitionToMainScene", new System.Type[0])]
        private static void TransitionPrefix(FejdStartup __instance) => PrepareMenuArt(__instance, force: true);

        [HarmonyPrefix, HarmonyPatch("LoadMainScene", new System.Type[0])]
        private static void LoadMainScenePrefix(FejdStartup __instance) => PrepareMenuArt(__instance, force: false);

        /// <summary>
        /// Draws and sets the menu image; without <paramref name="force"/>, only if the artwork has none.
        /// (Not "Prepare": a name reserved by Harmony in a patch class.)
        /// </summary>
        private static void PrepareMenuArt(FejdStartup startup, bool force)
        {
            if (!LoadingArtLibrary.Available || startup.m_loading == null)
                return;
            Image art = LoadingArtView.Install(startup.m_loading.transform, 0);
            if (force || LoadingArtView.IsBlank(art))
            {
                LoadingArtView.Apply(art);
                LoadingArtLibrary.KeepForGame();
            }
        }
    }

    /// <summary>
    /// In-game loading screen (<c>Hud.m_loadingScreen</c>): active from the connection to the server (no player yet),
    /// at death, sleep, teleport and loading. The vanilla image <c>m_loadingImage</c> is only visible in the tips
    /// branch: our artwork is installed directly under the screen, a new image at each appearance (except the first one
    /// of a game, which reuses the menu's). An artwork turned white while shown (sprite or texture destroyed) is drawn
    /// again, with a warning.
    /// </summary>
    [HarmonyPatch(typeof(Hud), "UpdateBlackScreen", typeof(Player), typeof(float))]
    internal static class LoadingArtHudPatch
    {
        private static bool s_shown;
        private static Image s_art;

        private static void Postfix(Hud __instance)
        {
            bool shown = __instance.m_loadingScreen.gameObject.activeSelf;
            if (s_art == null)
                s_shown = false; // new Hud (back to the menu then a new game): the former artwork was destroyed with it
            if (shown && LoadingArtLibrary.Available)
            {
                if (!s_shown)
                {
                    if (s_art == null)
                        Install(__instance);
                    LoadingArtView.Apply(s_art, LoadingArtLibrary.NextForGame());
                }
                else if (LoadingArtView.IsBlank(s_art))
                {
                    Plugin.Log.LogWarning("LoadingArt: in-game artwork turned white (sprite or texture destroyed), new draw");
                    LoadingArtView.Apply(s_art);
                }
            }
            s_shown = shown;
        }

        private static void Install(Hud hud)
        {
            Plugin.Log.LogInfo("LoadingArt: hierarchy of the in-game loading screen");
            LoadingArtView.LogHierarchy(hud.m_loadingScreen.transform, hud.m_loadingProgress.transform,
                hud.m_teleportingProgress.transform, hud.m_sleepingProgress.transform);
            s_art = LoadingArtView.Install(hud.m_loadingScreen.transform, 0);
            LoadingArtView.Hide(hud.m_loadingImage);
            if (LoadingArtConfig.HideTeleportAnimation.Value)
            {
                int hidden = LoadingArtView.HideSprites(hud.m_teleportingProgress.transform, "teleport");
                Plugin.Log.LogInfo($"LoadingArt: teleport images hidden: {hidden}");
                if (hidden == 0)
                    foreach (Image image in hud.m_teleportingProgress.GetComponentsInChildren<Image>(true))
                        Plugin.Log.LogInfo($"LoadingArt:   teleport: {image.name} sprite={(image.sprite == null ? "-" : image.sprite.name)}");
            }
        }
    }
}

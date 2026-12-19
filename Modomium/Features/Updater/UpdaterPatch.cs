using HarmonyLib;
using Modomium.I18n;
using UnityEngine;

namespace Modomium.Features.Updater
{
    /// <summary>
    /// Updating the mod from the game: check in the main menu, a line under the vanilla version, then
    /// - in the menu: install without a question or a restart (<see cref="HotInstall"/>);
    /// - in game (menu skipped by AutoJoin): yes/no window at the first Esc menu (<see cref="UpdaterPopup"/>),
    ///   download into <c>update/</c> and game restart (<see cref="GameRelauncher"/>).
    /// The Modomium.Updater patcher installs <c>update/</c> at the next launch in both cases. Background threads only
    /// write <see cref="UpdateState"/>; the watcher applies the state to the UI on the main thread.
    /// </summary>
    internal static class UpdaterPatch
    {
        /// <summary>Puts the watcher on the core's host object (destroyed by the loader on reload).</summary>
        public static void Install(GameObject host)
        {
            host.AddComponent<UpdateWatcher>();
            UpdaterConsole.Install();
        }

        private static bool s_afterLoadPending;

        /// <summary>
        /// End of the core's loading: result of a hot install, read on the watcher's first frame. The loader publishes the
        /// path of the started core (<c>Modomium.Loader.CorePath</c>) only when <c>Plugin.Load</c> returns: read right
        /// here, it still named the old core and a successful install was announced as a failure (1.2.0 → 1.3.0).
        /// </summary>
        public static void AfterLoad()
        {
            s_afterLoadPending = true;
        }

        /// <summary>Our window is removed; the next version shows it again from the state (yes/no offered again).</summary>
        internal static void Unload()
        {
            UpdaterMenuLabel.Unload();
            UpdaterPopupHost.Close();
            if (UpdateState.PopupShown && !UpdateState.PopupDone)
                UpdateState.PopupShown = false;
            UpdaterConsole.Unload();
        }

        [HarmonyPatch(typeof(FejdStartup), "Start", new System.Type[0])]
        private static class StartPatch
        {
            private static void Postfix()
            {
                UpdateChecker.StartIfNeeded();
            }
        }

        /// <summary>AutoJoin case: the main menu was skipped, the window waits for the first Esc menu.</summary>
        [HarmonyPatch(typeof(Menu), "Show", new System.Type[0])]
        private static class MenuShowPatch
        {
            private static void Postfix()
            {
                if (UpdaterConfig.Enabled.Value)
                    UpdaterPopup.TryShow();
            }
        }

        /// <summary>Applies the update state to the interface, once per change.</summary>
        private sealed class UpdateWatcher : MonoBehaviour
        {
            private string m_labelText = "";

            private void Update()
            {
                if (s_afterLoadPending)
                {
                    s_afterLoadPending = false;
                    if (UpdaterConfig.Enabled.Value) HotInstall.AfterLoad();
                }
                if (!UpdaterConfig.Enabled.Value || !(UpdateState.Started || UpdateState.HotInstall))
                    return;
                // Window taken away by a scene change without an answer (AutoJoin): to offer again at the Esc menu.
                if (UpdateState.PopupShown && !UpdateState.PopupDone && !UnifiedPopup.IsVisible())
                {
                    UpdateState.PopupShown = false;
                    UpdaterPopupLayout.Restore();
                }
                UpdaterPopupHost.Tick();
                if (UpdateState.Downloaded && UpdateState.RelaunchRequested)
                    Relaunch();
                if (Player.m_localPlayer == null && FejdStartup.instance != null)
                    UpdateMainMenu(FejdStartup.instance);
                else if (Player.m_localPlayer != null && MessageHud.instance != null)
                    UpdateInGame();
            }

            /// <summary>One try only; if the script does not start, the install waits for the next launch (usual
            /// messages).</summary>
            private static void Relaunch()
            {
                UpdateState.RelaunchRequested = false;
                Plugin.Log.LogInfo($"Updater: version {UpdateState.Version} downloaded, restarting the game");
                if (GameRelauncher.Start())
                    Application.Quit();
            }

            /// <summary>The label text is computed every frame: a language change shows at once.</summary>
            private void UpdateMainMenu(FejdStartup startup)
            {
                string text = UpdaterMenuLabel.CurrentText();
                if (text != m_labelText)
                {
                    m_labelText = text;
                    UpdaterMenuLabel.Apply(startup, text);
                }
                HotInstall.Tick(startup);
            }

            /// <summary>Messages at the top left: "available" (menu skipped by AutoJoin) then "downloaded".</summary>
            private static void UpdateInGame()
            {
                if (UpdateState.Available && !UpdateState.PopupDone && !UpdateState.HudMessageDone)
                {
                    UpdateState.HudMessageDone = true;
                    MessageHud.instance.ShowMessage(MessageHud.MessageType.TopLeft,
                        // i18n: in-game message, top left; {0} is the mod version; Esc menu = the game's pause menu
                        L.T("Modomium {0} available: see the Esc menu", UpdateState.Version));
                }
                if (UpdateState.Downloaded && !UpdateState.HudDownloadedDone)
                {
                    UpdateState.HudDownloadedDone = true;
                    MessageHud.instance.ShowMessage(MessageHud.MessageType.TopLeft,
                        // i18n: in-game message, top left; {0} is the mod version
                        L.T("Modomium {0} downloaded: installed at the next launch", UpdateState.Version));
                }
            }
        }
    }
}

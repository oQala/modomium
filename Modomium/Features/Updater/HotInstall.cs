using System.IO;
using Modomium.Features.ServerWake;
using Modomium.I18n;
using UnityEngine;

namespace Modomium.Features.Updater
{
    /// <summary>
    /// Update without a restart, in the menu only (main menu or character selection, idle): as soon as a version is
    /// available, without a question, progress window (<see cref="UpdaterInstallPopup"/>), download into <c>update/</c>,
    /// then the loader replaces this core with <c>update/Modomium.Core.dll</c> (<see cref="Plugin.RequestReload"/>, on
    /// the next frame). The core started next, new or old restarted after a failure, shows the result
    /// (<see cref="AfterLoad"/>). The files in place are not touched: the patcher installs <c>update/</c> at the next
    /// launch. What runs before the menu (logos, AutoJoin, startup screen) only gets the new version at that launch.
    /// </summary>
    internal static class HotInstall
    {
        private const int LoaderFrames = 10;
        private static int s_requestFrame;

        /// <summary>Every frame in the menu (FejdStartup present, no player).</summary>
        public static void Tick(FejdStartup startup)
        {
            if (UpdateState.HotInstall)
                Progress();
            else if (CanBegin(startup))
                Begin();
        }

        private static bool CanBegin(FejdStartup startup)
        {
            return UpdateState.Available && !UpdateState.PopupDone && !UpdateState.Downloading && !UpdateState.Downloaded
                && Plugin.RequestReload != null && Idle(startup);
        }

        /// <summary>Menu idle: no loading, window, Settings or server wake-up in progress.</summary>
        private static bool Idle(FejdStartup startup)
        {
            return (Active(startup.m_mainMenu) || Active(startup.m_characterSelectScreen)) && !Active(startup.m_loading)
                && !UnifiedPopup.IsVisible() && Settings.instance == null && !ServerWakeSession.IsRunning;
        }

        private static bool Active(GameObject screen)
        {
            return screen != null && screen.activeInHierarchy;
        }

        private static void Begin()
        {
            UpdateState.HotInstall = true;
            UpdateState.PopupDone = true;  // no more yes/no window this session
            Plugin.Log.LogInfo($"Updater: installing version {UpdateState.Version} in the menu");
            UpdateDownloader.Start();
            UpdaterInstallPopup.UpdateProgress(false);
        }

        private static void Progress()
        {
            if (UpdateState.HotReloadRequested)
            {
                // The loader acts on the next frame. Still here later: the new file was unreadable and this core was kept
                // without a restart, so nothing else would report the failure
                if (Time.frameCount > s_requestFrame + LoaderFrames)
                    AfterLoad();
                return;
            }
            if (UpdateState.Downloading)
            {
                UpdaterInstallPopup.UpdateProgress(false);
                return;
            }
            if (!UpdateState.Downloaded)
            {
                // i18n: {0} is a technical error message in English, {1} the version of the mod still running
                Finish(false, L.T("Download failed: {0}\n\nModomium {1} stays active, it will try again at the next game launch.",
                    UpdateState.Error, PluginVersion.Value));
                return;
            }
            UpdaterInstallPopup.UpdateProgress(true);
            UpdateState.HotReloadRequested = true;
            s_requestFrame = Time.frameCount;
            Plugin.Log.LogInfo($"Updater: hot start of {UpdateDownloader.UpdateCorePath}");
            Plugin.RequestReload(UpdateDownloader.UpdateCorePath);
        }

        /// <summary>Called at the end of <see cref="Plugin.Load"/>: result of a requested hot install.</summary>
        public static void AfterLoad()
        {
            if (!UpdateState.HotReloadRequested)
                return;
            UpdateState.HotReloadRequested = false;
            if (Loaded(UpdateDownloader.UpdateCorePath))
            {
                Plugin.Log.LogInfo($"Updater: version {PluginVersion.Value} installed without a restart");
                Finish(true, L.T("Update installed, have fun!"));
                return;
            }
            // The window shows the file name only: the full path holds the Windows user name (the log keeps it)
            string path = UpdateDownloader.UpdateCorePath;
            string error = Plugin.LoaderLastError.Replace(path, Path.GetFileName(path));
            // i18n: {0} is a technical error message in English, {1} the version still running, {2} the new version
            Finish(false, L.T("The new version could not start ({0}).\n\nModomium {1} stays active, version {2} will be "
                + "installed at the next game launch.", FirstLine(error), PluginVersion.Value, UpdateState.Version));
        }

        /// <summary>The error matters too (cleared by the loader before each attempt): after a first hot install of the
        /// session, the core restarted on a failure has the same path as the one that failed.</summary>
        private static bool Loaded(string path)
        {
            string loaded = Plugin.RunningCorePath;
            return Plugin.LoaderLastError.Length == 0 && loaded != null && Path.GetFullPath(loaded) == Path.GetFullPath(path);
        }

        /// <summary>Success: nothing pending any more (label cleared, checked again at the next return to the menu).</summary>
        private static void Finish(bool ok, string message)
        {
            UpdateState.HotInstall = false;
            if (ok)
            {
                UpdateState.Available = false;
                UpdateState.Downloaded = false;
                UpdateState.Started = false;
            }
            UpdaterInstallPopup.ShowResult(ok, message);
        }

        private static string FirstLine(string text)
        {
            int end = text.IndexOfAny(new[] { '\r', '\n' });
            string line = (end < 0 ? text : text.Substring(0, end)).Trim();
            return line.Length > 0 ? line : "unknown error";
        }
    }
}

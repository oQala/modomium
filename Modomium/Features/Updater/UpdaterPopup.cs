using Modomium.I18n;

namespace Modomium.Features.Updater
{
    /// <summary>
    /// In game only (main menu skipped by AutoJoin; in the menu, <see cref="HotInstall"/> does it): vanilla yes/no window
    /// "Modomium x.y.z" with the changelog at the first Esc menu; yes downloads then restarts the game
    /// (<see cref="GameRelauncher"/>, quitting saves), no puts it off to the next session. <c>YesNoPopup</c> callbacks
    /// do not close the window: closed explicitly.
    /// </summary>
    internal static class UpdaterPopup
    {
        /// <summary>Shows the window if it is neither waiting for an answer nor answered already; true if shown.</summary>
        public static bool TryShow()
        {
            if (UpdateState.PopupShown || UpdateState.PopupDone || !UpdateState.Available || UpdateState.Downloaded
                || UpdateState.Downloading)
                return false;
            if (!UnifiedPopup.IsAvailable() || UnifiedPopup.IsVisible())
                return false;
            UpdateState.PopupShown = true;
            string header = $"Modomium {UpdateState.Version}";
            string body = UpdaterPopupHost.ChangelogText();
            // i18n: question under the update notes, answered by the Yes / No buttons
            string question = L.T("Download and restart the game now?");
            string text = (body.Length > 0 ? body + "\n\n" : "") + question;
            UpdaterPopupHost.Show(new YesNoPopup(header, text, OnYes, OnNo, localizeText: false));
            Plugin.Log.LogInfo($"Updater: update window {UpdateState.Version} shown");
            return true;
        }

        private static void OnYes()
        {
            UpdateState.PopupDone = true;
            UpdaterPopupHost.Close();
            UpdateState.RelaunchRequested = true;
            UpdateDownloader.Start();
            if (MessageHud.instance != null)
                MessageHud.instance.ShowMessage(MessageHud.MessageType.TopLeft,
                    // i18n: in-game message, top left; {0} is the mod version
                    L.T("Modomium {0}: downloading… the game will restart", UpdateState.Version));
        }

        private static void OnNo()
        {
            UpdateState.PopupDone = true;
            UpdaterPopupHost.Close();
            Plugin.Log.LogInfo("Updater: update declined for this session");
        }
    }
}

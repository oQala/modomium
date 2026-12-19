using Modomium.I18n;
using UnityEngine;

namespace Modomium.Features.Updater
{
    /// <summary>
    /// Window of the install in the menu (<see cref="HotInstall"/>): changelog and an animated progress line, without a
    /// button (vanilla <c>TaskPopup</c>, body written again every frame), then the result with OK (<c>WarningPopup</c>).
    /// </summary>
    internal static class UpdaterInstallPopup
    {
        private const string Highlight = "#E8D5A8";
        private static TaskPopup s_task;

        /// <summary>Shows (or shows again, after a reload or a vanilla window) the progress.</summary>
        public static void UpdateProgress(bool installing)
        {
            string text = Body(Status(installing));
            if (UpdaterPopupHost.IsShown(s_task))
            {
                UpdaterPopupHost.SetBody(text);
                return;
            }
            if (!UnifiedPopup.IsAvailable() || UnifiedPopup.IsVisible())
                return;
            s_task = new TaskPopup($"Modomium {UpdateState.Version}", text, localizeText: false);
            UpdaterPopupHost.Show(s_task);
        }

        public static void ShowResult(bool ok, string message)
        {
            s_task = null;
            if (!UnifiedPopup.IsAvailable())
                return;
            // i18n: window title after a successful update; {0} is the mod version
            string header = ok ? L.T("Modomium {0} installed", UpdateState.Version) : $"Modomium {UpdateState.Version}";
            string text = ok ? Body($"<color={Highlight}>{message}</color>") : message;
            UpdaterPopupHost.Show(new WarningPopup(header, text, UpdaterPopupHost.Close, localizeText: false));
        }

        private static string Body(string status)
        {
            string changelog = UpdaterPopupHost.ChangelogText();
            return (changelog.Length > 0 ? changelog + "\n\n" : "") + status;
        }

        /// <summary>Animated dots, and a percentage (or MB received if the size is unknown) while downloading.</summary>
        private static string Status(bool installing)
        {
            string dots = new string('.', 1 + (int)(Time.unscaledTime * 2f) % 3);
            if (installing)
            {
                // i18n: progress line once downloaded, animated dots appended
                string step = L.T("Installing");
                return $"<color={Highlight}>{step}{dots}</color>";
            }
            long done = UpdateState.DownloadedBytes, size = UpdateState.DownloadSize;
            string amount = size > 0
                // i18n: download progress in percent
                ? L.T("{0:0}%", Mathf.Clamp(done * 100f / size, 0f, 100f))
                // i18n: megabytes received so far
                : L.T("{0:0.0} MB", done / 1048576f);
            // i18n: progress line while downloading, animated dots appended, then the amount received
            string progress = L.T("Installation in progress");
            return $"<color={Highlight}>{progress}{dots}</color>  {amount}";
        }
    }
}

using Modomium.I18n;
using TMPro;

namespace Modomium.Features.Updater
{
    /// <summary>
    /// The mod's current <c>UnifiedPopup</c> window (one at a time): enlarged (<see cref="UpdaterPopupLayout"/>), body
    /// aligned left (centered by <c>ResetUI</c> on every display: nothing to restore), removed from the stack only if it
    /// is at the top, so that a vanilla window is never closed. Removed on unload: the next version shows it again from
    /// <see cref="UpdateState"/>.
    /// </summary>
    internal static class UpdaterPopupHost
    {
        private static PopupBase s_popup;
        private static bool s_covered;

        /// <summary>The changelog in the game's language (French notes in French, English otherwise), as rich text.</summary>
        public static string ChangelogText()
        {
            string notes = L.Language == ReleaseNotes.French && UpdateState.ChangelogFrench.Length > 0
                ? UpdateState.ChangelogFrench : UpdateState.Changelog;
            long older = UpdateState.OlderVersions;
            if (older > 0)
                // i18n: last line of the update notes; {0} is a number of mod versions whose notes are not listed
                notes += "\n\n" + L.T("Older versions not shown: {0}", older);
            return ChangelogFormatter.ToRichText(notes,
                // i18n: subheading of the notes of one mod version; {0} is the version number, e.g. 1.4.0
                version => L.T("Version {0}", version));
        }

        /// <summary>Our window is shown, at the top of the stack.</summary>
        public static bool IsShown(PopupBase popup = null)
        {
            UnifiedPopup instance = UnifiedPopup.instance;
            return s_popup != null && (popup == null || popup == s_popup) && instance != null
                && instance.popupStack.Count > 0 && instance.popupStack.Peek() == s_popup && UnifiedPopup.IsVisible();
        }

        public static void Show(PopupBase popup)
        {
            Close();
            UnifiedPopup.Push(popup);
            s_popup = popup;
            UpdaterPopupLayout.Apply();
            SetBody(null);
        }

        /// <summary>Replaces the body text of our window (progress); null: aligns again only.</summary>
        public static void SetBody(string text)
        {
            TextMeshProUGUI body = UnifiedPopup.instance != null ? UnifiedPopup.instance.bodyText : null;
            if (body == null)
                return;
            body.alignment = TextAlignmentOptions.TopLeft;
            if (text != null && body.text != text)
            {
                body.text = text;
                UpdaterPopupScroll.Refit();  // keeps the scroll position
            }
        }

        /// <summary>
        /// Every frame: a vanilla window stacked on ours gets the vanilla layout back (otherwise its short text, centered
        /// in our scrolling area, may leave the view); ours gets its layout back when it returns.
        /// </summary>
        public static void Tick()
        {
            if (s_popup == null)
                return;
            bool shown = IsShown();
            if (!shown && UpdaterPopupLayout.IsApplied)
            {
                UpdaterPopupLayout.Restore();
                s_covered = true;
            }
            else if (shown && s_covered)
            {
                s_covered = false;
                UpdaterPopupLayout.Apply();
                SetBody(null);
            }
        }

        public static void Close()
        {
            UpdaterPopupLayout.Restore();
            if (IsShown())
                UnifiedPopup.Pop();
            s_popup = null;
            s_covered = false;
        }
    }
}

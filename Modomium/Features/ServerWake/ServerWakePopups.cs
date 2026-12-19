using System;

namespace Modomium.Features.ServerWake
{
    /// <summary>
    /// Vanilla windows (<c>UnifiedPopup</c>) of the wake-up: cancellable wait with live text, choice after a failure.
    /// Vanilla callbacks do not close the window: <see cref="Close"/> removes it if it is at the top of the stack.
    /// </summary>
    internal static class ServerWakePopups
    {
        /// <summary>"Waking up …" wait with a Cancel button; texts read again every frame.</summary>
        public static PopupBase ShowWaiting(Func<string> header, Func<string> body, Action cancel)
        {
            if (!UnifiedPopup.IsAvailable())
                return null;
            var popup = new CancelableTaskPopup(() => header(), () => body(), () => false, () => cancel());
            UnifiedPopup.Push(popup);
            return popup;
        }

        /// <summary>Two choices with free labels (right button = <paramref name="rightLabel"/>).</summary>
        public static PopupBase ShowChoice(string header, string text, string rightLabel, Action right, string leftLabel, Action left)
        {
            if (!UnifiedPopup.IsAvailable())
                return null;
            var popup = new YesNoPopup(header, text, () => right(), () => left(), localizeText: false);
            UnifiedPopup.Push(popup);
            UnifiedPopup.instance.buttonRightText.text = rightLabel;
            UnifiedPopup.instance.buttonLeftText.text = leftLabel;
            return popup;
        }

        /// <summary>Removes <paramref name="popup"/> if it is the window shown.</summary>
        public static void Close(PopupBase popup)
        {
            if (popup == null || !UnifiedPopup.IsAvailable())
                return;
            var stack = UnifiedPopup.instance.popupStack;
            if (stack.Count > 0 && stack.Peek() == popup)
                UnifiedPopup.Pop();
        }
    }
}

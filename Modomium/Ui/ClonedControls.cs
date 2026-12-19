using UnityEngine;
using UnityEngine.UI;

namespace Modomium.Ui
{
    /// <summary>New events for a cloned or repurposed vanilla control, click sound included.</summary>
    internal static class ClonedControls
    {
        /// <summary>Replaces onClick (the template's persistent listeners target the vanilla component).</summary>
        public static Button.ButtonClickedEvent NewOnClick(Button button)
        {
            button.onClick = new Button.ButtonClickedEvent();
            RebindClickSound(button);
            return button.onClick;
        }

        public static Toggle.ToggleEvent NewOnValueChanged(Toggle toggle)
        {
            toggle.onValueChanged = new Toggle.ToggleEvent();
            RebindClickSound(toggle);
            return toggle.onValueChanged;
        }

        /// <summary>
        /// ButtonSfx (since Valheim 1.0.17) subscribes to onClick / onValueChanged in OnEnable: an active clone is
        /// subscribed to the replaced event, and RemoveAllListeners unsubscribes it. Disabling then enabling it again
        /// resubscribes it to the current event (no effect on an inactive object, which subscribes when activated).
        /// </summary>
        public static void RebindClickSound(Component control)
        {
            var sfx = control.GetComponent<ButtonSfx>();
            if (sfx == null || !sfx.isActiveAndEnabled) return;
            sfx.enabled = false;
            sfx.enabled = true;
        }
    }
}

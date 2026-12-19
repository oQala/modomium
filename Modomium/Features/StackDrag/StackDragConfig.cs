using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.StackDrag
{
    /// <summary>Settings of the "fine stack handling with the mouse" feature.</summary>
    internal static class StackDragConfig
    {
        public static ConfigEntry<bool> Enabled { get; private set; }
        public static ConfigEntry<float> DoubleClickSeconds { get; private set; }

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("StackDrag", "Enabled", true,
                new ConfigDescription("Alt + click takes 1 unit; with a stack in hand: Ctrl/Alt + click places 1, Shift + click opens "
                    + "the split window for that slot, dragging with the button held places 1 unit per empty slot passed over; "
                    + "double-click gathers identical stacks.",
                    null, new SettingLabel("Enabled")));
            DoubleClickSeconds = config.Bind("StackDrag", "DoubleClickSeconds", 0.4f,
                new ConfigDescription("Maximum delay between the two clicks of a double-click, in seconds.",
                    new AcceptableValueRange<float>(0.1f, 1f))); // cfg only, not in the settings window
        }
    }
}

using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.CraftFromChests
{
    /// <summary>Settings of the "crafting and building from chests" feature.</summary>
    internal static class CraftFromChestsConfig
    {
        public static ConfigEntry<bool> Enabled { get; private set; }
        public static ConfigEntry<float> Range { get; private set; }
        public static ConfigEntry<bool> ChestsFirst { get; private set; }
        public static ConfigEntry<bool> MillOats { get; private set; }
        public static ConfigEntry<bool> LogPulls { get; private set; }
        public static ConfigEntry<bool> AuditLog { get; private set; }

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("CraftFromChests", "Enabled", true,
                new ConfigDescription("Crafting, upgrading, building with the hammer, refuelling fires (torches, lamps, "
                    + "braziers, smelters) and loading single-input stations (wood in the charcoal kiln, flax in the "
                    + "spinning wheel, soft tissue in the Eitr Refinery, grain in the windmill) take ingredients from the chests, "
                    + "carts and ships in range (nearest first) and from the inventory.",
                    null, new SettingLabel("Enabled")));
            Range = config.Bind("CraftFromChests", "Range", 50f,
                new ConfigDescription("Distance, in metres around the player, up to which a chest can be used. "
                    + "Beyond roughly 64 to 128 m, depending on where you stand, a chest is never used.",
                    new AcceptableValueRange<float>(2f, 150f), new SettingLabel("Chest range (m)")));
            ChestsFirst = config.Bind("CraftFromChests", "ChestsFirst", true,
                new ConfigDescription("Takes from chests before the inventory (otherwise the inventory first, then chests). "
                    + "Ctrl + click (Craft button, placing a piece) or Ctrl + E (refuelling a fire) uses the reverse order.",
                    null, new SettingLabel("Chests before inventory")));
            MillOats = config.Bind("CraftFromChests", "MillOats", false,
                new ConfigDescription("The windmill takes oats (seeds first, then oats) from chests rather than barley. "
                    + "Grain carried by the player always goes first; the other grain is the fallback.",
                    null, new SettingLabel("Windmill: oats rather than barley")));
            LogPulls = config.Bind("CraftFromChests", "LogPulls", false,
                "Writes every withdrawal from a chest to the log: item, amount, chest, distance. cfg file only.");
            AuditLog = config.Bind("CraftFromChests", "AuditLog", false,
                "Writes everything the mod does with chests (withdrawals, quick stash, refreshes, cancelled actions, timings) "
                + "to one file per game session in BepInEx/chest-audit, to track down a lost or duplicated item. The 20 latest "
                + "files are kept, without any player name. cfg file only.");
        }
    }
}

using Modomium.Features.CraftFromChests.Audit;
using UnityEngine;

namespace Modomium.Features.CraftFromChests.SelfTest
{
    /// <summary>
    /// Console command <c>modomium_chesttest</c>: checks in game, without a second player, that nothing is lost or
    /// duplicated when someone else's change to a chest arrives just before ours (<see cref="ChestTestScenarios"/>). Only
    /// in a solo world, on temporary chests of its own. Run again during a run, it cancels it. The network itself is not
    /// covered: the other player's changes are imitated. Developer tool: English only, never translated.
    /// </summary>
    internal static class ChestTestCommand
    {
        private const string Command = "modomium_chesttest";
        /// <summary>The temporary chests float a few metres above the player.</summary>
        private const float MinRange = 8f;

        private static GameObject s_host;
        private static ChestTestRunner s_runner;

        public static void Install(GameObject host)
        {
            s_host = host;
            _ = new Terminal.ConsoleCommand(Command,
                "Modomium: shared chest test on temporary chests, solo world only (under a minute, stay still); run again to cancel",
                new Terminal.ConsoleEvent(Run));
        }

        public static void Unload()
        {
            Terminal.commands.Remove(Command);
            if (s_runner != null) s_runner.Stop("mod unloaded");
            s_runner = null;
        }

        private static void Run(Terminal.ConsoleEventArgs args)
        {
            if (s_runner != null)
            {
                s_runner.Stop("cancelled (command run again)");
                return;
            }
            string refusal = Refusal();
            TestItems items = refusal == null ? TestItems.Choose(Player.m_localPlayer, out refusal) : null;
            if (items == null)
            {
                args.Context?.AddString("Modomium chest test refused: " + refusal);
                Plugin.Log.LogInfo("ChestTest: refused: " + refusal);
                return;
            }
            s_runner = s_host.AddComponent<ChestTestRunner>();
            s_runner.Begin(args.Context, items);
        }

        private static string Refusal()
        {
            Player player = Player.m_localPlayer;
            if (s_host == null) return "no host object";
            if (player == null || ZNet.instance == null || InventoryGui.instance == null) return "run it in a world";
            if (!IsAlone()) return "solo world only: this game must be the server, with no other player connected";
            if (!ChestAudit.Active) return "needs dev mode or [CraftFromChests] AuditLog = true";
            if (!CraftFromChestsConfig.Enabled.Value || !QuickStash.QuickStash.Active()) return "needs CraftFromChests and QuickStash enabled";
            if (CraftFromChestsConfig.Range.Value < MinRange) return $"needs a chest range of at least {MinRange} m";
            if (player.IsDead() || player.IsTeleporting()) return "character dead or teleporting";
            if (InventoryGui.IsVisible() || player.GetCurrentCraftingStation() != null) return "close the inventory and leave the crafting station";
            if (player.NoCostCheat() || ZoneSystem.instance.GetGlobalKey(GlobalKeys.NoCraftCost) || ZoneSystem.instance.GetGlobalKey(GlobalKeys.NoBuildCost))
                return "crafting or building is free here";
            if (player.m_inventory.GetEmptySlots() < 2) return "needs 2 free inventory slots";
            return null;
        }

        /// <summary>This game is the server and nobody else is connected, not even loading.</summary>
        internal static bool IsAlone() =>
            ZNet.instance != null && ZNet.instance.IsServer() && ZNet.instance.GetPeers().Count == 0 && ZNet.instance.GetNrOfPlayers() <= 1;

        public static void Finished(ChestTestRunner runner)
        {
            if (s_runner == runner) s_runner = null;
        }
    }
}

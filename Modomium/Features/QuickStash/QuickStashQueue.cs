using System.Collections.Generic;
using Modomium.Features.CraftFromChests;
using Modomium.Features.CraftFromChests.Audit;
using Modomium.I18n;
using UnityEngine;

namespace Modomium.Features.QuickStash
{
    /// <summary>
    /// Stashes waiting for the ownership of their chests (<see cref="StashWait"/>), up to 15 s from the click: silence is
    /// not a refusal (owner gone or loading, server slow to hand the chest over after a portal). The item leaves the
    /// inventory only on the frame where the chest is ours, still usable, and its content refreshed. Every frame, in click
    /// order (<see cref="StashRules"/>): chest received → stored; chest refused, opened by someone else, too far, destroyed,
    /// manual, etc., or fuller than planned → the rest goes to the other suitable chests, otherwise the wait ends with a
    /// message. Whatever the player does with the item ends it silently (<see cref="StackWatch"/>), a teleport ends them all.
    /// The chest is held while the wait lasts (short hold renewed every frame, which runs out by itself after the stash): a
    /// competing request arriving just after we got ownership is refused instead of taking it back before the stash.
    /// </summary>
    internal static class QuickStashQueue
    {
        private const float HoldRenew = 0.5f;

        private static readonly List<StashWait> s_waits = new List<StashWait>();
        /// <summary>Who teleported with stashes waiting: told on arrival, the screen being black meanwhile.</summary>
        private static Player s_traveller;

        /// <summary>For the inventory display (<see cref="StashSlotView"/>); do not modify.</summary>
        public static List<StashWait> Waits => s_waits;

        public static bool Contains(ItemDrop.ItemData item) => s_waits.Exists(w => w.Item == item);

        public static void Enqueue(StashWait wait) => s_waits.Add(wait);

        /// <summary>Second Ctrl + click on a waiting item: its wait is dropped (true).</summary>
        public static bool CancelByClick(ItemDrop.ItemData item)
        {
            int index = s_waits.FindIndex(w => w.Item == item);
            if (index < 0) return false;
            s_waits[index].End("clicked-again");
            RemoveAt(index);
            return true;
        }

        /// <summary>Every frame (<c>InventoryGui.Update</c>, inventory open or not).</summary>
        public static void Tick(InventoryGui gui)
        {
            TellArrival();
            if (s_waits.Count == 0 || !StillPlaying()) return;
            StashMessage message = StashMessage.None;
            for (int i = 0; i < s_waits.Count; i++)
            {
                StashWait wait = s_waits[i];
                message = StashRules.Max(message, AdvanceSafely(gui, wait));
                if (wait.Targets.Count == 0) RemoveAt(i--);
            }
            Show(message);
        }

        /// <summary>False, with every wait dropped, if the player is no longer there to see them end.</summary>
        private static bool StillPlaying()
        {
            Player player = Player.m_localPlayer;
            if (player == null || player.IsDead() || !QuickStashConfig.Enabled.Value || s_waits.Exists(w => w.Player != player))
            {
                DropAll("interrupted");
                return false;
            }
            if (!player.IsTeleporting()) return true;
            DropAll("teleport");
            s_traveller = player;
            return false;
        }

        private static void DropAll(string reason)
        {
            foreach (StashWait wait in s_waits) wait.End(reason);
            while (s_waits.Count > 0) RemoveAt(s_waits.Count - 1);
        }

        private static void RemoveAt(int index)
        {
            StashSlotView.Forget(s_waits[index].Item);
            s_waits.RemoveAt(index);
        }

        private static void TellArrival()
        {
            if (s_traveller is null) return;
            Player player = Player.m_localPlayer;
            bool here = player != null && ReferenceEquals(player, s_traveller) && !player.IsDead();
            if (here && player.IsTeleporting()) return;
            s_traveller = null;
            if (here) Show(StashMessage.Cancelled);
        }

        /// <summary>A wait that fails is dropped: it must neither start again on every frame nor stop the others.</summary>
        private static StashMessage AdvanceSafely(InventoryGui gui, StashWait wait)
        {
            try { return Advance(gui, wait); }
            catch (System.Exception e)
            {
                Plugin.Log.LogError($"QuickStash: pending stash dropped: {e}");
                ChestAudit.Failed("pending stash", e);
                wait.Targets.Clear();
                return StashMessage.Cancelled;
            }
        }

        private static StashMessage Advance(InventoryGui gui, StashWait wait)
        {
            string touched = wait.Touched(gui);
            if (touched != null)
            {
                wait.End(touched);
                return StashMessage.None;
            }
            var message = StashMessage.None;
            var whyLeft = StashMessage.None;
            int left = 0;
            for (int i = 0; i < wait.Targets.Count; i++)
            {
                StashTarget target = wait.Targets[i];
                ChestUse use = NearbyChests.Check(target.Chest, wait.Player.transform.position);
                bool refused = target.Refused;
                StashStep step = StashRules.Next(target.IsOurs, use, refused, wait.Waited);
                if (step == StashStep.Wait)
                {
                    ChestReservation.Hold(target.Chest, HoldRenew);
                    target.Request();
                    continue;
                }
                // Out of the list before anything is written: an exception must not store the item again on the next frame
                wait.Targets.RemoveAt(i--);
                if (step == StashStep.GiveUp)
                {
                    wait.Note(target, "timeout");
                    message = StashMessage.NotResponding;
                    continue;
                }
                int rest = step == StashStep.Store ? Store(gui, wait, target) : Leave(wait, target, use, refused);
                if (rest == 0) continue;
                left += rest;
                whyLeft = StashRules.Max(whyLeft, step == StashStep.Store ? StashMessage.Full : StashRules.WhenLeft(use, refused));
            }
            return left == 0 ? message : StashRules.Max(message, Retarget(wait, left, whyLeft));
        }

        /// <summary>Stores what fits; returns what does not.</summary>
        private static int Store(InventoryGui gui, StashWait wait, StashTarget target)
        {
            int stored = QuickStash.Stash(gui, wait.Source, wait.Item, target.Amount, target.Chest);
            wait.Watch.Stored(wait.Item.m_stack);
            if (stored > 0)
            {
                Plugin.Log.LogInfo($"QuickStash: stored after waiting {wait.Waited:0.00} s for the chest");
                ChestAudit.Waited(ChestAction.Stash, "stored", target.Chest, wait.Waited);
            }
            target.Amount -= stored;
            if (target.Amount == 0) return 0;
            wait.RuledOut.Add(target.Chest);
            wait.Note(target, "full");
            return target.Amount;
        }

        private static int Leave(StashWait wait, StashTarget target, ChestUse use, bool refused)
        {
            if (refused) wait.RuledOut.Add(target.Chest);
            wait.Note(target, StashRules.Reason(use));
            return target.Amount;
        }

        /// <summary>
        /// Shares <paramref name="amount"/> between the other suitable chests, as on a click; the ones already ours are
        /// written to on the next frame. Returns <paramref name="why"/> if something is left without a chest.
        /// </summary>
        private static StashMessage Retarget(StashWait wait, int amount, StashMessage why)
        {
            foreach (KeyValuePair<Container, int> part in QuickStash.Plan(wait.Source, wait.Item, amount, wait))
            {
                wait.Add(part.Key, part.Value);
                amount -= part.Value;
                Plugin.Log.LogInfo($"QuickStash: {part.Value} × {QuickStash.Name(wait.Item)} sent to another chest, {part.Key.m_name}");
                ChestAudit.Waited(ChestAction.Stash, "sent-elsewhere", part.Key, wait.Waited);
            }
            return amount > 0 ? why : StashMessage.None;
        }

        private static void Show(StashMessage message)
        {
            if (message == StashMessage.None) return;
            Player.m_localPlayer.Message(MessageHud.MessageType.Center, Text(message));
        }

        private static string Text(StashMessage message) => message switch
        {
            StashMessage.InUse => "$msg_inuse",
            StashMessage.Full => QuickStash.FullMessage,
            // i18n: short message in the centre of the screen: the item to store stays in the inventory, the game never
            // handed the chest over (slow connection, etc.)
            StashMessage.NotResponding => L.T("The chest is not responding, try again"),
            // i18n: short message in the centre of the screen: an item was waiting to be stored in a chest, the player
            // walked away or teleported, or the chest is gone; the item stays in the inventory
            _ => L.T("Stash cancelled"),
        };

        /// <summary>Hot reload.</summary>
        public static void Unload()
        {
            s_waits.Clear();
            s_traveller = null;
            StashSlotView.Unload();
        }
    }
}

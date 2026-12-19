using System.Collections.Generic;
using Modomium.Features.CraftFromChests;
using Modomium.Net;
using UnityEngine;

namespace Modomium.Features.ItemFlight
{
    /// <summary>
    /// Flights seen by the other players: every actual transfer (crafting at consumption, placement, fire, QuickStash) is
    /// broadcast to every peer by a routed message (<see cref="RoutedChannel"/>, relayed by the vanilla server).
    /// On reception, a withdrawal is only replayed if its chest is loaded locally: no other distance filter.
    /// </summary>
    internal static class FlightBroadcast
    {
        /// <summary>Packet format; a packet of another version is ignored (player on another version of the mod).</summary>
        private const byte FormatVersion = 1;
        private const byte ToPoint = 0;
        private const byte ToChest = 1;

        private static readonly RoutedChannel s_channel = new RoutedChannel("Modomium_ItemFlight", OnReceive);

        public static void Install() => s_channel.Install();

        public static void Unload() => s_channel.Unload();

        /// <summary>Chest withdrawals flying to <paramref name="destination"/> (station, ghost, fire, player).</summary>
        public static void SendToPoint(List<Pull> pulls, Vector3 destination)
        {
            var entries = new List<Pull>();
            foreach (Pull pull in pulls)
                if (ChestId(pull.Chest) != ZDOID.None && pull.Item != null && pull.Amount > 0) entries.Add(pull);
            if (entries.Count > 0) Send(ToPoint, destination, ZDOID.None, entries);
        }

        /// <summary>QuickStash: the item leaves from the sender's center, followed on reception if she is loaded there.</summary>
        public static void SendToChest(Player sender, ItemDrop item, int amount, Container chest)
        {
            if (sender == null || item == null || amount <= 0 || ChestId(chest) == ZDOID.None) return;
            Send(ToChest, sender.GetCenterPoint(), sender.GetZDOID(), new List<Pull> { new Pull(chest, item, amount) });
        }

        private static void Send(byte kind, Vector3 point, ZDOID sender, List<Pull> entries)
        {
            var pkg = new ZPackage();
            pkg.Write(FormatVersion);
            pkg.Write(kind);
            pkg.Write(point);
            pkg.Write(sender);
            if (entries.Count > FlightLimits.MaxEntries)
                entries = entries.GetRange(0, FlightLimits.MaxEntries);  // the receiver reads no more
            pkg.Write(entries.Count);
            foreach (Pull pull in entries)
            {
                pkg.Write(ChestId(pull.Chest));
                pkg.Write(pull.Item.gameObject.name.GetStableHashCode());
                pkg.Write(pull.Amount);
            }
            s_channel.SendToEverybody(pkg);
        }

        /// <summary>Packet from another player (external input: everything is validated, an unreadable packet is ignored).</summary>
        private static void OnReceive(long senderPeer, ZPackage pkg)
        {
            if (RoutedChannel.IsFromSelf(senderPeer)) return;
            if (!ItemFlightConfig.Enabled.Value || !ItemFlightConfig.ShowOthers.Value) return;
            try
            {
                if (pkg.ReadByte() != FormatVersion) return;
                byte kind = pkg.ReadByte();
                Vector3 point = pkg.ReadVector3();
                ZDOID sender = pkg.ReadZDOID();
                if (!FlightLimits.IsFinite(point.x, point.y, point.z)) return;
                List<Pull> pulls = ReadPulls(pkg, point);
                if (pulls.Count == 0) return;
                if (kind == ToPoint) ItemFlight.Launch(pulls, point, false);
                else if (kind == ToChest) ItemFlight.LaunchToChest(pulls[0].Item, pulls[0].Amount, SenderCenter(sender, point), pulls[0].Chest);
            }
            catch (System.Exception e)
            {
                s_channel.WarnUnreadable(e);
            }
        }

        /// <summary>
        /// Withdrawals whose chest and item exist here, chest within reach of <paramref name="point"/>; the others (chest
        /// not loaded, made-up point) are skipped, and entries beyond <see cref="FlightLimits.MaxEntries"/> are not read.
        /// </summary>
        private static List<Pull> ReadPulls(ZPackage pkg, Vector3 point)
        {
            int count = FlightLimits.EntriesToRead(pkg.ReadInt());
            if (count < 0) throw new System.IO.InvalidDataException("negative entry count");
            var pulls = new List<Pull>();
            for (int i = 0; i < count; i++)
            {
                ZDOID chestId = pkg.ReadZDOID();
                int itemHash = pkg.ReadInt();
                int amount = pkg.ReadInt();
                GameObject chestObject = ZNetScene.instance != null ? ZNetScene.instance.FindInstance(chestId) : null;
                Container chest = chestObject != null ? chestObject.GetComponent<Container>() : null;
                GameObject prefab = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab(itemHash) : null;
                ItemDrop item = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
                if (chest != null && item != null && amount > 0 && WithinReach(chest, point)) pulls.Add(new Pull(chest, item, amount));
            }
            return pulls;
        }

        private static bool WithinReach(Container chest, Vector3 point)
        {
            Vector3 offset = chest.transform.position - point;
            return FlightLimits.WithinReach(offset.x, offset.y, offset.z);
        }

        private static Vector3 SenderCenter(ZDOID sender, Vector3 fallback)
        {
            GameObject body = sender != ZDOID.None && ZNetScene.instance != null ? ZNetScene.instance.FindInstance(sender) : null;
            Player player = body != null ? body.GetComponent<Player>() : null;
            return player != null ? player.GetCenterPoint() : fallback;
        }

        private static ZDOID ChestId(Container chest)
        {
            ZDO zdo = chest != null && chest.m_nview != null ? chest.m_nview.GetZDO() : null;
            return zdo != null ? zdo.m_uid : ZDOID.None;
        }
    }
}

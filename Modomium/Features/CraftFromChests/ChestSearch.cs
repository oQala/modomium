using System.Collections.Generic;
using UnityEngine;

namespace Modomium.Features.CraftFromChests
{
    /// <summary>
    /// Which chests around a point can be used, nearest first: every <c>Container</c> carried by a <c>Piece</c> a player
    /// built (chests, carts, ships; excludes tombstones, dungeon chests and the treasure chests of the world), Obliterators
    /// aside, inside our own active area, accessible (private, ward), not in use by another player, owned by someone, and
    /// not marked manual (<see cref="ManualChest.ManualChest"/>). No cache here: <see cref="NearbyChests"/>.
    /// </summary>
    internal static class ChestSearch
    {
        private static readonly List<ChestCandidate> s_candidates = new List<ChestCandidate>();

        /// <summary>When not null, no other chest exists for the mod (<c>modomium_chesttest</c>).</summary>
        public static ICollection<Container> Only;

        /// <summary>Fills <paramref name="usable"/>; returns the number of containers in range before the tests.</summary>
        /// <param name="canWait">See <see cref="Examine"/>.</param>
        public static int Find(Vector3 center, float range, List<Container> usable, bool canWait = false)
        {
            ContainerRegistry.InRange(center, range, s_candidates);
            usable.Clear();
            long playerId = Game.instance.GetPlayerProfile().GetPlayerID();
            foreach (ChestCandidate candidate in s_candidates) Keep(candidate.Chest, candidate.Piece, playerId, usable, canWait);
            Sort(center, usable);
            return s_candidates.Count;
        }

        /// <summary>
        /// The same by going through every loaded piece, as before the registry: only to check it
        /// (<c>Audit.SearchCheck</c>). Returns the number of pieces in range.
        /// </summary>
        public static int FindAmongPieces(Vector3 center, float range, List<Container> usable)
        {
            var pieces = new List<Piece>();
            Piece.GetAllPiecesInRadius(center, range, pieces);
            usable.Clear();
            long playerId = Game.instance.GetPlayerProfile().GetPlayerID();
            foreach (Piece piece in pieces)
            {
                var container = piece.GetComponentInChildren<Container>();
                if (container != null) Keep(container, piece, playerId, usable, canWait: false);
            }
            Sort(center, usable);
            return pieces.Count;
        }

        private static void Keep(Container container, Piece piece, long playerId, List<Container> usable, bool canWait)
        {
            if (Examine(container, piece, playerId, canWait) == ChestUse.Usable && !usable.Contains(container)) usable.Add(container);
        }

        /// <summary>Whether a chest chosen earlier by someone who can wait can still be used: same tests as <see cref="Find"/>.</summary>
        public static ChestUse Check(Container chest, Vector3 center, float range)
        {
            if (!ChestContent.IsAlive(chest)) return ChestUse.Gone;
            s_candidates.Clear();
            ContainerRegistry.AddInRange(chest, center, range, s_candidates);
            var use = ChestUse.OutOfRange;
            long playerId = Game.instance.GetPlayerProfile().GetPlayerID();
            foreach (ChestCandidate candidate in s_candidates)
            {
                use = Examine(chest, candidate.Piece, playerId, canWait: true);
                if (use == ChestUse.Usable) break;
            }
            return use;
        }

        private static void Sort(Vector3 center, List<Container> chests) =>
            chests.Sort((a, b) => Vector3.Distance(center, a.transform.position)
                .CompareTo(Vector3.Distance(center, b.transform.position)));

        /// <param name="piece">Piece carrying the chest: the cart or the ship itself, whose container is a child without a piece.</param>
        /// <param name="canWait">
        /// The caller waits until the chest is ours (stashing): it may have no owner for a moment (the server is about to hand
        /// it to us, inside our active area) and be open on our side.
        /// </param>
        private static ChestUse Examine(Container container, Piece piece, long playerId, bool canWait)
        {
            if (Only != null && !Only.Contains(container)) return ChestUse.Excluded;
            if (!ChestContent.IsAlive(container)) return ChestUse.Gone;
            // Treasure chests of the world have no creator; whatever a player builds gets one (Player.PlacePiece)
            if (!piece.IsPlacedByPlayer() || ChestContent.Track(container).Incinerator) return ChestUse.Excluded;
            var nview = container.m_nview;
            // No owner: nobody can grant it to us
            if (!nview.HasOwner() && !canWait) return ChestUse.NoOwner;
            // Outside our active area the server never gives us the chest for good, and two owners become possible, even
            // with another player next to it. Same test as ZDOMan.ReleaseNearbyZDOS
            if (!ZNetScene.InActiveArea(nview.GetZDO().GetPosition(), ZNet.instance.GetReferencePosition())) return ChestUse.OutOfArea;
            if (container.m_privacy != Container.PrivacySetting.Public
                && (container.m_piece == null || !container.CheckAccess(playerId))) return ChestUse.NoAccess;
            if (container.m_checkGuardStone && !PrivateArea.CheckAccess(container.transform.position, 0f, false, false))
                return ChestUse.NoAccess;
            bool openHere = canWait && container.IsInUse() && nview.IsOwner();
            if (!openHere && IsBusy(container)) return ChestUse.InUse;
            return ManualChest.ManualChest.IsManual(container) ? ChestUse.Manual : ChestUse.Usable;
        }

        /// <summary>Open somewhere, or cart being pulled.</summary>
        private static bool IsBusy(Container container) =>
            container.IsInUse() || container.m_nview.GetZDO().GetInt(ZDOVars.s_inUse) == 1
            || (container.m_wagon != null && container.m_wagon.InUse());

        /// <summary>Hot reload.</summary>
        public static void Unload()
        {
            Only = null;
            s_candidates.Clear();
        }
    }
}

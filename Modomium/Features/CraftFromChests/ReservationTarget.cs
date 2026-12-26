using System.Collections.Generic;
using UnityEngine;

namespace Modomium.Features.CraftFromChests
{
    /// <summary>
    /// Next action of the player that would draw from chests, for early reservation (<see cref="ChestReservation"/>):
    /// selected recipe of the crafting panel (crafting or upgrading), piece chosen with the hammer, fuel of the aimed
    /// fire, smelter or cauldron, or input of the aimed station. Comparing two targets costs nothing (object identities);
    /// the withdrawal plan, however, goes through the chests.
    /// </summary>
    internal readonly struct ReservationTarget
    {
        /// <summary><c>Recipe</c>, <c>Piece</c> or object to refuel (<c>Fireplace</c>, <c>Smelter</c>, <c>CookingStation</c>); null: nothing to anticipate.</summary>
        private readonly Object m_subject;
        /// <summary>Item to upgrade (<c>ItemDrop.ItemData</c>, null when crafting) or fuel (<c>ItemDrop</c>).</summary>
        private readonly object m_detail;
        /// <summary>Chests / inventory order reversed: action started with Ctrl held, or crafting bar started that way.</summary>
        private readonly bool m_inverted;

        private ReservationTarget(Object subject, object detail, bool inverted)
        {
            m_subject = subject;
            m_detail = detail;
            m_inverted = inverted;
        }

        public bool SameAs(ReservationTarget other) =>
            ReferenceEquals(m_subject, other.m_subject) && ReferenceEquals(m_detail, other.m_detail)
            && m_inverted == other.m_inverted;

        /// <summary>Inventory open: selected recipe; otherwise hammer in hand: chosen piece; otherwise aimed object to refuel.</summary>
        public static ReservationTarget Current(Player player)
        {
            if (!CraftFromChestsPatch.Active(player)) return default;
            bool inverted = PullOrder.Inverted || PullOrder.CtrlHeld;
            if (InventoryGui.IsVisible())
            {
                var selected = InventoryGui.instance.m_selectedRecipe;
                return selected.Recipe == null ? default : new ReservationTarget(selected.Recipe, selected.ItemData, inverted);
            }
            if (player.InPlaceMode())
            {
                Piece piece = player.GetSelectedPiece();
                return piece == null ? default : new ReservationTarget(piece, null, inverted);
            }
            MonoBehaviour consumer = FuelFromChests.Hovered(player, out ItemDrop fuel);
            return consumer == null || fuel == null ? default : new ReservationTarget(consumer, fuel, inverted);
        }

        /// <summary>Chests (without duplicates) the action would draw from now; empty if it would draw nothing.</summary>
        public void Chests(Player player, List<Container> chests)
        {
            chests.Clear();
            if (m_subject == null) return;
            bool saved = PullOrder.Inverted;
            PullOrder.Inverted = m_inverted;
            try
            {
                var pulls = Pulls(player);
                if (pulls == null) return;
                foreach (var pull in pulls)
                    if (!chests.Contains(pull.Chest)) chests.Add(pull.Chest);
            }
            finally { PullOrder.Inverted = saved; }
        }

        /// <summary>Same forecast as consumption (single craft: the multiple amount is only known on click).</summary>
        private List<Pull> Pulls(Player player)
        {
            switch (m_subject)
            {
                case Recipe recipe:
                    return PullPlan.PredictRecipe(player, recipe, m_detail as ItemDrop.ItemData, 1)?.Pulls;
                case Piece piece:
                    return PullPlan.PredictPiece(player, piece)?.Pulls;
                case MonoBehaviour consumer when !FuelFromChests.IsFull(consumer, (ItemDrop)m_detail):
                    var pulls = new List<Pull>();
                    return FuelFromChests.PlanOne(player, (ItemDrop)m_detail, pulls) ? pulls : null;
                default:
                    return null;
            }
        }
    }
}

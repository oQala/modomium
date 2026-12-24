using System.Collections.Generic;

namespace Modomium.Features.SpiritCaller
{
    /// <summary>Recognises the Spirit Caller and its summons (the four prefabs that only this staff spawns).</summary>
    internal static class SpiritSummons
    {
        private const string StaffName = "$item_staff_spiritcaller";

        private static readonly HashSet<int> s_prefabs = new HashSet<int>
        {
            "Bjorn_spiritcaller".GetStableHashCode(),
            "Moose_spiritcaller".GetStableHashCode(),
            "Wolf_spiritcaller".GetStableHashCode(),
            "Boar_spiritcaller".GetStableHashCode(),
        };

        public static bool IsSummon(ZNetView view) =>
            view != null && view.IsValid() && s_prefabs.Contains(view.GetZDO().GetPrefab());

        /// <summary>A summon that follows this player: the game stores only her name, and counts summons the same way.</summary>
        public static bool IsSummonOf(ZNetView view, Player player) =>
            IsSummon(view) && view.GetZDO().GetString(ZDOVars.s_follow) == player.GetPlayerName();

        /// <summary>In hand, not sheathed.</summary>
        public static bool StaffInHand(Player player) => player.GetCurrentWeapon()?.m_shared.m_name == StaffName;
    }
}

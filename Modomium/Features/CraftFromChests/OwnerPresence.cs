namespace Modomium.Features.CraftFromChests
{
    /// <summary>
    /// Whether the owner of a chest is still there to answer. A client knows the others by the player list only (sent by
    /// the server every 2 s and at each departure), where a player is recognised by the session id in her character's id:
    /// kept while she is dead, empty from her respawn until she is back, and while she joins.
    /// </summary>
    internal static class OwnerPresence
    {
        /// <summary>
        /// False only if nobody of this session can be <paramref name="uid"/>: while a listed player has no character, she
        /// may be the one (a request too many goes nowhere and costs nothing).
        /// </summary>
        public static bool MayAnswer(long uid)
        {
            ZNet net = ZNet.instance;
            if (uid == 0L || net == null) return false;
            if (uid == ZNet.GetUID() || net.GetServerPeer()?.m_uid == uid || net.GetPeer(uid) != null) return true;
            foreach (ZNet.PlayerInfo info in net.GetPlayerList())
                if (info.m_characterID.UserID == uid || info.m_characterID.IsNone()) return true;
            return false;
        }
    }
}

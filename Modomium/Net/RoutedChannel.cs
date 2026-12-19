using System.Collections.Generic;
using HarmonyLib;

namespace Modomium.Net
{
    /// <summary>
    /// Routed message between players of the mod (<c>ZRoutedRpc</c>, <see cref="ZPackage"/> packet). Sent to everybody,
    /// it is relayed by the vanilla dedicated server without it knowing the message (<c>RPC_RoutedRPC</c> →
    /// <c>RouteRPC</c>); a player without the mod ignores it silently (unregistered hash); it also runs on the sender's
    /// side (<see cref="IsFromSelf"/>). <c>ZRoutedRpc</c> is recreated on every <c>ZNet.Awake</c> and has no
    /// unregistration, and its <c>Register</c> is a <c>Dictionary.Add</c>: the hash is removed from <c>m_functions</c>
    /// by hand before each registration and on unload (hot reload).
    /// </summary>
    internal sealed class RoutedChannel
    {
        private const float WarnSeconds = 60f;
        private static readonly List<RoutedChannel> s_installed = new List<RoutedChannel>();

        private readonly string m_name;
        private readonly int m_hash;
        private readonly System.Action<long, ZPackage> m_handler;
        private bool m_warned;
        private float m_nextWarn;
        private int m_muted;

        public RoutedChannel(string name, System.Action<long, ZPackage> handler)
        {
            m_name = name;
            m_hash = name.GetStableHashCode();
            m_handler = handler;
        }

        /// <summary>Registers the message now (reload during a game) and on every new session.</summary>
        public void Install()
        {
            if (!s_installed.Contains(this)) s_installed.Add(this);
            Register();
        }

        public void Unload()
        {
            s_installed.Remove(this);
            ZRoutedRpc.instance?.m_functions.Remove(m_hash);
        }

        /// <summary>Sends to every connected player, self included.</summary>
        public void SendToEverybody(ZPackage pkg)
        {
            if (ZRoutedRpc.instance == null || ZNet.instance == null) return;
            ZRoutedRpc.instance.InvokeRoutedRPC(ZRoutedRpc.Everybody, m_name, pkg);
        }

        public static bool IsFromSelf(long senderPeer) =>
            ZRoutedRpc.instance == null || senderPeer == ZRoutedRpc.instance.m_id;

        /// <summary>
        /// Warning for a packet that cannot be read (external input), at most one per <see cref="WarnSeconds"/> on this
        /// channel: a peer sending garbage in a loop must not flood the log. The others are counted in the next one.
        /// </summary>
        public void WarnUnreadable(System.Exception e)
        {
            float now = UnityEngine.Time.realtimeSinceStartup;
            if (m_warned && now < m_nextWarn)
            {
                m_muted++;
                return;
            }
            string muted = m_muted > 0 ? $", {m_muted} more since the last warning" : "";
            Plugin.Log.LogWarning($"{m_name}: unreadable packet from another player ({e.Message}{muted})");
            m_warned = true;
            m_nextWarn = now + WarnSeconds;
            m_muted = 0;
        }

        private void Register()
        {
            ZRoutedRpc rpc = ZRoutedRpc.instance;
            if (rpc == null) return;
            rpc.m_functions.Remove(m_hash);
            rpc.Register<ZPackage>(m_name, (sender, pkg) => m_handler(sender, pkg));
        }

        [HarmonyPatch(typeof(ZNet), "Awake", new System.Type[0])]
        private static class ZNetAwakePatch
        {
            private static void Postfix()
            {
                foreach (RoutedChannel channel in s_installed) channel.Register();
            }
        }
    }
}

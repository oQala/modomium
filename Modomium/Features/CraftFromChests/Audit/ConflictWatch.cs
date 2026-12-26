using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Modomium.Features.CraftFromChests.Audit
{
    /// <summary>
    /// Audit only: looks, among the objects received from the network, for a competing version of a chest we wrote less than
    /// 10 s ago (<see cref="WriteConflict"/>). The rest of the time, and with the audit off, the patch costs one test per
    /// packet. It only reads: the packet is given back at its starting position, and at the first surprise the watch stops.
    /// </summary>
    internal static class ConflictWatch
    {
        private const float KeepSeconds = 10f;

        private struct Entry
        {
            public ZDOID Chest;
            public float Time;
            public WriteMemo Memo;
        }

        private static readonly List<Entry> s_recent = new List<Entry>();
        private static bool s_stopped;

        public static void Remember(ZDO zdo, ChestWrite write) => s_recent.Add(new Entry
        {
            Chest = zdo.m_uid,
            Time = Time.time,
            Memo = new WriteMemo(write.RevisionBefore, zdo.DataRevision, zdo.OwnerRevision, zdo.GetByteArray(ZDOVars.s_items)),
        });

        public static void Unload() => s_recent.Clear();

        [HarmonyPatch(typeof(ZDOMan), "RPC_ZDOData", new System.Type[] { typeof(ZRpc), typeof(ZPackage) })]
        private static class ReceivePatch
        {
            private static void Prefix(ZPackage pkg)
            {
                if (s_recent.Count == 0 || s_stopped) return;
                s_recent.RemoveAll(entry => Time.time - entry.Time > KeepSeconds);
                if (s_recent.Count == 0) return;
                int start = pkg.GetPos();
                try { Scan(pkg); }
                catch (Exception e)
                {
                    s_stopped = true;
                    Plugin.Log.LogWarning($"CraftFromChests: conflict watch stopped, unreadable packet: {e.Message}");
                }
                finally { pkg.SetPos(start); }
            }
        }

        /// <summary>Same reading order as <c>ZDOMan.RPC_ZDOData</c>; the content of the other objects is skipped.</summary>
        private static void Scan(ZPackage pkg)
        {
            for (int moved = pkg.ReadInt(); moved > 0; moved--) pkg.ReadZDOID();
            while (true)
            {
                ZDOID id = pkg.ReadZDOID();
                if (id.IsNone()) return;
                ushort ownerRevision = pkg.ReadUShort();
                uint revision = pkg.ReadUInt();
                long owner = pkg.ReadLong();
                pkg.ReadVector3();
                int size = pkg.ReadInt();
                if (s_recent.Exists(entry => entry.Chest == id)) Compare(id, revision, ownerRevision, owner, pkg.ReadByteArray(size));
                else pkg.SetPos(pkg.GetPos() + size);
            }
        }

        private static void Compare(ZDOID id, uint revision, ushort ownerRevision, long owner, byte[] data)
        {
            bool conflict = false;
            foreach (Entry entry in s_recent)
            {
                if (entry.Chest != id) continue;
                if (WriteConflict.Contains(data, entry.Memo.Items)) return;  // our own content, or hers over the same items
                conflict |= WriteConflict.IsConflict(entry.Memo, revision, ownerRevision);
            }
            ZDO zdo = conflict ? ZDOMan.instance.GetZDO(id) : null;
            if (zdo == null) return;
            s_recent.RemoveAll(entry => entry.Chest == id);  // reported once
            ChestAudit.Conflicted(zdo, revision, ownerRevision, owner);
        }
    }
}

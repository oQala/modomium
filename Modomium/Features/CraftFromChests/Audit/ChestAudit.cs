using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using UnityEngine;

namespace Modomium.Features.CraftFromChests.Audit
{
    /// <summary>
    /// Audit of everything the mod does with chests, to check after a few sessions that nothing is lost or duplicated:
    /// one line per event (<see cref="AuditLine"/>) in <c>BepInEx/chest-audit/</c>, one file per game session
    /// (<c>LogOutput.log</c> is overwritten at each launch), summarised by <c>tools/chest-audit.py</c>. Active with the
    /// <c>AuditLog</c> option or in dev mode. Players appear by session id only, never by name.
    /// </summary>
    internal static class ChestAudit
    {
        public const string OpenReason = "open", FindReason = "find", StashReason = "stash";

        private const long MaxBytes = 4L * 1024 * 1024;
        private const int MaxFiles = 20;
        private const float FlushSeconds = 5f, SummarySeconds = 60f;
        /// <summary>Interval of the game's own check of each container.</summary>
        private const float GameCheckSeconds = 1f;
        /// <summary>File of this game session, kept across hot reloads.</summary>
        private const string PathKey = "Modomium.ChestAudit.Path";

        /// <summary>Marker put by <c>tools/deploy.sh --dev</c> (same file as the loader's <c>DevMarker</c>).</summary>
        private static readonly bool s_dev = File.Exists(Path.Combine(Paths.PluginPath, "Modomium", "dev-reload"));

        private static AuditFile s_file;
        private static bool s_broken;
        private static float s_nextFlush;
        private static float s_nextSummary;

        public static bool Active => !s_broken && (s_dev || CraftFromChestsConfig.AuditLog.Value);

        public static ItemCounts Contents(Inventory inventory)
        {
            var counts = new ItemCounts();
            foreach (ItemDrop.ItemData item in inventory.GetAllItems())
                counts.Add(item.m_shared.m_name, item.m_quality, item.m_stack);
            return counts;
        }

        /// <summary>Our refresh loaded another content: what changed, and for how long the game would have missed it.</summary>
        public static void Refreshed(Container chest, ChestTrack track, ItemCounts before, string reason)
        {
            var diff = ItemCounts.Diff(before, Contents(chest.m_inventory));
            if (diff.Count == 0) return;
            float next = track.GameCheck < 0f ? Time.time + GameCheckSeconds : Mathf.Max(Time.time, track.GameCheck + GameCheckSeconds);
            track.StaleUntil = next;
            var line = At("refresh", chest).Add("reason", reason).Add("diff", ItemCounts.Describe(diff)).Add("owner", Owner(chest));
            // Opened, the game would not have looked again before the window is closed
            Emit(reason == OpenReason ? line.Add("stale_ms", "until-closed") : line.AddMs("stale_ms", next - Time.time));
        }

        /// <summary>A write, conserved or not; "avoided": without our refresh it would have been made on a stale content.</summary>
        public static void Wrote(ChestWrite write)
        {
            if (!Active) return;
            Container chest = write.Chest;
            ChestTrack track = ChestContent.Track(chest);
            ZDO zdo = chest.m_nview.GetZDO();
            bool avoided = Time.time < track.StaleUntil;
            track.StaleUntil = -1f;
            AuditLine line = At("write", chest).Add("action", write.Action).Add("item", write.Item)
                .Add("qty", write.ChestCountAfter - write.ChestCountBefore)
                .Add("chest_before", write.ChestCountBefore).Add("chest_after", write.ChestCountAfter)
                .Add("inv_before", write.InventoryCountBefore).Add("inv_after", write.InventoryCountAfter)
                .Add("data_rev", $"{write.RevisionBefore}>{zdo.DataRevision}")
                .Add("owner_rev", $"{write.OwnerRevisionBefore}>{zdo.OwnerRevision}")
                .Add("owned_ms", track.OwnedFor).Add("avoided", avoided ? 1 : 0);
            Emit(line);
            ConflictWatch.Remember(zdo, write);
            if (write.Fault != null)
                Error(At("mismatch", chest).Add("action", write.Action).Add("item", write.Item).Add("fault", write.Fault)
                    .Add("diff", ItemCounts.Describe(write.ChestDiff)));
        }

        /// <summary>Everything taken for one action, chests and inventory.</summary>
        public static void Consumed(string action, int fromChests, int fromInventory, string missing, bool free)
        {
            if (!Active) return;
            AuditLine line = new AuditLine("consume").Add("action", action).Add("from_chests", fromChests)
                .Add("from_inventory", fromInventory).Add("missing", missing).Add("free", free ? 1 : 0);
            if (missing.Length > 0 && !free) Error(line);
            else Emit(line);
        }

        /// <summary>An action given up without moving anything. <paramref name="chest"/>: null if none in particular.</summary>
        public static void Cancelled(string action, string reason, Container chest, string detail)
        {
            if (Active) Emit(At("cancel", chest).Add("action", action).Add("reason", reason).Add("owner", Owner(chest)).Add("detail", detail));
        }

        /// <summary>End of a wait: ownership request ("ownership") or pending stash ("stash").</summary>
        public static void Waited(string what, string result, Container chest, float seconds)
        {
            if (Active) Emit(At("wait", chest).Add("for", what).Add("result", result).AddMs("waited_ms", seconds));
        }

        /// <summary>Exception caught in an effect: the kind and the place, the full text is in <c>LogOutput.log</c>.</summary>
        public static void Failed(string where, Exception e)
        {
            if (!Active) return;
            string at = (e.StackTrace ?? "").Split('\n')[0].Trim();
            Error(new AuditLine("exception").Add("where", where).Add("type", e.GetType().Name).Add("at", at));
        }

        /// <summary>Another player's version of the chest competes with one of our writes (<see cref="ConflictWatch"/>).</summary>
        public static void Conflicted(ZDO zdo, uint revision, ushort ownerRevision, long owner)
        {
            Plugin.Log.LogError($"CraftFromChests: two simultaneous writes on chest {zdo.m_uid}, one of them is lost");
            Error(new AuditLine("conflict").Add("chest", zdo.m_uid.ToString())
                .Add("data_rev", zdo.DataRevision).Add("their_data_rev", revision)
                .Add("owner_rev", zdo.OwnerRevision).Add("their_owner_rev", ownerRevision).Add("their_owner", owner));
        }

        /// <summary>The list of chests, by the registry and by a scan of every piece: durations, and any difference.</summary>
        public static void Scanned(double registryMicroseconds, double scanMicroseconds, int pieces, int inRange, int chests,
            ListDifference<Container> difference)
        {
            AuditLine line = new AuditLine("scan").Add("registry_us", registryMicroseconds).Add("scan_us", scanMicroseconds)
                .Add("pieces", pieces).Add("pieces_in_range", inRange).Add("chests", chests).Add("same", difference.None ? 1 : 0);
            if (difference.None)
            {
                Emit(line);
                return;
            }
            Plugin.Log.LogError($"CraftFromChests: chest registry differs from the pieces: {difference.Missing.Count} missing, {difference.Extra.Count} too many");
            Error(line.Add("first_at", difference.FirstAt).Add("missing", Ids(difference.Missing)).Add("extra", Ids(difference.Extra)));
        }

        /// <summary>The stock index gave another amount than the chests themselves.</summary>
        public static void Miscounted(string item, int quality, int indexed, int direct)
        {
            Plugin.Log.LogError($"CraftFromChests: stock index says {indexed} × {item}, the chests hold {direct}");
            Error(new AuditLine("miscount").Add("item", item).Add("quality", quality).Add("index", indexed).Add("direct", direct));
        }

        /// <summary>
        /// Start (<paramref name="result"/> null) and end of <c>modomium_chesttest</c>: <c>tools/chest-audit.py</c> leaves
        /// aside what lies between the two.
        /// </summary>
        public static void SelfTest(string result)
        {
            if (Active) Emit(result == null ? new AuditLine("test-begin") : new AuditLine("test-end").Add("result", result));
        }

        private static string Ids(List<Container> chests) =>
            string.Join(",", chests.ConvertAll(chest => ChestContent.IsAlive(chest) ? chest.m_nview.GetZDO().m_uid.ToString() : "gone"));

        /// <summary>Every frame of the local player.</summary>
        public static void Tick()
        {
            if (!Active) return;
            if (Time.time >= s_nextSummary)
            {
                s_nextSummary = Time.time + SummarySeconds;
                AuditLine summary = SearchTimings.TakeSummary(Time.frameCount);
                if (summary != null) Emit(summary);
            }
            if (Time.time < s_nextFlush) return;
            s_nextFlush = Time.time + FlushSeconds;
            Flush();
        }

        /// <summary>Hot reload or game exit: last summary, then writes what the buffer still holds.</summary>
        public static void Unload()
        {
            if (Active)
            {
                AuditLine summary = SearchTimings.TakeSummary(Time.frameCount);
                if (summary != null) Emit(summary);
            }
            Flush();
            s_file = null;
            ConflictWatch.Unload();
        }

        /// <summary>New line about a chest: name, id and distance to the player.</summary>
        private static AuditLine At(string kind, Container chest)
        {
            var line = new AuditLine(kind);
            if (!ChestContent.IsAlive(chest)) return line.Add("chest", "gone");
            Player player = Player.m_localPlayer;
            line.Add("chest", chest.m_nview.GetZDO().m_uid.ToString()).Add("type", chest.m_name);
            return player == null ? line : line.Add("dist", (double)Vector3.Distance(player.transform.position, chest.transform.position));
        }

        private static string Owner(Container chest)
        {
            if (!ChestContent.IsAlive(chest)) return "";
            ZDO zdo = chest.m_nview.GetZDO();
            return zdo.IsOwner() ? "us" : zdo.GetOwner().ToString();
        }

        private static void Error(AuditLine line)
        {
            Emit(line.Add("level", "ERROR"));
            Flush();
        }

        private static void Emit(AuditLine line) => Guard(() =>
        {
            s_file ??= OpenFile();
            s_file.Append(line.At(DateTime.Now));
        });

        private static void Flush() => Guard(() => s_file?.Flush());

        /// <summary>File trouble (disk full, folder not writable): the audit stops, never the transfer.</summary>
        private static void Guard(System.Action write)
        {
            if (s_broken) return;
            try { write(); }
            catch (Exception e)
            {
                s_broken = true;
                Plugin.Log.LogWarning($"CraftFromChests: chest audit stopped: {e.Message}");
            }
        }

        private static AuditFile OpenFile()
        {
            string known = AppDomain.CurrentDomain.GetData(PathKey) as string;
            AuditFile file = known != null && File.Exists(known)
                ? AuditFile.Resume(known, MaxBytes)
                : AuditFile.Create(Path.Combine(Paths.BepInExRootPath, "chest-audit"), DateTime.Now, MaxBytes, MaxFiles);
            AppDomain.CurrentDomain.SetData(PathKey, file.FilePath);
            file.Append(new AuditLine("session").Add("version", Plugin.Version).Add("format", 1)
                .Add("range", (double)CraftFromChestsConfig.Range.Value).Add("chests_first", CraftFromChestsConfig.ChestsFirst.Value ? 1 : 0)
                .Add("host", ZNet.instance != null && ZNet.instance.IsServer() ? 1 : 0)
                .Add("us", ZNet.instance != null ? ZNet.GetUID() : 0L).At(DateTime.Now));
            return file;
        }
    }
}

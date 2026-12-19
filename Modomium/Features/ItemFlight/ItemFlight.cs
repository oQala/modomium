using System.Collections.Generic;
using Modomium.Features.CraftFromChests;
using UnityEngine;

namespace Modomium.Features.ItemFlight
{
    /// <summary>Registry of flights in progress (cap, cancelling the flights of an interrupted craft, hot unload).</summary>
    internal static class ItemFlight
    {
        /// <summary>Gap between two copies of the same ingredient (they follow each other in a line).</summary>
        private const float TrainSeconds = 0.15f;
        /// <summary>Extra gap between two different ingredients leaving the same chest.</summary>
        private const float StaggerSeconds = 0.35f;

        private static readonly List<FlyingItem> s_flights = new List<FlyingItem>();
        private static readonly List<GameObject> s_lingering = new List<GameObject>();

        /// <summary>
        /// Sends the withdrawn items from the front face of their chest: several copies per type
        /// (<see cref="ItemFlightConfig.MaxPerType"/>), in a line along the same path, only the first carrying a trail.
        /// Created rank by rank (the first of each withdrawal, then the second ones, etc.): if
        /// <see cref="ItemFlightConfig.MaxInFlight"/> saturates, duplicates are missing, never a type.
        /// </summary>
        public static void Launch(List<Pull> pulls, Vector3 destination, bool fromCraft)
        {
            if (!ItemFlightConfig.Enabled.Value) return;
            int[] counts = Share(pulls);
            var starts = new float[pulls.Count];
            var phases = new float[pulls.Count];
            var perChest = new Dictionary<Container, float>();
            int ranks = 0;
            for (int i = 0; i < pulls.Count; i++)
            {
                if (counts[i] <= 0) continue;
                perChest.TryGetValue(pulls[i].Chest, out starts[i]);
                perChest[pulls[i].Chest] = starts[i] + counts[i] * TrainSeconds + StaggerSeconds;
                phases[i] = Random.value * Mathf.PI * 2f;
                ranks = Mathf.Max(ranks, counts[i]);
                if (CraftFromChestsConfig.LogPulls.Value)
                    Plugin.Log.LogInfo($"ItemFlight: {counts[i]} × {pulls[i].Item.name} from {pulls[i].Chest.m_name} to {destination}");
            }
            for (int n = 0; n < ranks; n++)
                for (int i = 0; i < pulls.Count; i++)
                {
                    if (counts[i] <= n) continue;
                    Vector3 from = Front(pulls[i].Chest.gameObject);
                    float delay = starts[i] + n * TrainSeconds;
                    if (!TryAdd(pulls[i].Item, from, destination, delay, phases[i], n == 0, fromCraft)) return;
                }
        }

        /// <summary>
        /// Reverse flight (QuickStash): up to <see cref="ItemFlightConfig.MaxPerType"/> copies in a line from
        /// <paramref name="from"/> (the inventory slot) to the front face of the chest, the first with a trail.
        /// </summary>
        public static void LaunchToChest(ItemDrop item, int amount, Vector3 from, Container chest)
        {
            if (!ItemFlightConfig.Enabled.Value || item == null || chest == null) return;
            int count = Mathf.Min(amount, ItemFlightConfig.MaxPerType.Value);
            Vector3 to = Front(chest.gameObject);
            float phase = Random.value * Mathf.PI * 2f;
            for (int n = 0; n < count; n++)
                if (!TryAdd(item, from, to, n * TrainSeconds, phase, n == 0, false)) return;
        }

        /// <summary>Creates and registers a flight; false when <see cref="ItemFlightConfig.MaxInFlight"/> is reached.</summary>
        private static bool TryAdd(ItemDrop item, Vector3 from, Vector3 to, float delay, float phase, bool withTrail, bool fromCraft)
        {
            s_flights.RemoveAll(f => f == null);
            if (s_flights.Count >= ItemFlightConfig.MaxInFlight.Value) return false;
            s_flights.Add(Create(item, from, to, delay, phase, withTrail, fromCraft));
            return true;
        }

        /// <summary>
        /// Number of animated copies for each withdrawal: at most <see cref="ItemFlightConfig.MaxPerType"/> per item type,
        /// first one per contributing chest (every chest is seen giving), the rest dealt out in turn without exceeding
        /// what each one provides.
        /// </summary>
        private static int[] Share(List<Pull> pulls)
        {
            var counts = new int[pulls.Count];
            var byItem = new Dictionary<string, List<int>>();
            for (int i = 0; i < pulls.Count; i++)
            {
                if (pulls[i].Chest == null || pulls[i].Item == null || pulls[i].Amount <= 0) continue;
                string name = pulls[i].Item.m_itemData.m_shared.m_name;
                if (!byItem.TryGetValue(name, out List<int> indexes))
                    byItem[name] = indexes = new List<int>();
                indexes.Add(i);
            }
            foreach (List<int> indexes in byItem.Values)
            {
                int budget = ItemFlightConfig.MaxPerType.Value;
                foreach (int i in indexes)
                    if (budget > 0) { counts[i] = 1; budget--; }
                bool grew = true;
                while (budget > 0 && grew)
                {
                    grew = false;
                    foreach (int i in indexes)
                    {
                        if (budget <= 0) break;
                        if (counts[i] <= 0 || counts[i] >= pulls[i].Amount) continue;
                        counts[i]++;
                        budget--;
                        grew = true;
                    }
                }
            }
            return counts;
        }

        private static FlyingItem Create(ItemDrop item, Vector3 from, Vector3 to, float delay, float phase, bool withTrail, bool fromCraft)
        {
            var root = new GameObject("ModomiumFlight");
            GameObject mesh = FlightVisuals.CreateItem(item, root.transform);
            GameObject trail = withTrail ? FlightVisuals.CreateTrail(root.transform) : null;
            float span = Mathf.Clamp01(Vector3.Distance(from, to) / CraftFromChestsConfig.Range.Value);
            float duration = Mathf.Lerp(ItemFlightConfig.MinDuration.Value, ItemFlightConfig.MaxDuration.Value, span);
            var flight = root.AddComponent<FlyingItem>();
            flight.FromCraft = fromCraft;
            flight.Setup(from, to, duration, delay, mesh.transform, trail, phase);
            return flight;
        }

        /// <summary>The craft has consumed its ingredients: its flights can no longer be cancelled.</summary>
        public static void CommitCraft()
        {
            foreach (var flight in s_flights)
                if (flight != null) flight.FromCraft = false;
        }

        /// <summary>The craft was interrupted: its items and their trails vanish.</summary>
        public static void CancelCraft()
        {
            foreach (var flight in s_flights.ToArray())
                if (flight != null && flight.FromCraft) flight.Cancel();
        }

        /// <summary>Front face of the chest (the prefab's <c>forward</c> direction), in the middle, at 60 % of its height; otherwise its position.</summary>
        public static Vector3 Front(GameObject target)
        {
            if (!FlightVisuals.TryGetBounds(target, out Bounds bounds)) return target.transform.position;
            Vector3 forward = target.transform.forward;
            float depth = (Mathf.Abs(forward.x) * bounds.size.x + Mathf.Abs(forward.z) * bounds.size.z) * 0.5f;
            return new Vector3(bounds.center.x, bounds.min.y + bounds.size.y * 0.6f, bounds.center.z) + forward * (depth + 0.1f);
        }

        /// <summary>Center of the object's renderers (a cauldron hanging from its tripod: the pot, not the top), otherwise its position.</summary>
        public static Vector3 Center(GameObject target)
        {
            return FlightVisuals.TryGetBounds(target, out Bounds bounds) ? bounds.center : target.transform.position;
        }

        internal static void Linger(GameObject trail, float seconds)
        {
            s_lingering.RemoveAll(t => t == null);
            s_lingering.Add(trail);
            Object.Destroy(trail, seconds);
        }

        internal static void Forget(FlyingItem flight)
        {
            s_flights.Remove(flight);
        }

        public static void Unload()
        {
            foreach (var flight in s_flights.ToArray())
                if (flight != null) Object.Destroy(flight.gameObject);
            foreach (var trail in s_lingering)
                if (trail != null) Object.Destroy(trail);
            s_flights.Clear();
            s_lingering.Clear();
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace Modomium.Features.ItemFlight
{
    /// <summary>
    /// Purely visual copies of the game's prefabs. Item: the prefab's <c>attach</c> child ("in hand" version, meshes
    /// only) if it exists, otherwise the whole prefab instantiated offline (<c>ZNetView.m_forceDisableInit</c>, the
    /// build ghost trick) and stripped to its renderers: no <c>ItemDrop</c> or physics, otherwise vanilla auto-pickup
    /// crashes on the copy (<c>Player.AutoPickup</c> dereferences its ZNetView).
    /// Trail: the particle-carrying children of an arrow's projectile prefab (<c>m_shared.m_attack.m_attackProjectile</c>),
    /// without the projectile itself.
    /// </summary>
    internal static class FlightVisuals
    {
        private static readonly Dictionary<string, GameObject> s_trailPrefabs = new Dictionary<string, GameObject>();

        public static GameObject CreateItem(ItemDrop item, Transform parent)
        {
            Transform attach = item.transform.Find("attach");
            GameObject copy;
            if (attach != null)
                copy = Object.Instantiate(attach.gameObject, parent, false);
            else
            {
                copy = InstantiateOffline(item.gameObject, parent);
                StripToVisuals(copy);
            }
            copy.name = "ModomiumFlight_" + item.name;
            copy.transform.localPosition = Vector3.zero;
            CenterOnParent(copy);
            return copy;
        }

        /// <summary>Centers the copy's renderers on its parent (a prefab's pivot is often at its base).</summary>
        private static void CenterOnParent(GameObject copy)
        {
            if (!TryGetBounds(copy, out Bounds bounds)) return;
            copy.transform.position += copy.transform.parent.position - bounds.center;
        }

        public static GameObject CreateTrail(Transform parent)
        {
            GameObject prefab = TrailPrefab(ItemFlightConfig.TrailItem.Value);
            if (prefab == null) return null;
            var root = new GameObject("ModomiumTrail");
            root.transform.SetParent(parent, false);
            bool any = false;
            foreach (Transform child in prefab.transform)
            {
                if (child.GetComponentInChildren<ParticleSystem>(true) == null) continue;
                Object.Instantiate(child.gameObject, root.transform, false);
                any = true;
            }
            if (!any)
            {
                Plugin.Log.LogWarning($"ItemFlight: no particles in the projectile of {ItemFlightConfig.TrailItem.Value}");
                s_trailPrefabs[ItemFlightConfig.TrailItem.Value] = null;
                Object.Destroy(root);
                return null;
            }
            StripToVisuals(root);
            TuneTrail(root);
            return root;
        }

        /// <summary>
        /// Keeps only the particle system named <c>TrailSystem</c> (the fire arrow has four: "trail" white sparks,
        /// "flames", "flames_local", "flare"), without the arrow mesh, turned into a wake: emitted per meter travelled
        /// (<c>TrailDensity</c>), motionless where emitted (no speed, rise, gravity or turbulence), lifetime
        /// <c>TrailLinger</c> seconds with a gradual fade.
        /// </summary>
        private static void TuneTrail(GameObject root)
        {
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                if (!(renderer is ParticleSystemRenderer)) Object.DestroyImmediate(renderer);
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
                Object.DestroyImmediate(filter);
            foreach (var system in root.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (system.name != ItemFlightConfig.TrailSystem.Value)
                {
                    Object.DestroyImmediate(system.GetComponent<ParticleSystemRenderer>());
                    Object.DestroyImmediate(system);
                    continue;
                }
                var emission = system.emission;
                emission.rateOverTime = 0f;
                emission.rateOverDistance = ItemFlightConfig.TrailDensity.Value;
                var main = system.main;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.gravityModifier = 0f;
                main.startSpeed = 0f;
                main.startLifetime = ItemFlightConfig.TrailLinger.Value;
                main.startSizeMultiplier *= ItemFlightConfig.TrailSize.Value;
                main.maxParticles = Mathf.Max(main.maxParticles, 5000);
                var shape = system.shape;
                shape.radius = ItemFlightConfig.TrailSpread.Value;
                shape.scale = Vector3.one;
                var velocity = system.velocityOverLifetime;
                velocity.enabled = false;
                var force = system.forceOverLifetime;
                force.enabled = false;
                var noise = system.noise;
                noise.enabled = false;
                Fade(system);
            }
            if (root.GetComponentInChildren<ParticleSystem>() == null)
                Plugin.Log.LogWarning($"ItemFlight: no particle system named \"{ItemFlightConfig.TrailSystem.Value}\" (TrailSystem option)");
        }

        /// <summary>Full opacity over the first third of the lifetime, then gradual fade-out.</summary>
        private static void Fade(ParticleSystem system)
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.33f), new GradientAlphaKey(0f, 1f) });
            var color = system.colorOverLifetime;
            color.color = gradient;
            color.enabled = true;
        }

        /// <summary>Stops emission (particles already emitted live out their lifetime): recipe of <c>Character.SetupContinuousEffect</c>.</summary>
        public static void StopEmission(GameObject trail)
        {
            foreach (var system in trail.GetComponentsInChildren<ParticleSystem>())
            {
                var emission = system.emission;
                emission.enabled = false;
                system.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        public static bool TryGetBounds(GameObject root, out Bounds bounds)
        {
            bounds = default;
            bool any = false;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>())
            {
                if (renderer is ParticleSystemRenderer) continue;
                if (any) bounds.Encapsulate(renderer.bounds);
                else { bounds = renderer.bounds; any = true; }
            }
            return any;
        }

        private static GameObject TrailPrefab(string itemName)
        {
            if (s_trailPrefabs.TryGetValue(itemName, out GameObject cached)) return cached;
            GameObject prefab = null;
            GameObject item = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab(itemName) : null;
            var drop = item != null ? item.GetComponent<ItemDrop>() : null;
            if (drop != null) prefab = drop.m_itemData.m_shared.m_attack.m_attackProjectile;
            if (prefab == null)
                Plugin.Log.LogWarning($"ItemFlight: no projectile for \"{itemName}\" (TrailItem option), flight without trail");
            s_trailPrefabs[itemName] = prefab;
            return prefab;
        }

        private static GameObject InstantiateOffline(GameObject prefab, Transform parent)
        {
            ZNetView.m_forceDisableInit = true;
            try { return Object.Instantiate(prefab, parent, false); }
            finally { ZNetView.m_forceDisableInit = false; }
        }

        /// <summary>Keeps only renderers, particles and lights: scripts first (some require the Rigidbody), then physics.</summary>
        private static void StripToVisuals(GameObject root)
        {
            foreach (var behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
                Object.DestroyImmediate(behaviour);
            foreach (var audio in root.GetComponentsInChildren<AudioSource>(true))
                Object.DestroyImmediate(audio);
            foreach (var joint in root.GetComponentsInChildren<Joint>(true))
                Object.DestroyImmediate(joint);
            foreach (var collider in root.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(collider);
            foreach (var body in root.GetComponentsInChildren<Rigidbody>(true))
                Object.DestroyImmediate(body);
        }
    }
}

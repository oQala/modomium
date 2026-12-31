using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Modomium.Features.CraftFromChests
{
    /// <summary>A chest and the piece that carries it: itself, or the cart or ship it is a child of.</summary>
    internal readonly struct ChestCandidate
    {
        public readonly Container Chest;
        public readonly Piece Piece;

        public ChestCandidate(Container chest, Piece piece)
        {
            Chest = chest;
            Piece = piece;
        }
    }

    /// <summary>
    /// Every container loaded with an inventory, noted as it wakes up: a base has thousands of pieces for a hundred chests,
    /// and going through all the pieces takes milliseconds. Build ghosts have no inventory, they are never noted.
    /// Destroyed ones leave at the next search.
    /// </summary>
    internal static class ContainerRegistry
    {
        private static readonly List<Container> s_all = new List<Container>();
        private static readonly List<Piece> s_carriers = new List<Piece>();

        public static int Count => s_all.Count;

        /// <summary>Hot reload: the containers already there will not wake up again.</summary>
        public static void Install()
        {
            s_all.Clear();
            foreach (Container container in Object.FindObjectsByType<Container>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Add(container);
        }

        public static void Add(Container container)
        {
            if (container.m_inventory != null) s_all.Add(container);
        }

        /// <summary>
        /// Same result as going through <c>Piece.GetAllPiecesInRadius</c> and taking <c>GetComponentInChildren</c> of each
        /// piece, in the same order (place in <c>Piece.s_allPieces</c>: it decides between chests at equal distance).
        /// The distance is the piece's, not the chest's.
        /// </summary>
        public static void InRange(Vector3 center, float range, List<ChestCandidate> found)
        {
            found.Clear();
            s_all.RemoveAll(container => container == null);
            foreach (Container container in s_all) AddInRange(container, center, range, found);
            found.Sort((a, b) => a.Piece.m_myListIndex.CompareTo(b.Piece.m_myListIndex));
        }

        /// <summary>The same for a single container: adds it to <paramref name="found"/> if it is in range.</summary>
        public static void AddInRange(Container container, Vector3 center, float range, List<ChestCandidate> found)
        {
            container.GetComponentsInParent(true, s_carriers);
            foreach (Piece piece in s_carriers)
            {
                if (piece.m_myListIndex < 0 || piece.gameObject.layer == Piece.s_ghostLayer
                    || !(Vector3.Distance(center, piece.transform.position) < range)) continue;
                // The piece may be inactive, or carry another container first
                if (piece.GetComponentInChildren<Container>() == container) found.Add(new ChestCandidate(container, piece));
            }
        }

        /// <summary>Hot reload.</summary>
        public static void Unload()
        {
            s_all.Clear();
            s_carriers.Clear();
        }
    }

    [HarmonyPatch(typeof(Container), "Awake", new System.Type[0])]
    internal static class ContainerAwakePatch
    {
        private static void Postfix(Container __instance) => ContainerRegistry.Add(__instance);
    }
}

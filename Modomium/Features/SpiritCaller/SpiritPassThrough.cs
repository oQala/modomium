using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Modomium.Features.SpiritCaller
{
    /// <summary>
    /// The local player walks through a summon, hers or another player's, that stays in her way: collision ignored between
    /// the two after a short push, given back once they are apart. Local physics only, whoever owns the creature.
    /// </summary>
    internal static class SpiritPassThrough
    {
        private sealed class Pair
        {
            public Character Summon;
            public Collider Player;
            public Collider[] Colliders;
            public float LastOverlap;
        }

        /// <summary>Seconds of pushing before walking through: the summon first gets a chance to step aside.</summary>
        private const float PushDelay = 0.5f;

        /// <summary>Seconds without contact that end a push, or without overlap that give the collision back.</summary>
        private const float ApartDelay = 0.25f;

        private static readonly List<Pair> s_pairs = new List<Pair>();
        private static Character s_pushed;
        private static float s_pushStart, s_lastPush;

        /// <summary>Each physics step of contact between the local player and another body.</summary>
        public static void OnContact(Player player, Collision collision)
        {
            Collider other = collision.collider;
            if (!SpiritCallerConfig.WalkThrough.Value || player.m_moveDir == Vector3.zero || other == null
                || other.attachedRigidbody == null || !IsWalkingInto(player, other))
                return;
            Character summon = other.attachedRigidbody.GetComponent<Character>();
            if (summon == null || !SpiritSummons.IsSummon(summon.m_nview))
                return;
            float now = Time.time;
            if (summon != s_pushed || now - s_lastPush > ApartDelay)
                s_pushStart = now;
            s_pushed = summon;
            s_lastPush = now;
            if (now - s_pushStart >= PushDelay)
                Ignore(player, summon);
        }

        /// <summary>Contact on the side she is moving towards; standing on the creature's back does not count.</summary>
        private static bool IsWalkingInto(Player player, Collider other)
        {
            Vector3 feet = player.transform.position;
            Bounds bounds = other.bounds;
            if (feet.y > bounds.max.y - 0.3f)
                return false;
            Vector3 center = player.GetCenterPoint();
            Vector3 toOther = other.ClosestPoint(center) - center;
            toOther.y = 0f;
            if (toOther.sqrMagnitude < 0.0001f)
            {
                toOther = bounds.center - center;
                toOther.y = 0f;
            }
            return Vector3.Dot(player.m_moveDir.normalized, toOther.normalized) > 0.3f;
        }

        private static void Ignore(Player player, Character summon)
        {
            Pair pair = null;
            foreach (Pair known in s_pairs)
                if (known.Summon == summon)
                    pair = known;
            if (pair == null)
            {
                pair = new Pair { Summon = summon, Player = player.GetCollider(), Colliders = summon.GetComponentsInChildren<Collider>() };
                s_pairs.Add(pair);
            }
            pair.LastOverlap = Time.time;
            SetIgnored(pair, true);
        }

        /// <summary>Each frame of the local player: gives back the collisions that are no longer needed.</summary>
        public static void Tick(Player player)
        {
            for (int i = s_pairs.Count - 1; i >= 0; i--)
            {
                Pair pair = s_pairs[i];
                if (pair.Summon != null && pair.Player != null && SpiritCallerConfig.WalkThrough.Value)
                {
                    // Riding: the game itself ignores the mount's collisions and gives them back when getting off.
                    if (player.IsAttached() || Overlaps(pair))
                        pair.LastOverlap = Time.time;
                    if (Time.time - pair.LastOverlap < ApartDelay)
                        continue;
                }
                SetIgnored(pair, false);
                s_pairs.RemoveAt(i);
            }
        }

        private static bool Overlaps(Pair pair)
        {
            Transform player = pair.Player.transform;
            foreach (Collider collider in pair.Colliders)
            {
                if (collider == null || collider.isTrigger)
                    continue;
                Transform other = collider.transform;
                if (Physics.ComputePenetration(pair.Player, player.position, player.rotation,
                    collider, other.position, other.rotation, out _, out _))
                    return true;
            }
            return false;
        }

        private static void SetIgnored(Pair pair, bool ignored)
        {
            if (pair.Player == null)
                return;
            foreach (Collider collider in pair.Colliders)
                if (collider != null && !collider.isTrigger)
                    Physics.IgnoreCollision(pair.Player, collider, ignored);
        }

        public static void Unload()
        {
            foreach (Pair pair in s_pairs)
                SetIgnored(pair, false);
            s_pairs.Clear();
            s_pushed = null;
        }
    }

    /// <summary>Source of the contacts: the message that every character already receives from the physics.</summary>
    [HarmonyPatch(typeof(Character), "OnCollisionStay", new[] { typeof(Collision) })]
    internal static class SpiritContactPatch
    {
        private static void Postfix(Character __instance, Collision collision)
        {
            Player player = Player.m_localPlayer;
            if (player != null && __instance == player)
                SpiritPassThrough.OnContact(player, collision);
        }
    }
}

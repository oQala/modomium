using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace Modomium.Features.SpiritCaller
{
    /// <summary>
    /// The summons stop at a distance from the player they follow, and move over when any player touches them.
    /// <c>BaseAI.Follow</c> (every tamed follower, 20 times per second, on the owner only) is reached only without a
    /// target: combat is untouched. Far away, the game's own code runs.
    /// </summary>
    [HarmonyPatch(typeof(BaseAI), "Follow", new[] { typeof(GameObject), typeof(float) })]
    internal static class SpiritFollowPatch
    {
        private sealed class State
        {
            public SpacingMode Mode = SpacingMode.Approach;
            public float NextStep;
            public int Side;
        }

        /// <summary>Seconds between two choices of direction: cheaper, and no trembling.</summary>
        private const float StepInterval = 0.2f;

        private static readonly ConditionalWeakTable<BaseAI, State> s_states = new ConditionalWeakTable<BaseAI, State>();

        private static bool Prefix(BaseAI __instance, GameObject go)
        {
            if (!SpiritCallerConfig.KeepDistance.Value || !SpiritSummons.IsSummon(__instance.m_nview))
                return true;
            Character summon = __instance.m_character;
            Player followed = go.GetComponent<Player>();
            if (followed == null || summon.InAttack() || __instance.GetTargetCreature() != null)
                return true;
            State state = s_states.GetOrCreateValue(__instance);
            float gap = Gap(summon, followed.transform.position);
            Player nearest = Nearest(summon, followed, gap, out float nearestGap);
            SpacingMode previous = state.Mode;
            state.Mode = FollowSpacing.Next(previous, gap, nearestGap, SpiritCallerConfig.Distance.Value);
            if (state.Mode == SpacingMode.Approach)
                return true;
            if (state.Mode == SpacingMode.Hold)
                __instance.StopMoving();
            else if (previous != SpacingMode.BackAway || Time.time >= state.NextStep)
                BackAway(__instance, summon, nearest, state);
            return false;
        }

        /// <summary>The player closest to the summon's body: the one it follows, or another one walking into it.</summary>
        private static Player Nearest(Character summon, Player followed, float followedGap, out float nearestGap)
        {
            Player nearest = followed;
            nearestGap = followedGap;
            foreach (Player other in Player.GetAllPlayers())
            {
                if (other == null || other == followed || other.IsDead())
                    continue;
                float gap = Gap(summon, other.transform.position);
                if (gap >= nearestGap)
                    continue;
                nearest = other;
                nearestGap = gap;
            }
            return nearest;
        }

        private static float Gap(Character summon, Vector3 point)
        {
            CapsuleCollider capsule = summon.GetCollider();
            Transform body = capsule.transform;
            float scale = body.lossyScale.x;
            Vector3 center = body.TransformPoint(capsule.center);
            Vector3 forward = body.forward;
            forward.y = 0f;
            forward.Normalize();
            return FollowSpacing.Gap(point.x, point.z, center.x, center.z, forward.x, forward.z,
                HalfLength(capsule) * scale, capsule.radius * scale, point.y - body.position.y);
        }

        /// <summary>Half of a lying capsule's axis (bear, moose); 0 for a standing one (wolf, boar).</summary>
        private static float HalfLength(CapsuleCollider capsule) =>
            capsule.direction == 2 ? Mathf.Max(0f, capsule.height * 0.5f - capsule.radius) : 0f;

        /// <summary>
        /// Moves at once in the chosen direction while the body turns: <c>MoveTowards</c> turns first, too slow to clear
        /// the way. Tries the wanted direction, then further and further to each side; stands still if none is free.
        /// </summary>
        private static void BackAway(BaseAI ai, Character summon, Player player, State state)
        {
            state.NextStep = Time.time + StepInterval;
            Vector3 away = summon.transform.position - player.transform.position;
            away.y = 0f;
            away = away.sqrMagnitude > 0.01f ? away.normalized : summon.transform.forward;
            // Blocked against the summon she has no speed left: her keys tell where she is heading (known only locally).
            Vector3 velocity = player == Player.m_localPlayer ? player.m_moveDir * 4f : player.GetVelocity();
            bool sideStep = FollowSpacing.Escape(away.x, away.z, velocity.x, velocity.z, ref state.Side, out float x, out float z);
            var wanted = new Vector3(x, 0f, z);
            for (int turn = 0; turn <= 90; turn += 45)
            {
                if (TryStep(ai, summon, wanted, turn, sideStep) || (turn > 0 && TryStep(ai, summon, wanted, -turn, sideStep)))
                    return;
            }
            ai.StopMoving();
        }

        private static bool TryStep(BaseAI ai, Character summon, Vector3 wanted, float turn, bool run)
        {
            Vector3 direction = Quaternion.Euler(0f, turn, 0f) * wanted;
            if (!IsFree(ai, summon, direction))
                return false;
            summon.SetMoveDir(direction);
            summon.SetRun(run);
            return true;
        }

        /// <summary>No obstacle, no drop, no deep water, no lava one step ahead.</summary>
        private static bool IsFree(BaseAI ai, Character summon, Vector3 direction)
        {
            CapsuleCollider capsule = summon.GetCollider();
            float reach = HalfLength(capsule) + capsule.radius + 1f;
            if (!ai.CanMove(direction, capsule.radius, reach))
                return false;
            Vector3 position = summon.transform.position;
            Vector3 ahead = position + direction * reach;
            // No ground found within reach, or ground that moves (boat): stay put.
            if (!ZoneSystem.instance.GetSolidHeight(ahead, out float height, 2))
                return false;
            if (position.y - height > Mathf.Max(1.5f, reach * 0.8f))
                return false;
            bool deepWater = height < ZoneSystem.instance.m_waterLevel - 1f;
            return (!deepWater || summon.IsSwimming()) && !ZoneSystem.instance.IsLava(ahead);
        }
    }
}

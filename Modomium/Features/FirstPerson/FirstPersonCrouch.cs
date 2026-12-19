using HarmonyLib;
using UnityEngine;

namespace Modomium.Features.FirstPerson
{
    /// <summary>
    /// The eye point (<c>Character.m_eye</c>) is a transform the game never moves (it only sets its rotation): when
    /// crouching, the vanilla camera stays at standing height. Crouching in first-person view, the camera is put at a
    /// fixed height above the feet, <see cref="FirstPersonConfig.CrouchEyeHeight"/> — fixed like the standing eye point,
    /// so as not to follow the sway of the sneaking animation. The vanilla smoothing of <c>m_currentBaseOffset</c>
    /// (SmoothDamp 0.5 s) is too slow for the transition: in first-person view, its vertical component is replaced by a
    /// short smoothing.
    /// </summary>
    internal static class FirstPersonCrouch
    {
        private const float SmoothTime = 0.1f;
        private static bool s_wasCrouching;
        private static bool s_smoothing;
        private static float s_currentY;
        private static float s_velocityY;

        /// <summary>After the vanilla computation of the base offset (eye point minus player position).</summary>
        internal static void Apply(Player player, ref Vector3 offset)
        {
            if (!player.IsCrouching())
            {
                s_wasCrouching = false;
                return;
            }
            offset.y = FirstPersonConfig.CrouchEyeHeight.Value;
            if (s_wasCrouching)
                return;
            s_wasCrouching = true;
            Plugin.Log.LogInfo($"FirstPerson: crouching, camera at {offset.y:F2} m");
        }

        /// <summary>After the vanilla smoothing: replaces the vertical component with a short smoothing.</summary>
        internal static void Smooth(GameCamera camera, Player player, float dt)
        {
            float targetY = camera.GetCameraBaseOffset(player).y;
            if (!s_smoothing)
            {
                s_smoothing = true;
                s_currentY = camera.m_currentBaseOffset.y;
                s_velocityY = 0f;
            }
            s_currentY = Mathf.SmoothDamp(s_currentY, targetY, ref s_velocityY, SmoothTime, 999f, dt);
            camera.m_currentBaseOffset.y = s_currentY;
            camera.m_offsetBaseVel.y = s_velocityY;
        }

        /// <summary>Outside first-person view: the vanilla smoothing resumes from the current value.</summary>
        internal static void StopSmoothing()
        {
            s_smoothing = false;
        }
    }

    /// <summary>Camera height when crouching.</summary>
    [HarmonyPatch(typeof(GameCamera), "GetCameraBaseOffset", typeof(Player))]
    internal static class FirstPersonCrouchOffsetPatch
    {
        private static void Postfix(Player player, ref Vector3 __result)
        {
            if (FirstPersonMode.Active && player == Player.m_localPlayer)
                FirstPersonCrouch.Apply(player, ref __result);
        }
    }

    /// <summary>Quick transition between standing and crouching.</summary>
    [HarmonyPatch(typeof(GameCamera), "UpdateBaseOffset", typeof(Player), typeof(float))]
    internal static class FirstPersonCrouchSmoothPatch
    {
        private static void Postfix(GameCamera __instance, Player player, float dt)
        {
            if (FirstPersonMode.Active && player == Player.m_localPlayer)
                FirstPersonCrouch.Smooth(__instance, player, dt);
            else
                FirstPersonCrouch.StopSmoothing();
        }
    }
}

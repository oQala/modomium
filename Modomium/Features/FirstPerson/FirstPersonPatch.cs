// The camera hooks of this file are ported from Landoria.FirstPerson (MIT License, Copyright (c) 2026 End3rbyte): see
// THIRD-PARTY-NOTICES.md at the repository root.
using HarmonyLib;
using UnityEngine;

namespace Modomium.Features.FirstPerson
{
    /// <summary>
    /// First-person view state. The game already holds the first-person camera: in <c>GameCamera.GetCameraOffset</c>,
    /// <c>m_distance &lt;= 0</c> puts the camera on <c>m_fpsOffset</c> from the eye, but the prefab's
    /// <c>m_minDistance</c> (&gt; 0) makes that branch unreachable. We free it (min 0, set on the fly as long as the
    /// camera carries its vanilla value, stored at that moment) and switch with hysteresis on the mouse wheel: under the
    /// vanilla minimum distance → 0; above 0 → vanilla minimum distance.
    /// <see cref="Wanted"/> survives death and cutscenes, <see cref="Active"/> does not.
    /// <see cref="Unload"/> gives the scene back vanilla (end of session, hot reload).
    /// </summary>
    internal static class FirstPersonMode
    {
        private const float Epsilon = 0.01f;

        /// <summary>The prefab's vanilla m_minDistance: distance when going back to third person.</summary>
        internal static float ReturnDistance { get; private set; } = 1f;
        /// <summary>First-person view chosen with the mouse wheel.</summary>
        internal static bool Wanted { get; private set; }
        /// <summary>First-person view actually applied (player alive, outside cutscenes and free fly).</summary>
        internal static bool Active { get; private set; }

        /// <summary>Stores the vanilla minimum distance if the camera still carries it, then allows distance 0.</summary>
        private static void ReleaseMinDistance(GameCamera camera)
        {
            if (camera.m_minDistance <= Epsilon)
                return;
            ReturnDistance = camera.m_minDistance;
            camera.m_minDistance = 0f;
            Plugin.Log.LogInfo($"FirstPerson: vanilla minimum distance {ReturnDistance}, m_fpsOffset {camera.m_fpsOffset}");
        }

        /// <summary>Gives back the vanilla minimum distance, without leaving the camera on the eye.</summary>
        private static void RestoreMinDistance(GameCamera camera)
        {
            if (camera.m_minDistance < ReturnDistance)
                camera.m_minDistance = ReturnDistance;
            if (camera.m_distance < ReturnDistance)
                camera.m_distance = ReturnDistance;
        }

        /// <summary>Mouse wheel hysteresis; after the clamp of m_distance, before the camera is placed.</summary>
        internal static void UpdateWanted(GameCamera camera)
        {
            if (!FirstPersonConfig.IsOn)
            {
                Wanted = false;
                RestoreMinDistance(camera); // disabled during the game
                return;
            }
            ReleaseMinDistance(camera);
            if (!Wanted && camera.m_distance < ReturnDistance - Epsilon)
            {
                Wanted = true;
                camera.m_distance = 0f;
            }
            else if (Wanted && camera.m_distance > Epsilon)
            {
                Wanted = false;
                camera.m_distance = ReturnDistance;
            }
        }

        internal static void UpdateActive()
        {
            Player player = Player.m_localPlayer;
            bool active = Wanted && player != null && !player.IsDead() && !player.InCutscene() && !GameCamera.InFreeFly();
            if (active == Active)
                return;
            Active = active;
            if (active)
            {
                FirstPersonVisibility.Hide(player);
                FirstPersonVegetation.Apply();
            }
            else
            {
                FirstPersonVisibility.Restore();
                FirstPersonVegetation.Restore();
            }
        }

        /// <summary>
        /// Gives the scene back vanilla: body, vegetation, crouch smoothing, camera (minimum and current distance).
        /// Idempotent. Near clip, m_smoothYTilt and base offset are recomputed by the game every frame: nothing to
        /// restore.
        /// </summary>
        internal static void Unload()
        {
            Wanted = false;
            Active = false;
            FirstPersonVisibility.Restore();
            FirstPersonVegetation.Restore();
            FirstPersonCrouch.StopSmoothing();
            GameCamera camera = GameCamera.instance;
            if (camera != null)
                RestoreMinDistance(camera);
        }
    }

    /// <summary>Updates the active state every frame (UpdateCamera also runs when dead, attached, in free fly).</summary>
    [HarmonyPatch(typeof(GameCamera), "UpdateCamera", typeof(float))]
    internal static class FirstPersonUpdateCameraPatch
    {
        private static void Postfix() => FirstPersonMode.UpdateActive();
    }

    /// <summary>
    /// Mouse wheel switch right after the clamp of m_distance, and neutralises m_smoothYTilt (looking down moves the
    /// camera away to 1.5 m) while the camera is placed.
    /// </summary>
    [HarmonyPatch(typeof(GameCamera), "GetCameraPosition", new[] { typeof(float), typeof(Vector3), typeof(Quaternion) },
        new[] { ArgumentType.Normal, ArgumentType.Out, ArgumentType.Out })]
    internal static class FirstPersonCameraPositionPatch
    {
        private static bool s_tiltDisabled;

        private static void Prefix(GameCamera __instance)
        {
            FirstPersonMode.UpdateWanted(__instance);
            s_tiltDisabled = FirstPersonMode.Active && __instance.m_smoothYTilt;
            if (s_tiltDisabled)
                __instance.m_smoothYTilt = false;
        }

        private static void Postfix(GameCamera __instance)
        {
            if (s_tiltDisabled)
                __instance.m_smoothYTilt = true;
            s_tiltDisabled = false;
        }
    }

    /// <summary>
    /// Vanilla rotates m_fpsOffset (0, 0, 0.5 in the prefab: 50 cm in front of the eye) by the eye's full rotation: the
    /// camera moves in an arc when looking down (feels like leaning) as when turning the head. Configurable, shorter
    /// offset, rotated by the yaw only: the viewpoint stays almost fixed, only the orientation changes.
    /// </summary>
    [HarmonyPatch(typeof(GameCamera), "GetCameraOffset", typeof(Player))]
    internal static class FirstPersonCameraOffsetPatch
    {
        private static void Postfix(GameCamera __instance, Player player, ref Vector3 __result)
        {
            if (!FirstPersonMode.Active || __instance.m_distance > 0f)
                return;
            Vector3 forward = player.m_eye.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f)
                return;
            Vector3 offset = new Vector3(0f, FirstPersonConfig.UpOffset.Value, FirstPersonConfig.ForwardOffset.Value);
            __result = Quaternion.LookRotation(forward) * offset;
        }
    }

    /// <summary>Fixed near clip: the vanilla computation degenerates when the camera is on the eye (zero direction).</summary>
    [HarmonyPatch(typeof(GameCamera), "UpdateNearClipping", typeof(Vector3), typeof(Vector3), typeof(float))]
    internal static class FirstPersonNearClipPatch
    {
        private static void Postfix(GameCamera __instance)
        {
            if (FirstPersonMode.Active)
                __instance.m_camera.nearClipPlane = FirstPersonConfig.NearClip.Value;
        }
    }

    /// <summary>The body always follows the gaze (otherwise it only turns when moving or in combat).</summary>
    [HarmonyPatch(typeof(Player), "AlwaysRotateCamera", new System.Type[0])]
    internal static class FirstPersonRotateCameraPatch
    {
        private static void Postfix(Player __instance, ref bool __result)
        {
            if (FirstPersonMode.Active && __instance == Player.m_localPlayer)
                __result = true;
        }
    }

    /// <summary>End of session: restore everything before the objects are destroyed.</summary>
    [HarmonyPatch(typeof(ZNet), "OnDestroy", new System.Type[0])]
    internal static class FirstPersonSessionEndPatch
    {
        private static void Prefix() => FirstPersonMode.Unload();
    }
}

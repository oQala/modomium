using HarmonyLib;
using UnityEngine;

namespace Modomium.Features.VrWindow
{
    /// <summary>
    /// During a session, no reduced rendering of the desktop camera (<c>UpscaledFrameBuffer</c>, "3D resolution"
    /// setting, which sets the eye resolution here, <see cref="EyeSize"/>). Below the screen height and in game (a
    /// subscribed <c>FrameBufferScaler</c>, in a HUD canvas), the game renders its camera into a texture shown full
    /// screen by an opaque <c>RawImage</c>; <see cref="UiCapture"/> captures that canvas: in the headset, an opaque HUD
    /// over the eyes (black if the desktop screen is cut). Established from the code (1.0.21); likely cause of a
    /// black screen in game in the headset.
    /// Nothing to give back: outside a session, <c>UpdateCameraTarget</c> (called every frame by <c>Update</c> and on
    /// each subscription) recreates the reduced rendering by itself.
    /// </summary>
    internal static class DesktopUpscale
    {
        private static UpscaledFrameBuffer s_logged;

        /// <summary>Every session frame (the desktop cut turns the script off, its <c>Update</c> no longer runs).</summary>
        public static void Suspend(Camera source)
        {
            if (source == null || !VrWindowMode.SessionActive)
                return;
            var buffer = source.GetComponent<UpscaledFrameBuffer>();
            if (buffer != null && buffer.m_isUsingScaledRendering)
                Release(buffer);
        }

        public static void Release(UpscaledFrameBuffer buffer)
        {
            if (buffer.m_camera == null)
                buffer.m_camera = buffer.GetComponent<Camera>();
            buffer.ReleaseTextureIfExists();  // subscribers' RawImage made transparent, camera target set back to the screen
            buffer.DestroyClearCameraIfExists();
            buffer.m_isUsingScaledRendering = false;
            if (s_logged == buffer)
                return;
            s_logged = buffer;
            Plugin.Log.LogInfo($"VrWindow: reduced rendering of the desktop camera suspended during the session (3D resolution "
                + $"{UpscaledFrameBuffer.m_targetResolutionVertical} < screen {Screen.height}: it sets the eyes)");
        }
    }

    /// <summary>The game does not restart the reduced rendering during a session (HUD subscription, settings applied).</summary>
    [HarmonyPatch(typeof(UpscaledFrameBuffer), nameof(UpscaledFrameBuffer.UpdateCameraTarget), new System.Type[0])]
    internal static class DesktopUpscaleUpdatePatch
    {
        private static bool Prefix(UpscaledFrameBuffer __instance)
        {
            if (!VrWindowMode.SessionActive)
                return true;
            if (__instance.m_isUsingScaledRendering)
                DesktopUpscale.Release(__instance);
            return false;
        }
    }
}

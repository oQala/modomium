using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.FirstPerson
{
    /// <summary>First-person view settings.</summary>
    internal static class FirstPersonConfig
    {
        public static ConfigEntry<bool> Enabled { get; private set; }
        public static ConfigEntry<float> NearClip { get; private set; }
        public static ConfigEntry<float> ForwardOffset { get; private set; }
        public static ConfigEntry<float> UpOffset { get; private set; }
        public static ConfigEntry<float> CrouchEyeHeight { get; private set; }

        private static bool s_vhvrLogged;

        /// <summary>
        /// First-person view allowed: <see cref="Enabled"/>, except under VHVR's immersive VR, which has its own (the same
        /// cfg serves the VR copy started in VHVR and in VR window mode, <c>-modomium-vrwindow</c>, where it stays allowed;
        /// the VR window without VHVR has nothing to turn off).
        /// </summary>
        public static bool IsOn
        {
            get
            {
                if (!Enabled.Value)
                    return false;
                if (!VrWindow.VhvrBlocker.ImmersiveActive())
                    return true;
                if (!s_vhvrLogged)
                    Plugin.Log.LogInfo("FirstPerson: off, VHVR (immersive VR) has its own first-person view");
                s_vhvrLogged = true;
                return false;
            }
        }

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind("FirstPerson", "Enabled", true,
                new ConfigDescription("Zooming in (mouse wheel, or camera zoom on a gamepad) past the game's minimum distance "
                    + "switches to first-person view: body hidden, items in hand visible, vegetation no longer faded near the "
                    + "camera. Zooming out goes back to third-person view. Always off under VHVR's immersive VR "
                    + "(allowed in VR window).",
                    null, new SettingLabel("Enabled", restartRequired: true)));
            NearClip = config.Bind("FirstPerson", "NearClip", 0.05f,
                new ConfigDescription("Distance (m) below which the camera draws nothing, in first-person view. "
                    + "Lower = fewer holes in walls right in front of the face, but less depth precision far away.",
                    new AcceptableValueRange<float>(0.01f, 0.3f), new SettingLabel("Near clip distance (m)", livePreview: true, advanced: true)));
            ForwardOffset = config.Bind("FirstPerson", "ForwardOffset", 0.1f,
                new ConfigDescription("Distance (m) of the camera in front of the character's eye point. The vanilla prefab "
                    + "uses 0.5, which swings the camera in an arc when turning the head.",
                    new AcceptableValueRange<float>(-0.3f, 0.5f), new SettingLabel("Camera forward (m)", livePreview: true)));
            UpOffset = config.Bind("FirstPerson", "UpOffset", 0f,
                new ConfigDescription("Vertical offset (m) of the camera from the character's eye point.",
                    new AcceptableValueRange<float>(-0.3f, 0.3f), new SettingLabel("Camera up (m)", livePreview: true)));
            CrouchEyeHeight = config.Bind("FirstPerson", "CrouchEyeHeight", 1.23f,
                new ConfigDescription("Crouching in first-person view: height (m) of the eye above the character's feet. "
                    + "Fixed, like the game's standing eye point: the camera does not follow the sway of sneaking.",
                    new AcceptableValueRange<float>(0.6f, 1.8f), new SettingLabel("Crouching: camera height (m)", livePreview: true)));
        }
    }
}

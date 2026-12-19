using System;
using System.Collections.Generic;
using UnityEngine;

namespace Modomium.Features.VrWindow
{
    /// <summary>
    /// World rendering for both eyes, shared by the headset session and the dump without a headset:
    /// game (or menu) camera, frame at that camera's field of view, world scale, eye cameras and desktop screen cut.
    /// Frame and scale settings read again every frame (<see cref="FrameKeys.Settings"/>).
    /// </summary>
    internal sealed class WorldEyes
    {
        private static string s_offText;
        private static HashSet<string> s_off = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> s_warned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private readonly DesktopCut m_cut;
        private WindowFraming m_loggedFraming = (WindowFraming)(-1);
        private double m_loggedWidth, m_loggedDistance, m_loggedSigma;
        private bool m_loggedFirstPerson;

        public EyeRig Rig { get; private set; }
        /// <summary>Eye resolution (the game's 3D resolution, followed live).</summary>
        public EyeSize Size { get; } = new EyeSize();
        /// <summary>Shot of the last frame (frames, pull-back, scale).</summary>
        public WindowShot Shot { get; private set; }
        /// <summary>Frame displayed in the headset (eye and HUD quads).</summary>
        public FrameGeometry Frame => Shot.Quad;
        public double Sigma => Shot.Sigma;
        /// <summary>Game camera and its sky at the last render (null if none).</summary>
        public Camera Source { get; private set; }
        public Camera Sky { get; private set; }
        /// <summary>Distance and height of the frame in the last frame (adjustable live, <see cref="FrameKeys"/>).</summary>
        public float FrameDistance => (float)Shot.Quad.Distance;
        public float FrameHeight => (float)Shot.Quad.CenterY;

        /// <param name="cut">Desktop screen cut, or null (screen untouched).</param>
        public WorldEyes(DesktopCut cut)
        {
            m_cut = cut;
            Shot = ShotFor(65f, Screen.width / (double)Mathf.Max(1, Screen.height), double.NaN);  // the game's default field of view
        }

        public DesktopCut Cut => m_cut;

        /// <summary>Effects actually cut in the eyes (option <c>EyeEffectsOff</c>), read again when it changes: known keys
        /// only, with the exact case. The value is rewritten in its clean form (<see cref="EffectKeyList"/>) and unknown
        /// names, kept in the cfg, are reported once.</summary>
        public static HashSet<string> EffectsOff()
        {
            string text = VrWindowConfig.EyeEffectsOff.Value ?? "";
            if (text == s_offText)
                return s_off;
            var keys = EffectKeyList.Parse(text);
            s_off = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var unknown = new List<string>();
            for (int i = 0; i < keys.Count; i++)
            {
                string known = EyeEffects.KnownKey(keys[i]);
                if (known == null)
                    unknown.Add(keys[i]);
                else
                    s_off.Add(keys[i] = known);
            }
            Normalize(text, EffectKeyList.Format(keys));
            WarnUnknown(unknown);
            Plugin.Log.LogInfo($"VrWindow: effects off in the eyes: {(s_off.Count == 0 ? "none" : string.Join(", ", s_off))}");
            return s_off;
        }

        /// <summary>Rewrites the option in its clean form if it differs (saved in the cfg).</summary>
        private static void Normalize(string text, string clean)
        {
            s_offText = clean;
            if (clean == text)
                return;
            Plugin.Log.LogWarning($"VrWindow: EyeEffectsOff rewritten: \"{EffectKeyList.Visible(text)}\" → \"{clean}\"");
            VrWindowConfig.EyeEffectsOff.Value = clean;
        }

        private static void WarnUnknown(List<string> unknown)
        {
            unknown.RemoveAll(key => !s_warned.Add(key));
            if (unknown.Count > 0)
                Plugin.Log.LogWarning($"VrWindow: EyeEffectsOff: unknown effect, ignored: {string.Join(", ", unknown)} "
                    + "(command modomium_vrfx: list of the effects present)");
        }

        /// <summary>Turns off or back on in the eyes each effect named in <paramref name="key"/> (option
        /// <c>EyeEffectsOff</c>, saved; pasted text tolerated). True if the last one is now off; an unknown name is
        /// reported and changes nothing.</summary>
        public static bool ToggleEffect(string key)
        {
            var off = EffectKeyList.Parse(VrWindowConfig.EyeEffectsOff.Value);
            bool nowOff = false;
            foreach (string name in EffectKeyList.Parse(key))
            {
                string known = EyeEffects.KnownKey(name);
                if (known == null)
                {
                    Plugin.Log.LogWarning($"VrWindow: unknown effect, nothing changed: {name}");
                    continue;
                }
                nowOff = off.RemoveAll(k => string.Equals(k, known, StringComparison.OrdinalIgnoreCase)) == 0;
                if (nowOff)
                    off.Add(known);
            }
            VrWindowConfig.EyeEffectsOff.Value = EffectKeyList.Format(off);
            return nowOff;
        }

        /// <summary>Renders both eyes at <paramref name="deltas"/> (window frame). False without a camera.</summary>
        public bool Render(Vec3[] deltas)
        {
            var source = SourceCamera(out Camera sky, out double cameraDistance, out bool firstPerson);
            Source = source;
            Sky = sky;
            if (source == null)
                return false;
            Shot = ShotFor(source.fieldOfView, source.aspect, cameraDistance, firstPerson);
            DesktopUpscale.Suspend(source);
            EnsureRig(source, sky);
            m_cut?.Apply(source, sky);
            Rig.Render(deltas, Shot, EffectsOff());
            LogShot(source);
            return true;
        }

        private static WindowShot ShotFor(double verticalFov, double aspect, double cameraDistance, bool firstPerson = false)
            => WindowShot.Compute(FrameKeys.Settings(), verticalFov, aspect, cameraDistance, firstPerson);

        /// <summary>One line when framing, frame, scale or first person changes, once the adjustment key is released
        /// (not one per frame; the pull-back, which follows the mouse wheel, does not trigger one).</summary>
        private void LogShot(Camera source)
        {
            var shot = Shot;
            if (FrameKeys.Adjusting
                || (shot.Framing == m_loggedFraming && shot.FirstPerson == m_loggedFirstPerson
                && Math.Abs(shot.Quad.Width - m_loggedWidth) < 0.01 && Math.Abs(shot.Quad.Distance - m_loggedDistance) < 0.01
                && Math.Abs(shot.Sigma - m_loggedSigma) < 0.01))
                return;
            m_loggedFraming = shot.Framing;
            m_loggedFirstPerson = shot.FirstPerson;
            m_loggedWidth = shot.Quad.Width;
            m_loggedDistance = shot.Quad.Distance;
            m_loggedSigma = shot.Sigma;
            double f = shot.Quad.Distance;
            Plugin.Log.LogInfo($"VrWindow: profile {ScreenProfile.Name(ScreenProfile.Menu)}, {FrameKeys.Describe(shot.Framing)}"
                + $"{(shot.FirstPerson ? ", first person" : "")}, "
                + $"frame of {shot.Quad.Width:0.00} m at {f:0.00} m ({WindowShot.AngleOf(shot.Quad.Width, f):0}°), game field of view "
                + $"{source.fieldOfView:0}° vertical ({WindowShot.AngleOf(shot.View.Width, f):0}° at the frame), "
                + $"wanted pull-back {shot.PullBack:0.00} m, scale σ {shot.Sigma:0.00}");
        }

        /// <summary>Game camera in game (with its sky; distance to the character; first person), otherwise the menu's.
        /// First person = vanilla branch of <c>GameCamera.GetCameraOffset</c> (<c>m_distance &lt;= 0</c>, outside the
        /// intro): not a threshold on the distance, which the camera's smoothed lag when running exceeds
        /// (<c>GameCamera.m_playerPos</c>; with such a threshold, the pull-back of first-person placement B was lost
        /// when running: the view jumped forward).</summary>
        private Camera SourceCamera(out Camera sky, out double cameraDistance, out bool firstPerson)
        {
            sky = null;
            cameraDistance = double.NaN;  // no character
            firstPerson = false;
            var game = GameCamera.instance;
            if (game != null)
            {
                var camera = game.GetComponent<Camera>();
                sky = game.m_skyCamera;
                var player = Player.m_localPlayer;
                if (player != null)
                {
                    cameraDistance = Vector3.Distance(camera.transform.position, player.m_eye.position);
                    firstPerson = game.m_distance <= 0f && !player.InIntro() && !GameCamera.InFreeFly();
                }
                return camera;
            }
            var main = Camera.main;
            return main != null && main.isActiveAndEnabled ? main : null;
        }

        /// <summary>Eyes created again when the game camera or the resolution changes (<see cref="EyeSize"/>, live).</summary>
        private void EnsureRig(Camera source, Camera sky)
        {
            var size = Size.For(source.aspect);
            int width = size.x, height = size.y;
            if (Rig != null && Rig.Matches(source, sky, width, height))
                return;
            Rig?.Destroy();
            m_cut?.Restore();  // cloning must see the game camera untouched
            Rig = new EyeRig(source, sky, width, height, m_cut);
        }

        public void Destroy()
        {
            Rig?.Destroy();
            Rig = null;
        }
    }
}

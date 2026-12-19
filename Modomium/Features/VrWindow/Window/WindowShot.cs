using System;

namespace Modomium.Features.VrWindow
{
    /// <summary>Framing of the window (option <c>Framing</c>).</summary>
    internal enum WindowFraming
    {
        /// <summary>True window: frame of <c>FrameAngle</c>, eyes placed to see the character at
        /// <c>CharacterDistance</c> at scale <c>WorldScale</c> (pulling back behind the game camera, or moving ahead of
        /// it), right proportions. In menus: <see cref="Compress"/>.</summary>
        PullBack,
        /// <summary>The frame takes the game's field of view (~98° wide in 16:9 at the default field of view).</summary>
        GameField,
        /// <summary>Frame at a fixed angle, the game's whole field of view compressed into it (depth stretched).</summary>
        Compress,
    }

    /// <summary>Place of the eyes in first-person view (key <c>FirstPersonViewKey</c>).</summary>
    internal enum FirstPersonView
    {
        /// <summary>A: the character's eyes are the player's head, the screen ahead at its distance.</summary>
        HeadIsEyes,
        /// <summary>B: the character's eyes are on the screen plane (game viewpoint at the frame's plane).</summary>
        EyesOnScreen,
    }

    /// <summary>Settings of a shot, read every frame (<see cref="FrameKeys.Settings"/>).</summary>
    internal readonly struct WindowSettings
    {
        public readonly WindowFraming Framing;
        public readonly FirstPersonView FirstPerson;
        /// <summary>Distance (m) and angle (°) of the frame, height (m) of its centre above the eyes.</summary>
        public readonly double Distance, Angle, CenterY;
        /// <summary>World scale σ (game m per real m) at the reference zoom.</summary>
        public readonly double Sigma;
        /// <summary>Distance (real m) of the character seen at the reference zoom; camera–character distance (game m)
        /// of that zoom.</summary>
        public readonly double CharacterDistance, ReferenceDistance;
        public readonly bool ScaleFollowsZoom;

        public WindowSettings(WindowFraming framing, FirstPersonView firstPerson, double distance, double angle,
            double centerY, double sigma, double characterDistance, double referenceDistance, bool scaleFollowsZoom)
        {
            Framing = framing; FirstPerson = firstPerson; Distance = distance; Angle = angle; CenterY = centerY;
            Sigma = sigma; CharacterDistance = characterDistance; ReferenceDistance = referenceDistance;
            ScaleFollowsZoom = scaleFollowsZoom;
        }
    }

    /// <summary>Shot of a frame: frame crossed by the eyes' frustums, frame displayed, pull-back, scale.</summary>
    internal readonly struct WindowShot
    {
        /// <summary>Camera–character distance beyond which the pull-back no longer grows.</summary>
        public const double MaxCharacterDistance = 50.0;

        /// <summary>Frame (real m) through whose edges the eyes' frustums pass.</summary>
        public readonly FrameGeometry View;
        /// <summary>Frame displayed in the headset (eye and HUD quads).</summary>
        public readonly FrameGeometry Quad;
        /// <summary>Wanted pull-back of the eyes behind the game camera, along its view axis (game m; negative = moving
        /// towards the character). Limited by obstacles at render time (<see cref="PullBackLimit"/>).</summary>
        public readonly double PullBack;
        /// <summary>World scale σ (game m per real m).</summary>
        public readonly double Sigma;
        /// <summary>Framing in force (<see cref="WindowFraming.PullBack"/> becomes <see cref="WindowFraming.Compress"/>
        /// in menus).</summary>
        public readonly WindowFraming Framing;
        /// <summary>Game camera in first-person view (on the character's eyes).</summary>
        public readonly bool FirstPerson;

        private WindowShot(FrameGeometry view, FrameGeometry quad, double pullBack, double sigma, WindowFraming framing,
            bool firstPerson)
        { View = view; Quad = quad; PullBack = pullBack; Sigma = sigma; Framing = framing; FirstPerson = firstPerson; }

        /// <summary>
        /// Third person, <see cref="WindowFraming.PullBack"/>: eyes (head at the recenter point) at c σ D / c_ref from
        /// the character, c = game camera–character distance, D = <see cref="WindowSettings.CharacterDistance"/>, c_ref =
        /// <see cref="WindowSettings.ReferenceDistance"/>: character seen at c D / c_ref m whatever the scale σ (the
        /// larger σ, the smaller it looks, at the same distance) and whatever the frame's angle (a larger frame shows
        /// more of the world). <see cref="WindowSettings.ScaleFollowsZoom"/>: σ follows c (character always at D). First
        /// person: eyes on the character's (A) or pulled back by σ f, the character's at the frame's plane (B).
        /// </summary>
        /// <param name="cameraDistance">Game camera–character distance, NaN without a character (menus).</param>
        /// <param name="firstPersonCamera">Game camera in first-person view, according to the game and not to
        /// <paramref name="cameraDistance"/>: when running, the camera follows the character with a smoothed lag
        /// (<c>GameCamera.m_playerPos</c>) that takes it more than half a metre away from the eye.</param>
        public static WindowShot Compute(WindowSettings s, double verticalFovDeg, double aspect, double cameraDistance,
            bool firstPersonCamera)
        {
            double f = s.Distance;
            var field = WindowMath.FrameSize(verticalFovDeg, aspect, f);
            double quadWidth = s.Framing == WindowFraming.GameField ? field.Width : WidthForAngle(s.Angle, f);
            var quad = new FrameGeometry(quadWidth, quadWidth / aspect, f, s.CenterY);
            bool menu = double.IsNaN(cameraDistance);
            bool firstPerson = !menu && firstPersonCamera;
            var effective = s.Framing == WindowFraming.PullBack && menu ? WindowFraming.Compress : s.Framing;
            var view = effective == WindowFraming.Compress ? new FrameGeometry(field.Width, field.Height, f, s.CenterY) : quad;
            double reference = Math.Max(0.1, s.ReferenceDistance);
            double c = menu || firstPerson ? reference : Math.Min(cameraDistance, MaxCharacterDistance);
            double sigma = s.ScaleFollowsZoom && !firstPerson ? s.Sigma * c / reference : s.Sigma;
            double pullBack = 0.0;
            if (firstPerson && s.FirstPerson == FirstPersonView.EyesOnScreen)
                pullBack = sigma * f;
            else if (effective == WindowFraming.PullBack && !firstPerson)
                pullBack = c * (s.Sigma * Math.Max(0.1, s.CharacterDistance) / reference - 1.0);
            return new WindowShot(view, quad, pullBack, sigma, effective, firstPerson);
        }

        /// <summary>Width (m) of a frame of <paramref name="angleDeg"/>° seen at <paramref name="distance"/> m.</summary>
        public static double WidthForAngle(double angleDeg, double distance)
            => 2.0 * distance * Math.Tan(angleDeg * Math.PI / 360.0);

        /// <summary>Angle (°) at which a frame of <paramref name="width"/> m is seen at <paramref name="distance"/> m.</summary>
        public static double AngleOf(double width, double distance) => 2.0 * Math.Atan(width / (2.0 * distance)) * 180.0 / Math.PI;

        /// <summary>Near and far planes of an eye moved forward by <paramref name="forward"/> (game m, σΔz − pull-back):
        /// the game's near plane counted from the eye (a near plane left at the game camera's level cut through the
        /// scenery across the whole width of the eyes' frustum, ground and walls seen from inside), far
        /// plane kept in place in the world.</summary>
        public static (double Near, double Far) Planes(double near, double far, double forward)
            => (near, Math.Max(near * 2.0, far - forward));
    }
}

using System;
using Modomium.Features.VrWindow;

namespace Modomium.Tests
{
    /// <summary>Geometry of the VR window: <see cref="WindowMath"/> and <see cref="WindowShot"/>.</summary>
    internal static class VrWindowMathTests
    {
        private static int s_failures;

        public static int Run()
        {
            RunFrame();
            RunOffAxis();
            RunClampAndScale();
            RunShot();
            Console.WriteLine(s_failures == 0 ? "VrWindowMath: all tests pass" : $"VrWindowMath: {s_failures} failure(s)");
            return s_failures;
        }

        private static void RunFrame()
        {
            var size = WindowMath.FrameSize(90, 2, 1);
            Check("frame: height at 90°", 2, size.Height);
            Check("frame: width = height × aspect", 4, size.Width);
            var game = WindowMath.FrameSize(65, 16.0 / 9, 3);
            Check("frame: game field of view found again", Math.Tan(65 * Math.PI / 360), game.Height / 2 / 3);
        }

        private static void RunOffAxis()
        {
            // Head at the recenter point: the game's symmetric frustum (tangents W/2f and H/2f).
            var f0 = WindowMath.OffAxis(new Vec3(0, 0, 0), 4, 2, 2, 0, 0.1, 1000);
            Check("centre: left", -0.1, f0.Left);
            Check("centre: right", 0.1, f0.Right);
            Check("centre: top", 0.05, f0.Top);
            Check("centre: bottom", -0.05, f0.Bottom);
            // Eye to the right and forward: the edges still pass through the frame's.
            var eye = new Vec3(0.2, -0.1, 0.5);
            var f1 = WindowMath.OffAxis(eye, 4, 2, 2, 0, 0.1, 1000);
            double q = 2 - 0.5;
            Check("offset: frame's right edge", (2 - 0.2) / q, f1.Right / f1.Near);
            Check("offset: frame's left edge", (-2 - 0.2) / q, f1.Left / f1.Near);
            Check("offset: frame's top edge", (1 + 0.1) / q, f1.Top / f1.Near);
            Check("raised frame: bottom edge", (0.5 - 1 - 0) / 2, WindowMath.OffAxis(new Vec3(0, 0, 0), 4, 2, 2, 0.5, 1, 10).Bottom);
            // Field of view of the projection layer: same edges as the off-axis frustum (tan = edge / near).
            var fov = WindowMath.FovAngles(eye, new FrameGeometry(4, 2, 2, 0.3));
            var f2 = WindowMath.OffAxis(eye, 4, 2, 2, 0.3, 0.1, 1000);
            Check("projection: left = frustum", f2.Left / f2.Near, Math.Tan(fov.Left));
            Check("projection: right = frustum", f2.Right / f2.Near, Math.Tan(fov.Right));
            Check("projection: up = frustum", f2.Top / f2.Near, Math.Tan(fov.Up));
            Check("projection: down = frustum", f2.Bottom / f2.Near, Math.Tan(fov.Down));
            var jittered = f0.Jittered(1, -2, 100, 50);
            Check("jitter: one pixel in x", f0.Left + 0.2 / 100, jittered.Left);
            Check("jitter: two pixels in y", f0.Top - 2 * 0.1 / 50, jittered.Top);
        }

        private static void RunClampAndScale()
        {
            var fallback = new Vec3(-0.032, 0, 0);
            var clamped = WindowMath.ClampEye(new Vec3(1, -1, 5), 0.5, 3, fallback);
            Check("limits: x", 0.5, clamped.X);
            Check("limits: y", -0.5, clamped.Y);
            Check("limits: z before the frame", 3 - 0.75, clamped.Z);
            Check("limits: backwards", -0.5, WindowMath.ClampEye(new Vec3(0, 0, -2), 0.5, 3, fallback).Z);
            Check("limits: close frame", 0.5 - 0.15, WindowMath.ClampEye(new Vec3(0, 0, 2), 0.5, 0.5, fallback).Z);
            Check("not finite: reference eye", -0.032, WindowMath.ClampEye(new Vec3(double.NaN, 0, 0), 0.5, 3, fallback).X);
        }

        private static void RunShot()
        {
            const double aspect = 16.0 / 9, f = 3;
            double fieldWidth = WindowMath.FrameSize(65, aspect, f).Width;
            double width = WindowShot.WidthForAngle(64, f);
            Check("angle: 64° ↔ width", 64, WindowShot.AngleOf(width, f));
            double k = width / fieldWidth;
            // σ chosen so that, at the reference zoom, the character's plane fills the frame as it fills the screen.
            double sigma = 4 / k / 3;
            var pull = WindowShot.Compute(Settings(WindowFraming.PullBack, f, 64, sigma), 65, aspect, 6, false);
            double halfGame = 6 * fieldWidth / 2 / f;  // half width of the game's field of view at 6 m
            Check("pull-back: c (σ D / c_ref − 1)", 6 * (sigma * 3 / 4 - 1), pull.PullBack);
            Check("pull-back: σ of the game's framing → field edge at the frame edge", width / 2 / f, halfGame / (6 + pull.PullBack));
            Check("pull-back: frustum = displayed frame", width, pull.View.Width);
            Check("pull-back: σ as set", sigma, pull.Sigma);
            Check("pull-back: character seen at c D / c_ref", 6 * 3 / 4.0, (6 + pull.PullBack) / pull.Sigma);
            var bigger = WindowShot.Compute(Settings(WindowFraming.PullBack, f, 64, 2 * sigma), 65, aspect, 6, false);
            Check("doubled scale: character seen at the same spot", 6 * 3 / 4.0, (6 + bigger.PullBack) / bigger.Sigma);
            var wide = WindowShot.Compute(Settings(WindowFraming.PullBack, f, 90, sigma), 65, aspect, 6, false);
            Check("angle changed: same pull-back (more world visible)", pull.PullBack, wide.PullBack);
            var near = WindowShot.Compute(Settings(WindowFraming.PullBack, 1.5, 64, sigma), 65, aspect, 6, false);
            Check("closer screen: same pull-back", pull.PullBack, near.PullBack);
            Check("closer screen: same angle", 64, WindowShot.AngleOf(near.Quad.Width, 1.5));
            var zoomed = WindowShot.Compute(Settings(WindowFraming.PullBack, f, 64, sigma), 65, aspect, 2, false);
            Check("pull-back: σ independent of the zoom", pull.Sigma, zoomed.Sigma);
            var follow = WindowShot.Compute(Settings(WindowFraming.PullBack, f, 64, sigma, follow: true), 65, aspect, 6, false);
            Check("pull-back: σ following the zoom (character seen at 3 m)", 3, (6 + follow.PullBack) / follow.Sigma);
            var first = WindowShot.Compute(Settings(WindowFraming.PullBack, f, 64, sigma), 65, aspect, 0.1, true);
            Check("first person A: true window", width, first.View.Width);
            Check("first person A: no pull-back", 0, first.PullBack);
            Check("first person: same σ", pull.Sigma, first.Sigma);
            var onScreen = WindowShot.Compute(Settings(WindowFraming.PullBack, f, 64, sigma, FirstPersonView.EyesOnScreen), 65, aspect, 0.1, true);
            Check("first person B: character's eyes at the frame's plane", sigma * f, onScreen.PullBack);
            // When running, the game camera lags behind the eye (smoothing of m_playerPos): same pull-back.
            var running = WindowShot.Compute(Settings(WindowFraming.PullBack, f, 64, sigma, FirstPersonView.EyesOnScreen), 65, aspect, 0.9, true);
            Check("first person B when running: same pull-back", sigma * f, running.PullBack);
            var close = WindowShot.Compute(Settings(WindowFraming.PullBack, f, 64, sigma), 65, aspect, 0.3, false);
            Check("third person very close: not first person", 0, close.FirstPerson ? 1 : 0);
            var none = WindowShot.Compute(Settings(WindowFraming.PullBack, f, 64, sigma), 65, aspect, double.NaN, false);
            Check("no character: compressed", (int)WindowFraming.Compress, (int)none.Framing);
            Check("no character: frustum at the game's field of view", fieldWidth, none.View.Width);
            var game = WindowShot.Compute(Settings(WindowFraming.GameField, f, 64, sigma, centerY: 0.2), 65, aspect, 6, false);
            Check("game field: frame = field of view", fieldWidth, game.Quad.Width);
            Check("game field: no pull-back", 0, game.PullBack);
            Check("game field: height of the centre", 0.2, game.Quad.CenterY);
            var planes = WindowShot.Planes(0.5, 1000, -2);
            Check("planes: eye pulled back, near plane counted from the eye", 0.5, planes.Near);
            Check("planes: far plane in place", 1002, planes.Far);
            Check("planes: eye moved forward", 0.5, WindowShot.Planes(0.5, 1000, 0.3).Near);
        }

        private static WindowSettings Settings(WindowFraming framing, double distance, double angle, double sigma,
            FirstPersonView firstPerson = FirstPersonView.HeadIsEyes, double centerY = 0, bool follow = false)
            => new WindowSettings(framing, firstPerson, distance, angle, centerY, sigma, 3, 4, follow);

        private static void Check(string name, double expected, double actual)
        {
            if (Math.Abs(expected - actual) <= 1e-5)
                return;
            s_failures++;
            Console.WriteLine($"FAIL VrWindowMath {name}: expected {expected}, got {actual}");
        }
    }
}

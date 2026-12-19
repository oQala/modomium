using System;

namespace Modomium.Features.VrWindow
{
    /// <summary>Minimal 3D vector (no Unity, for the tests).</summary>
    internal readonly struct Vec3
    {
        public readonly double X, Y, Z;
        public Vec3(double x, double y, double z) { X = x; Y = y; Z = z; }
        public static Vec3 operator +(Vec3 a, Vec3 b) => new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static Vec3 operator -(Vec3 a, Vec3 b) => new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static Vec3 operator *(double s, Vec3 a) => new Vec3(s * a.X, s * a.Y, s * a.Z);
        public bool IsFinite => !double.IsNaN(X + Y + Z) && !double.IsInfinity(X + Y + Z);
        public override string ToString() => $"({X:0.000}; {Y:0.000}; {Z:0.000})";
    }

    /// <summary>Off-axis frustum, edges expressed on the near plane (like <c>Matrix4x4.Frustum</c>).</summary>
    internal readonly struct Frustum
    {
        public readonly double Left, Right, Bottom, Top, Near, Far;
        public Frustum(double l, double r, double b, double t, double n, double f)
        { Left = l; Right = r; Bottom = b; Top = t; Near = n; Far = f; }

        /// <summary>Shifted by (jx, jy) pixels of a width × height image (TAA jitter of PostProcessing v1).</summary>
        public Frustum Jittered(double jx, double jy, int width, int height)
        {
            double dx = jx * (Right - Left) / width, dy = jy * (Top - Bottom) / height;
            return new Frustum(Left + dx, Right + dx, Bottom + dy, Top + dy, Near, Far);
        }
    }

    /// <summary>Frame in real metres: width, height, distance to the recenter point, height of its centre.</summary>
    internal readonly struct FrameGeometry
    {
        public readonly double Width, Height, Distance, CenterY;
        public FrameGeometry(double width, double height, double distance, double centerY)
        { Width = width; Height = height; Distance = distance; CenterY = centerY; }
    }

    /// <summary>
    /// Geometry of the window on the world. Window frame: origin at the recenter point (head when recentering), x
    /// right, y up, z towards the frame; the frame (W × H) is <c>f</c> ahead, its centre raised by <c>centerY</c>.
    /// Δ = position of an eye in this frame. Camera of an eye: game camera pose + R·(σΔ) (Δ reads directly in the
    /// camera's local frame), same rotation, frustum through the frame's edges. Head at the recenter point: exactly the
    /// game's image.
    /// </summary>
    internal static class WindowMath
    {
        /// <summary>Size of the frame (m) that shows the game's whole field of view at <paramref name="distance"/> m.</summary>
        public static (double Width, double Height) FrameSize(double verticalFovDeg, double aspect, double distance)
        {
            double height = 2.0 * distance * Math.Tan(verticalFovDeg * Math.PI / 360.0);
            return (height * aspect, height);
        }

        /// <summary>Δ clamped: ±<paramref name="maxOffset"/> in x and y, z in [−maxOffset, f − max(0.15, f/4)].
        /// Non-finite value → <paramref name="fallback"/>.</summary>
        public static Vec3 ClampEye(Vec3 delta, double maxOffset, double frameDistance, Vec3 fallback)
        {
            if (!delta.IsFinite)
                return fallback;
            double zMax = frameDistance - Math.Max(0.15, frameDistance / 4.0);
            return new Vec3(Clamp(delta.X, -maxOffset, maxOffset), Clamp(delta.Y, -maxOffset, maxOffset),
                Clamp(delta.Z, -maxOffset, zMax));
        }

        /// <summary>Frustum of the eye at Δ through the frame's edges. Near and far plane distances counted from the eye
        /// (in world units).</summary>
        public static Frustum OffAxis(Vec3 delta, double width, double height, double frameDistance, double centerY,
            double near, double far)
        {
            double q = frameDistance - delta.Z;  // > 0 thanks to ClampEye
            double k = near / q;
            return new Frustum((-width / 2 - delta.X) * k, (width / 2 - delta.X) * k,
                (centerY - height / 2 - delta.Y) * k, (centerY + height / 2 - delta.Y) * k, near, far);
        }

        /// <summary>Angles (radians, left and down negative if the edge is left of or below the eye) at which the eye at
        /// Δ sees the frame's edges, looking straight at the frame: field of view of an OpenXR projection layer view,
        /// identical to the frustum of <see cref="OffAxis"/> (edge / near = frame edge / distance to the frame).</summary>
        public static (double Left, double Right, double Up, double Down) FovAngles(Vec3 delta, FrameGeometry frame)
        {
            double q = frame.Distance - delta.Z;  // > 0 thanks to ClampEye
            return (Math.Atan((-frame.Width / 2 - delta.X) / q), Math.Atan((frame.Width / 2 - delta.X) / q),
                Math.Atan((frame.CenterY + frame.Height / 2 - delta.Y) / q), Math.Atan((frame.CenterY - frame.Height / 2 - delta.Y) / q));
        }

        public static double Clamp(double v, double min, double max) => v < min ? min : v > max ? max : v;
    }
}

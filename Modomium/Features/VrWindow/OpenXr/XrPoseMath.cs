using System;

namespace Modomium.Features.VrWindow.OpenXr
{
    /// <summary>
    /// Pure pose computations (no Unity, tested by Modomium.Tests). OpenXR: right-handed, +Y up, looking towards −Z.
    /// Unity: left-handed, looking towards +Z. From one to the other: Z negated (an involution).
    /// </summary>
    internal static class XrPoseMath
    {
        /// <summary>Position OpenXR ↔ Unity (same formula both ways).</summary>
        public static XrVector3f FlipHandedness(XrVector3f v) => new XrVector3f(v.X, v.Y, -v.Z);

        /// <summary>Rotation OpenXR ↔ Unity (same formula both ways).</summary>
        public static XrQuaternionf FlipHandedness(XrQuaternionf q) => new XrQuaternionf(-q.X, -q.Y, q.Z, q.W);

        public static XrPosef FlipHandedness(XrPosef p) => new XrPosef
        {
            Orientation = FlipHandedness(p.Orientation),
            Position = FlipHandedness(p.Position),
        };

        /// <summary>Applies the (unit) rotation <paramref name="q"/> to the vector <paramref name="v"/>.</summary>
        public static XrVector3f Rotate(XrQuaternionf q, XrVector3f v)
        {
            // v' = v + 2w(u×v) + 2u×(u×v), u = vector part of q
            float cx = q.Y * v.Z - q.Z * v.Y, cy = q.Z * v.X - q.X * v.Z, cz = q.X * v.Y - q.Y * v.X;
            float dx = q.Y * cz - q.Z * cy, dy = q.Z * cx - q.X * cz, dz = q.X * cy - q.Y * cx;
            return new XrVector3f(v.X + 2f * (q.W * cx + dx), v.Y + 2f * (q.W * cy + dy), v.Z + 2f * (q.W * cz + dz));
        }

        /// <summary>
        /// Recentring pose (OpenXR axes): head position, heading only (pitch and roll removed), so that the frame stays
        /// level whatever the head's tilt when recentring. Looking straight up or down: zero heading.
        /// </summary>
        public static XrPosef YawOnly(XrPosef head)
        {
            var forward = Rotate(head.Orientation, new XrVector3f(0f, 0f, -1f));
            float yaw = Math.Abs(forward.X) < 1e-6f && Math.Abs(forward.Z) < 1e-6f
                ? 0f
                : (float)Math.Atan2(-forward.X, -forward.Z);
            return new XrPosef
            {
                Orientation = new XrQuaternionf(0f, (float)Math.Sin(yaw / 2f), 0f, (float)Math.Cos(yaw / 2f)),
                Position = head.Position,
            };
        }

        /// <summary>Distance between the two eyes (m): the headset's real IPD.</summary>
        public static float Distance(XrVector3f a, XrVector3f b)
        {
            float x = a.X - b.X, y = a.Y - b.Y, z = a.Z - b.Z;
            return (float)Math.Sqrt(x * x + y * y + z * z);
        }

        /// <summary>Middle of two positions (head inferred from the eyes).</summary>
        public static XrVector3f Midpoint(XrVector3f a, XrVector3f b) =>
            new XrVector3f((a.X + b.X) / 2f, (a.Y + b.Y) / 2f, (a.Z + b.Z) / 2f);
    }
}

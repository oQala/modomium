using UnityEngine;

namespace Modomium.Features.VrWindow.OpenXr
{
    /// <summary>Pose conversion between OpenXR and Unity (formulas in <see cref="XrPoseMath"/>, tested).</summary>
    internal static class OpenXrPoseConvert
    {
        public static Vector3 ToUnity(XrVector3f v)
        {
            var u = XrPoseMath.FlipHandedness(v);
            return new Vector3(u.X, u.Y, u.Z);
        }

        public static Quaternion ToUnity(XrQuaternionf q)
        {
            var u = XrPoseMath.FlipHandedness(q);
            return new Quaternion(u.X, u.Y, u.Z, u.W);
        }

        public static XrPosef ToXr(Pose pose) => XrPoseMath.FlipHandedness(new XrPosef
        {
            Orientation = new XrQuaternionf(pose.rotation.x, pose.rotation.y, pose.rotation.z, pose.rotation.w),
            Position = new XrVector3f(pose.position.x, pose.position.y, pose.position.z),
        });

        public static XrExtent2Df ToXr(Vector2 size) => new XrExtent2Df { Width = size.x, Height = size.y };

        /// <summary>Field of view angles (radians): x and y point the same way in both conventions, nothing to flip.</summary>
        public static XrFovf ToXr(OpenXrEye eye) => new XrFovf
        {
            AngleLeft = eye.AngleLeft,
            AngleRight = eye.AngleRight,
            AngleUp = eye.AngleUp,
            AngleDown = eye.AngleDown,
        };

        public static OpenXrEye ToUnity(XrView view) => new OpenXrEye
        {
            Position = ToUnity(view.Pose.Position),
            Rotation = ToUnity(view.Pose.Orientation),
            AngleLeft = view.Fov.AngleLeft,
            AngleRight = view.Fov.AngleRight,
            AngleUp = view.Fov.AngleUp,
            AngleDown = view.Fov.AngleDown,
        };

        /// <summary>Eyes, head (middle of the eyes, orientation of the left eye) and IPD.</summary>
        public static void Fill(XrView left, XrView right, ref OpenXrFramePoses poses)
        {
            poses.Left = ToUnity(left);
            poses.Right = ToUnity(right);
            poses.HeadPosition = ToUnity(XrPoseMath.Midpoint(left.Pose.Position, right.Pose.Position));
            poses.HeadRotation = poses.Left.Rotation;
            poses.Ipd = XrPoseMath.Distance(left.Pose.Position, right.Pose.Position);
        }
    }
}

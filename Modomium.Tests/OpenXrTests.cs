using System;
using System.Runtime.InteropServices;
using Modomium.Features.VrWindow.OpenXr;

namespace Modomium.Tests
{
    /// <summary>
    /// OpenXR bindings of VrWindow: structure sizes and offsets (reference values taken by gcc from openxr.h 1.1.63,
    /// x86_64, same layout as Windows x64) and pose computations of <see cref="XrPoseMath"/>.
    /// </summary>
    internal static class OpenXrTests
    {
        private static int s_failures;

        public static int Run()
        {
            CheckLayouts();
            CheckOffsets();
            CheckPoseMath();
            Console.WriteLine(s_failures == 0 ? "OpenXr: all tests pass" : $"OpenXr: {s_failures} failure(s)");
            return s_failures;
        }

        private static void CheckLayouts()
        {
            Size<XrCompositionLayerQuad>(112);
            Size<XrCompositionLayerProjection>(48);
            Size<XrCompositionLayerProjectionView>(96);
            Size<XrFrameEndInfo>(40);
            Size<XrView>(64);
            Size<XrEventDataSessionStateChanged>(40);
            Size<XrEventDataReferenceSpaceChangePending>(72);
            Size<XrSpaceLocation>(56);
            Size<XrViewState>(24);
            Size<XrFrameState>(40);
            Size<XrSwapchainCreateInfo>(64);
            Size<XrNegotiateLoaderInfo>(40);
            Size<XrNegotiateRuntimeRequest>(40);
            Size<XrSystemProperties>(304);
            Size<XrInstanceCreateInfo>(328);
            Size<XrExtensionProperties>(152);
            Size<XrInstanceProperties>(152);
            Size<XrViewConfigurationView>(40);
            Size<XrViewLocateInfo>(40);
            Size<XrReferenceSpaceCreateInfo>(48);
            Size<XrSwapchainImageWaitInfo>(24);
            Size<XrSessionCreateInfo>(32);
            Size<XrSystemGetInfo>(24);
            Size<XrSessionBeginInfo>(24);
            Size<XrGraphicsRequirementsD3D11KHR>(32);
            Size<XrSwapchainImageD3D11KHR>(24);
        }

        private static void CheckOffsets()
        {
            Offset<XrCompositionLayerQuad>("SubImage", 40);
            Offset<XrCompositionLayerQuad>("Pose", 72);
            Offset<XrCompositionLayerQuad>("Size", 100);
            Offset<XrCompositionLayerProjection>("ViewCount", 32);
            Offset<XrCompositionLayerProjection>("Views", 40);
            Offset<XrCompositionLayerProjectionView>("Fov", 44);
            Offset<XrCompositionLayerProjectionView>("SubImage", 64);
            Offset<XrSystemProperties>("MaxSwapchainImageHeight", 284);
            Offset<XrSystemProperties>("OrientationTracking", 296);
            Offset<XrInstanceCreateInfo>("EnabledExtensionNames", 320);
            Offset<XrEventDataReferenceSpaceChangePending>("PoseInPreviousSpace", 44);
        }

        private static void CheckPoseMath()
        {
            // Head turned 90° to the left (around +Y), tilted: recentring keeps the heading only.
            var yaw90 = new XrQuaternionf(0f, (float)Math.Sin(Math.PI / 4), 0f, (float)Math.Cos(Math.PI / 4));
            var forward = XrPoseMath.Rotate(yaw90, new XrVector3f(0f, 0f, -1f));
            Near("heading 90°: looking towards −X", -1f, forward.X);
            var pitch = new XrQuaternionf((float)Math.Sin(-Math.PI / 12), 0f, 0f, (float)Math.Cos(-Math.PI / 12));
            var head = new XrPosef { Orientation = Multiply(yaw90, pitch), Position = new XrVector3f(0.1f, 1.6f, -0.2f) };
            var anchor = XrPoseMath.YawOnly(head);
            Near("recentring: rotation x is zero", 0f, anchor.Orientation.X);
            Near("recentring: y = sin 45°", (float)Math.Sin(Math.PI / 4), anchor.Orientation.Y);
            Near("recentring: position kept", 1.6f, anchor.Position.Y);
            var straightDown = new XrPosef { Orientation = new XrQuaternionf((float)Math.Sin(-Math.PI / 4), 0f, 0f, (float)Math.Cos(-Math.PI / 4)) };
            Near("looking straight down: heading zero", 1f, XrPoseMath.YawOnly(straightDown).Orientation.W);
            var flipped = XrPoseMath.FlipHandedness(new XrVector3f(1f, 2f, -3f));
            Near("Unity: forward = +Z", 3f, flipped.Z);
            var unityYaw = XrPoseMath.FlipHandedness(yaw90);
            Near("Unity: heading 90° left = negative y", -(float)Math.Sin(Math.PI / 4), unityYaw.Y);
            Near("IPD", 0.064f, XrPoseMath.Distance(new XrVector3f(-0.032f, 0f, 0f), new XrVector3f(0.032f, 0f, 0f)));
        }

        private static XrQuaternionf Multiply(XrQuaternionf a, XrQuaternionf b) => new XrQuaternionf(
            a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y,
            a.W * b.Y - a.X * b.Z + a.Y * b.W + a.Z * b.X,
            a.W * b.Z + a.X * b.Y - a.Y * b.X + a.Z * b.W,
            a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z);

        private static void Size<T>(int expected)
        {
            int actual = Marshal.SizeOf<T>();
            if (actual == expected) return;
            s_failures++;
            Console.WriteLine($"FAIL size of {typeof(T).Name}: expected {expected}, got {actual}");
        }

        private static void Offset<T>(string field, int expected)
        {
            int actual = (int)Marshal.OffsetOf<T>(field);
            if (actual == expected) return;
            s_failures++;
            Console.WriteLine($"FAIL offset of {typeof(T).Name}.{field}: expected {expected}, got {actual}");
        }

        private static void Near(string name, float expected, float actual)
        {
            if (Math.Abs(expected - actual) < 1e-4f) return;
            s_failures++;
            Console.WriteLine($"FAIL {name}: expected {expected}, got {actual}");
        }
    }
}

using System;
using System.Runtime.InteropServices;

namespace Modomium.Features.VrWindow.OpenXr
{
    /// <summary>
    /// Layers requested for a frame, prepared by the main thread (OpenXR space, recentring space) and copied into the
    /// queued frame. Eyes: one projection layer (two views, pose and angles of each eye at render time) or two quads
    /// at the frame pose (<see cref="Projection"/>), one swapchain per eye. HUD: a quad on top.
    /// </summary>
    internal struct XrLayerRequest
    {
        public bool Eyes, Projection, Hud;
        public ulong Space, HudFlags;
        public XrPosef FramePose, HudPose;
        public XrExtent2Df FrameSize, HudSize;
        public XrPosef LeftPose, RightPose;
        public XrFovf LeftFov, RightFov;
    }

    /// <summary>
    /// Native memory of a frame's layers (render thread): pointer array, layer slots the size of the largest one
    /// (quad, 112 bytes), then the two views of the projection. wineopenxr pitfall (Proton 11,
    /// ValveSoftware/Proton#10275 and #10418): it copies every layer at the size of <c>layers[0]</c>, so a projection
    /// first followed by two quads or more corrupts the quads. Order kept: projection, then a single quad (HUD); or
    /// quads only.
    /// </summary>
    internal sealed class OpenXrLayers
    {
        public const int MaxLayers = 3;
        private static readonly int s_slotSize = Math.Max(Marshal.SizeOf<XrCompositionLayerQuad>(),
                                                          Marshal.SizeOf<XrCompositionLayerProjection>());
        private static readonly int s_viewSize = Marshal.SizeOf<XrCompositionLayerProjectionView>();

        private IntPtr m_block = Marshal.AllocHGlobal(MaxLayers * (IntPtr.Size + s_slotSize) + 2 * s_viewSize);

        /// <summary>Pointer array of the layers (<c>XrFrameEndInfo.layers</c>).</summary>
        public IntPtr Pointers => m_block;
        public int Count { get; private set; }
        /// <summary>A projection layer is in the list (measurements and log).</summary>
        public bool HasProjection { get; private set; }

        public void Clear()
        {
            Count = 0;
            HasProjection = false;
        }

        public void AddQuad(XrCompositionLayerQuad quad) => Marshal.StructureToPtr(quad, NextSlot(), false);

        /// <summary>Projection with two views (left then right, the view order of <c>PRIMARY_STEREO</c>).</summary>
        public void AddProjection(ulong space, XrCompositionLayerProjectionView left, XrCompositionLayerProjectionView right)
        {
            IntPtr views = m_block + MaxLayers * (IntPtr.Size + s_slotSize);
            Marshal.StructureToPtr(left, views, false);
            Marshal.StructureToPtr(right, views + s_viewSize, false);
            var layer = new XrCompositionLayerProjection
            {
                Type = XrType.CompositionLayerProjection,
                LayerFlags = 0,  // opaque: nothing behind the world, outside the frame the compositor shows nothing
                Space = space,
                ViewCount = 2,
                Views = views,
            };
            Marshal.StructureToPtr(layer, NextSlot(), false);
            HasProjection = true;
        }

        private IntPtr NextSlot()
        {
            if (Count >= MaxLayers) throw new InvalidOperationException("too many OpenXR layers");
            IntPtr slot = m_block + MaxLayers * IntPtr.Size + Count * s_slotSize;
            Marshal.WriteIntPtr(m_block, Count * IntPtr.Size, slot);
            Count++;
            return slot;
        }

        public static XrCompositionLayerQuad Quad(ulong space, XrSwapchainSubImage image, int eyes, XrPosef pose,
                                                  XrExtent2Df size, ulong flags) => new XrCompositionLayerQuad
        {
            Type = XrType.CompositionLayerQuad,
            LayerFlags = flags,
            Space = space,
            EyeVisibility = eyes,
            SubImage = image,
            Pose = pose,
            Size = size,
        };

        public static XrCompositionLayerProjectionView View(XrSwapchainSubImage image, XrPosef pose, XrFovf fov) =>
            new XrCompositionLayerProjectionView
            {
                Type = XrType.CompositionLayerProjectionView,
                Pose = pose,
                Fov = fov,
                SubImage = image,
            };

        /// <summary>Whole image of the swapchain.</summary>
        public static XrSwapchainSubImage Image(XrSwapchain swapchain) => new XrSwapchainSubImage
        {
            Swapchain = swapchain.Handle,
            ImageRect = new XrRect2Di { Width = swapchain.Width, Height = swapchain.Height },
        };

        /// <summary>Render thread, after the session is destroyed.</summary>
        public void Free()
        {
            Marshal.FreeHGlobal(m_block);
            m_block = IntPtr.Zero;
        }
    }
}

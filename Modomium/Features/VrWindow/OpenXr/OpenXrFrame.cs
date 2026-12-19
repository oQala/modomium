using UnityEngine;

namespace Modomium.Features.VrWindow.OpenXr
{
    /// <summary>State of the backend, read by the feature (display, fallback choice).</summary>
    public enum OpenXrState
    {
        /// <summary>Never started, or stopped.</summary>
        Off,
        /// <summary>Worker thread: loader, instance, system, session, swapchains.</summary>
        Starting,
        /// <summary>Session created, waiting for the runtime's READY state (headset not ready yet).</summary>
        Idle,
        /// <summary>Session begun: <see cref="OpenXrBackend.BeginFrame"/> returns poses.</summary>
        Running,
        /// <summary>Stop requested by the runtime (SteamVR): session ending.</summary>
        Stopping,
        /// <summary>Failure: see <see cref="OpenXrBackend.LastError"/>; <see cref="OpenXrBackend.Start"/> tries again.</summary>
        Failed,
    }

    /// <summary>Settings fixed at start (swapchain sizes in pixels).</summary>
    public struct OpenXrOptions
    {
        /// <summary>Size of each eye's image in the headset (the frame's, not the one recommended by the headset).</summary>
        public int EyeWidth, EyeHeight;
        /// <summary>Size of the HUD image (often the game screen's).</summary>
        public int HudWidth, HudHeight;
        /// <summary>Application name announced to the runtime.</summary>
        public string ApplicationName;
        /// <summary>
        /// True: during the session, vsync off and no frame rate limit (<c>xrWaitFrame</c> paces the game on the
        /// headset), <c>runInBackground</c>; restored on stop.
        /// </summary>
        public bool PaceGameOnHeadset;
    }

    /// <summary>
    /// Pose of an eye in the recentring space, Unity axes (real metres, +Z forward, +Y up): the origin is the head at
    /// the last recentring, heading only. Field of view: the headset's angles (radians), left and down negative.
    /// </summary>
    public struct OpenXrEye
    {
        public Vector3 Position;
        public Quaternion Rotation;
        public float AngleLeft, AngleRight, AngleUp, AngleDown;
    }

    /// <summary>Result of <see cref="OpenXrBackend.BeginFrame"/> for the current frame.</summary>
    public struct OpenXrFramePoses
    {
        public OpenXrEye Left, Right;
        /// <summary>Middle of the eyes, orientation of the left eye (both are parallel with SteamVR).</summary>
        public Vector3 HeadPosition;
        public Quaternion HeadRotation;
        /// <summary>Real distance between the eyes (m).</summary>
        public float Ipd;
        /// <summary>
        /// False: the runtime will not show this frame (headset removed, SteamVR dashboard…); rendering the eyes is
        /// useless, <see cref="OpenXrBackend.SubmitFrame"/> must still be called (it will end the frame empty).
        /// </summary>
        public bool ShouldRender;
    }

    /// <summary>
    /// What the feature submits for the frame: images of both eyes (same frame, each eye sees its own), flat HUD on
    /// top (blended by its alpha). Poses in the recentring space, Unity axes; sizes in metres.
    /// </summary>
    public struct OpenXrSubmission
    {
        public Texture LeftEye, RightEye;
        /// <summary>Null: no HUD layer.</summary>
        public Texture Hud;
        public Pose FramePose;
        public Vector2 FrameSize;
        public Pose HudPose;
        public Vector2 HudSize;
        /// <summary>True: eyes in a projection layer (one view per eye, <see cref="LeftView"/> / <see cref="RightView"/>:
        /// pose of the eye at render time and angles of the frame seen from there); false: two quads at <see cref="FramePose"/>.</summary>
        public bool Projection;
        public OpenXrEye LeftView, RightView;
        /// <summary>True if the HUD has a non-premultiplied alpha (Unity canvas rendered into a texture cleared to 0).</summary>
        public bool HudUnpremultiplied;
        /// <summary>
        /// Flips the images vertically (true by default on the feature side: a texture rendered by a Unity camera is
        /// upside down for D3D, measured).
        /// </summary>
        public bool FlipY;
    }
}

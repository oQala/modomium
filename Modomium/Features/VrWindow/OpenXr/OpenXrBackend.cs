using System;
using System.IO;
using System.Threading;
using BepInEx;
using UnityEngine;
using UnityEngine.Rendering;

namespace Modomium.Features.VrWindow.OpenXr
{
    /// <summary>
    /// OpenXR backend of the window mode, on the model of LMD-VR, validated in a
    /// headset: hand-written OpenXR, Khronos loader → Proton's wineopenxr → SteamVR for Linux, <c>XR_KHR_D3D11_enable</c>
    /// on the game's D3D11 device, eyes in a projection layer (or two quads at the same place, one per eye) + an
    /// alpha HUD quad layer.
    /// Requirements: Windows game under Proton Experimental 11 (Proton 10: OpenXR never starts), SteamVR started
    /// before the game (key <c>HKCU\Software\Wine\VR</c> <c>state</c> = 1, otherwise −51), <c>openxr_loader.dll</c>
    /// next to the core.
    /// Everything goes through the main thread except creation (worker thread) and rendering (<see cref="OpenXrRenderThread"/>).
    /// Nothing is loaded before <see cref="Start"/>; <see cref="Stop"/> is immediate and safe for the hot <c>Unload</c>.
    /// </summary>
    public sealed class OpenXrBackend
    {
        private const string LogPrefix = "VrWindow OpenXR: ";

        /// <summary>A start request, shared with its worker thread.</summary>
        private sealed class StartRequest
        {
            public bool Cancelled, Done;
            public OpenXrSession Session;
            public Exception Error;
        }

        private readonly OpenXrOptions m_options;
        private StartRequest m_request;
        private OpenXrFrameLoop m_loop;
        private OpenXrStaging m_staging;
        private readonly FramePacing m_pacing = new FramePacing();

        public OpenXrBackend(OpenXrOptions options)
        {
            m_options = options;
        }

        public OpenXrState State { get; private set; } = OpenXrState.Off;
        /// <summary>Last error (empty if none); also in the log.</summary>
        public string LastError { get; private set; } = "";
        public string RuntimeName { get; private set; } = "";
        public string SystemName { get; private set; } = "";
        /// <summary>Increases at each effective recentring (requested, at start or by the runtime).</summary>
        public int RecenterCount => m_loop?.RecenterCount ?? 0;

        /// <summary>Windows game (Proton included) rendered in Direct3D 11: the only supported case.</summary>
        public static bool PlatformSupported =>
            Application.platform == RuntimePlatform.WindowsPlayer &&
            SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11;

        /// <summary>Main thread: starts creating the session in the background (no effect if already started).</summary>
        public void Start()
        {
            if (State == OpenXrState.Starting || m_loop != null) return;
            LastError = "";
            if (!PlatformSupported)
            {
                Fail($"unsupported platform ({Application.platform}, {SystemInfo.graphicsDeviceType}): " +
                     "Windows game in Direct3D 11 required");
                return;
            }
            Info($"starting (Wine VR state = {OpenXrLoader.WineVrState()?.ToString() ?? "absent"})");
            var device = D3D11Interop.GetDevice(Texture2D.whiteTexture.GetNativeTexturePtr());
            var context = D3D11Interop.GetImmediateContext(device);
            var startup = new OpenXrStartup(device, context, m_options, LoaderPaths(),
                                            line => OpenXrRenderThread.Log.Enqueue(line));
            var request = m_request = new StartRequest();
            State = OpenXrState.Starting;
            new Thread(() => RunStartup(startup, request)) { IsBackground = true, Name = "Modomium OpenXR" }.Start();
        }

        /// <summary>Main (Unity) thread: locations of the OpenXR loader.</summary>
        internal static string[] LoaderPaths()
        {
            var core = Plugin.RunningCorePath;
            return OpenXrLoader.CandidatePaths(string.IsNullOrEmpty(core) ? null : Path.GetDirectoryName(core),
                                               Path.Combine(Paths.PluginPath, "Modomium"), Application.dataPath).ToArray();
        }

        /// <summary>Worker thread. A request cancelled in the meantime destroys its session itself (never served).</summary>
        private static void RunStartup(OpenXrStartup startup, StartRequest request)
        {
            OpenXrSession session = null;
            Exception error = null;
            try { session = startup.Run(); }
            catch (Exception e) { error = e; }
            lock (request)
            {
                if (request.Cancelled && session != null)
                {
                    foreach (var line in session.Destroy()) OpenXrRenderThread.Log.Enqueue("destruction: " + line);
                    OpenXrRenderThread.Log.Enqueue("start cancelled, session destroyed");
                    session = null;
                }
                request.Session = session;
                request.Error = error;
                request.Done = true;
            }
        }

        /// <summary>
        /// Main thread, every frame before the eyes are rendered (after the game camera is placed, e.g.
        /// <c>Application.onBeforeRender</c>). True: a frame is expected and <paramref name="poses"/> is valid for it;
        /// <see cref="SubmitFrame"/> must then follow in the same frame. Blocks in <c>xrWaitFrame</c> at the headset's pace.
        /// </summary>
        public bool BeginFrame(out OpenXrFramePoses poses)
        {
            poses = default;
            DrainLog();
            if (State == OpenXrState.Starting) CollectStartup();
            if (m_loop == null) return false;
            if (m_loop.ResizeError != null)
            {
                Fail(m_loop.ResizeError);
                return false;
            }
            m_loop.Stats.SampleLag(Time.frameCount);
            try
            {
                bool frame = m_loop.BeginFrame(out poses);
                FollowLoopState();
                return frame;
            }
            catch (Exception e)
            {
                Fail(e.Message);
                return false;
            }
        }

        /// <summary>
        /// Main thread, after the eyes and the HUD of the frame are rendered (e.g. end of frame): blit of the images
        /// into the staging copies, then copy and <c>xrEndFrame</c> on the render thread. No expected frame: nothing.
        /// </summary>
        public void SubmitFrame(OpenXrSubmission submission)
        {
            if (m_loop == null || !m_loop.FrameWaited) return;
            try
            {
                bool eyes = submission.LeftEye != null && submission.RightEye != null;
                bool hud = submission.Hud != null;
                if (eyes)
                {
                    FollowEyeSize(submission.LeftEye);
                    OpenXrStaging.Blit(submission.LeftEye, m_staging.Left, submission.FlipY);
                    OpenXrStaging.Blit(submission.RightEye, m_staging.Right, submission.FlipY);
                    if (submission.Projection)
                    {
                        OpenXrStaging.BlackBorder(m_staging.Left);
                        OpenXrStaging.BlackBorder(m_staging.Right);
                    }
                }
                if (hud) OpenXrStaging.Blit(submission.Hud, m_staging.Hud, submission.FlipY);
                m_loop.Submit(Request(submission, eyes, hud), Time.frameCount);
            }
            catch (Exception e)
            {
                Fail(e.Message);
            }
        }

        /// <summary>
        /// The eye swapchains follow the size of the submitted images (eye resolution changed live): new staging
        /// copies here, new swapchains on the render thread before this frame's copy (<see cref="OpenXrEyeResize"/>).
        /// A size beyond the runtime's limits is not followed (scaled blit; the feature already caps the size with
        /// <see cref="MaxEyeSize"/>).
        /// </summary>
        private void FollowEyeSize(Texture eye)
        {
            int width = eye.width, height = eye.height;
            if (width == m_staging.Left.width && height == m_staging.Left.height) return;
            if ((MaxEyeSize.x > 0 && width > MaxEyeSize.x) || (MaxEyeSize.y > 0 && height > MaxEyeSize.y)) return;
            Info($"eyes from {m_staging.Left.width}×{m_staging.Left.height} to {width}×{height}: staging copies "
                 + "recreated, swapchains queued on the render thread");
            OpenXrEyeResize.Queue(m_loop, m_staging.ResizeEyes(width, height));
        }

        /// <summary>Maximum size of an eye image (runtime's max swapchain), (0, 0) before the session.</summary>
        public Vector2Int MaxEyeSize { get; private set; }

        /// <summary>Layers of the frame in OpenXR space (recentring space, set by the loop).</summary>
        private static XrLayerRequest Request(OpenXrSubmission s, bool eyes, bool hud) => new XrLayerRequest
        {
            Eyes = eyes,
            Projection = s.Projection,
            Hud = hud,
            HudFlags = XrConst.LayerBlendTextureSourceAlpha | (s.HudUnpremultiplied ? XrConst.LayerUnpremultipliedAlpha : 0),
            FramePose = OpenXrPoseConvert.ToXr(s.FramePose),
            FrameSize = OpenXrPoseConvert.ToXr(s.FrameSize),
            HudPose = OpenXrPoseConvert.ToXr(s.HudPose),
            HudSize = OpenXrPoseConvert.ToXr(s.HudSize),
            LeftPose = OpenXrPoseConvert.ToXr(new Pose(s.LeftView.Position, s.LeftView.Rotation)),
            RightPose = OpenXrPoseConvert.ToXr(new Pose(s.RightView.Position, s.RightView.Rotation)),
            LeftFov = OpenXrPoseConvert.ToXr(s.LeftView),
            RightFov = OpenXrPoseConvert.ToXr(s.RightView),
        };

        /// <summary>Measurements of the frame loop since the last call (<see cref="OpenXrFrameStats"/>), empty without a session.</summary>
        public string TakeStats() => m_loop?.Stats.Take() ?? "";

        /// <summary>Duration (ms) of the current frame's <c>xrWaitFrame</c> (main thread blocked by the headset), 0 without a wait.</summary>
        public double LastWaitMs => m_loop == null ? 0 : m_loop.LastWaitTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency;

        /// <summary>Recentres the frame in front of the head (heading only) on the next frame.</summary>
        public void Recenter() => m_loop?.RequestRecenter();

        /// <summary>
        /// Main thread: immediate stop (feature key, hot <c>Unload</c>). The current frame is finished, the
        /// destruction follows in the render thread's queue; a start in progress destroys itself when it ends.
        /// </summary>
        public void Stop()
        {
            if (m_request != null)
                lock (m_request) m_request.Cancelled = true;
            m_request = null;
            if (m_loop != null) Shutdown("stop");
            State = OpenXrState.Off;
            DrainLog();
        }

        private void CollectStartup()
        {
            var request = m_request;
            lock (request)
            {
                if (!request.Done) return;
                m_request = null;
                if (request.Error != null)
                {
                    Fail(request.Error.Message);
                    return;
                }
                Adopt(request.Session);
            }
        }

        /// <summary>Session ready: staging copies, frame loop, waiting for the READY state.</summary>
        private void Adopt(OpenXrSession session)
        {
            try
            {
                m_staging = OpenXrStaging.Create(session);
            }
            catch (Exception e)
            {
                foreach (var line in session.Destroy()) Warn("destruction: " + line);
                Fail(e.Message);
                return;
            }
            RuntimeName = session.RuntimeName;
            SystemName = session.SystemName;
            MaxEyeSize = new Vector2Int(session.MaxSwapchainWidth, session.MaxSwapchainHeight);
            m_loop = new OpenXrFrameLoop(session, m_staging.LeftPtr, m_staging.RightPtr, m_staging.HudPtr,
                                         line => OpenXrRenderThread.Log.Enqueue(line));
            m_loop.Stats.MarginMeasured = session.Clock != null;
            State = OpenXrState.Idle;
            Info($"session ready ({RuntimeName}, {SystemName}), waiting for the headset");
        }

        /// <summary>Carries over the loop's state (game pacing included); end requested by the runtime → destruction.</summary>
        private void FollowLoopState()
        {
            if (m_loop.ExitRequested)
            {
                Shutdown("end requested by the runtime");
                State = OpenXrState.Off;
                return;
            }
            State = m_loop.State;
            if (m_options.PaceGameOnHeadset) m_pacing.Follow(State == OpenXrState.Running);
        }

        /// <summary>Finishes the expected frame, queues the destruction on the render thread, frees the copies.</summary>
        private void Shutdown(string reason)
        {
            var loop = m_loop;
            m_loop = null;
            try
            {
                if (loop.FrameWaited) loop.SubmitEmpty();
            }
            finally
            {
                OpenXrRenderThread.Issue(OpenXrRenderThread.EvShutdown, loop);
                m_staging?.Destroy();
                m_staging = null;
                m_pacing.Follow(false);
                Info(reason + ": session destruction queued on the render thread");
            }
        }

        private void Fail(string error)
        {
            LastError = error;
            Plugin.Log.LogError(LogPrefix + error);
            if (m_loop != null) Shutdown("failure");
            State = OpenXrState.Failed;
        }

        private static void DrainLog()
        {
            while (OpenXrRenderThread.Log.TryDequeue(out var line)) Plugin.Log.LogInfo(LogPrefix + line);
        }

        private static void Info(string message) => Plugin.Log.LogInfo(LogPrefix + message);

        private static void Warn(string message) => Plugin.Log.LogWarning(LogPrefix + message);
    }
}

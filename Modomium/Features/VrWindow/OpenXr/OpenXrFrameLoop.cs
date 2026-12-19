using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Threading;

namespace Modomium.Features.VrWindow.OpenXr
{
    /// <summary>An expected frame: written by the main thread, read by the render thread.</summary>
    internal sealed class FrameSlot
    {
        public long DisplayTime;
        /// <summary>Unity frame of the submission (-1: frame ended empty), for the measurements.</summary>
        public int UnityFrame = -1;
        public bool ShouldRender;
        public volatile bool Began;
        public XrLayerRequest Layers;
    }

    /// <summary>
    /// Frame loop of a live session, main-thread side: runtime events, <c>xrWaitFrame</c> (which paces the game on
    /// the headset), eye poses, recentring, and queuing of the render thread's events.
    /// OpenXR rule: every expected frame must be begun then ended, otherwise <c>xrWaitFrame</c> blocks; an expected
    /// frame without a submission is therefore ended empty on the next pass, without a new wait on that pass.
    /// </summary>
    internal sealed class OpenXrFrameLoop
    {
        private const int SlotCount = 4;

        public readonly int Id;
        public readonly OpenXrSession Session;
        public readonly FrameSlot[] Slots = new FrameSlot[SlotCount];
        /// <summary>D3D11 textures of the staging copies (the backend's RenderTextures), read once; the eye ones are
        /// replaced on the render thread when the size changes (<see cref="OpenXrEyeResize"/>).</summary>
        public IntPtr LeftEyeTexture, RightEyeTexture;
        public readonly IntPtr HudTexture;
        /// <summary>Eye size changes queued for the render thread (one per event).</summary>
        public readonly ConcurrentQueue<OpenXrEyeResize.Request> Resizes = new ConcurrentQueue<OpenXrEyeResize.Request>();
        /// <summary>Failure of a size change (render thread), read by the main thread, which stops the session.</summary>
        public volatile string ResizeError;
        /// <summary>Native memory of the layers, filled by the render thread at each <c>xrEndFrame</c>.</summary>
        public readonly OpenXrLayers Layers = new OpenXrLayers();
        public volatile bool EndSessionDone;
        public int SubmittedFrames;
        /// <summary>Successful <c>xrEndFrame</c> calls (render thread), with or without a layer.</summary>
        public int EndedFrames;
        public readonly OpenXrFrameStats Stats = new OpenXrFrameStats();

        public OpenXrState State { get; private set; } = OpenXrState.Idle;
        /// <summary>The runtime wants to end (SteamVR exit, instance loss): the backend must destroy the session.</summary>
        public bool ExitRequested { get; private set; }
        public int RecenterCount { get; private set; }
        public bool FrameWaited { get; private set; }
        /// <summary>Duration (<see cref="System.Diagnostics.Stopwatch"/> ticks) of this frame's <c>xrWaitFrame</c>, 0 without a wait.</summary>
        public long LastWaitTicks { get; private set; }

        private readonly Action<string> m_log;
        private readonly XrView[] m_views = new XrView[2];
        private readonly IntPtr m_eventBuffer = Marshal.AllocHGlobal(XrEventBuffer.Size);
        private int m_slot;
        private bool m_recenterRequested = true;

        public OpenXrFrameLoop(OpenXrSession session, IntPtr left, IntPtr right, IntPtr hud, Action<string> log)
        {
            Session = session;
            LeftEyeTexture = left;
            RightEyeTexture = right;
            HudTexture = hud;
            m_log = log;
            for (int i = 0; i < SlotCount; i++) Slots[i] = new FrameSlot();
            Id = OpenXrRenderThread.Register(this);
        }

        /// <summary>Render thread, after the session is destroyed.</summary>
        public void FreeNative()
        {
            Layers.Free();
            Marshal.FreeHGlobal(m_eventBuffer);
        }

        public void RequestRecenter() => m_recenterRequested = true;

        /// <summary>Main thread, every frame before rendering: true if a frame is expected (poses valid).</summary>
        public bool BeginFrame(out OpenXrFramePoses poses)
        {
            poses = default;
            LastWaitTicks = 0;
            PollEvents();
            if (State != OpenXrState.Running) return false;
            if (FrameWaited)
            {
                SubmitEmpty();
                return false;
            }
            WaitFrame();
            var slot = Slots[m_slot];
            if (m_recenterRequested) Recenter(slot.DisplayTime);
            poses.ShouldRender = slot.ShouldRender && LocateViews(slot.DisplayTime, ref poses);
            return true;
        }

        /// <summary>Main thread: queues the expected frame for submission with its layers (the frame's recentring
        /// space is set here: the one of the poses read by <see cref="BeginFrame"/>).</summary>
        public void Submit(XrLayerRequest layers, int unityFrame)
        {
            if (!FrameWaited) return;
            var slot = Slots[m_slot];
            slot.UnityFrame = unityFrame;
            layers.Space = Session.AnchorSpace;
            slot.Layers = layers;
            Thread.MemoryBarrier();
            OpenXrRenderThread.Issue(OpenXrRenderThread.EvSubmit, this, m_slot);
            FrameWaited = false;
        }

        /// <summary>Ends the expected frame without a layer (no image on this pass, or stop).</summary>
        public void SubmitEmpty() => Submit(default, -1);

        private void WaitFrame()
        {
            var info = new XrHeader(XrType.FrameWaitInfo);
            var state = new XrFrameState { Type = XrType.FrameState };
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            int result = Session.Api.WaitFrame(Session.Session, ref info, ref state);
            LastWaitTicks = System.Diagnostics.Stopwatch.GetTimestamp() - start;
            Session.Check(result, "xrWaitFrame");
            m_slot = (m_slot + 1) % SlotCount;
            var slot = Slots[m_slot];
            slot.DisplayTime = state.PredictedDisplayTime;
            Stats.Waited(state.PredictedDisplayTime, state.PredictedDisplayPeriod);
            slot.ShouldRender = state.ShouldRender != 0;
            slot.Began = false;
            slot.Layers = default;
            FrameWaited = true;
            OpenXrRenderThread.Issue(OpenXrRenderThread.EvBegin, this, m_slot);
        }

        /// <summary>
        /// New recentring space: LOCAL offset by the head pose (heading only) at the frame's time. The old one stays
        /// valid for the frames already queued (destroyed with the session).
        /// </summary>
        private void Recenter(long time)
        {
            var location = new XrSpaceLocation { Type = XrType.SpaceLocation };
            Session.Check(Session.Api.LocateSpace(Session.ViewSpace, Session.LocalSpace, time, ref location), "xrLocateSpace");
            const ulong valid = XrConst.LocationOrientationValid | XrConst.LocationPositionValid;
            if ((location.LocationFlags & valid) != valid) return; // head not tracked yet: tried again on the next frame
            var anchor = XrPoseMath.YawOnly(location.Pose);
            Session.RetiredSpaces.Add(Session.AnchorSpace);
            Session.AnchorSpace = Session.CreateSpace(XrConst.ReferenceSpaceLocal, anchor);
            m_recenterRequested = false;
            RecenterCount++;
            var p = anchor.Position;
            m_log($"recentring: head at ({p.X:0.00}, {p.Y:0.00}, {p.Z:0.00}) m in LOCAL");
        }

        private bool LocateViews(long time, ref OpenXrFramePoses poses)
        {
            var info = new XrViewLocateInfo
            {
                Type = XrType.ViewLocateInfo,
                ViewConfigurationType = XrConst.ViewConfigurationPrimaryStereo,
                DisplayTime = time,
                Space = Session.AnchorSpace,
            };
            var state = new XrViewState { Type = XrType.ViewState };
            m_views[0] = new XrView { Type = XrType.View };
            m_views[1] = new XrView { Type = XrType.View };
            int result = Session.Api.LocateViews(Session.Session, ref info, ref state, 2, out var count, m_views);
            if (result < 0 || count != 2 || (state.ViewStateFlags & XrConst.LocationOrientationValid) == 0) return false;
            OpenXrPoseConvert.Fill(m_views[0], m_views[1], ref poses);
            return true;
        }

        private void PollEvents()
        {
            while (true)
            {
                Marshal.WriteInt32(m_eventBuffer, XrType.EventDataBuffer);
                Marshal.WriteIntPtr(m_eventBuffer, 8, IntPtr.Zero);
                int result = Session.Api.PollEvent(Session.Instance, m_eventBuffer);
                if (result == XrResult.EventUnavailable) break;
                Session.Check(result, "xrPollEvent");
                OnEvent(Marshal.ReadInt32(m_eventBuffer));
            }
            if (State == OpenXrState.Stopping && EndSessionDone)
            {
                EndSessionDone = false;
                State = OpenXrState.Idle;
                m_log("session ended (waiting for the runtime)");
            }
        }

        private void OnEvent(int type)
        {
            switch (type)
            {
                case XrType.EventDataSessionStateChanged:
                    var changed = Marshal.PtrToStructure<XrEventDataSessionStateChanged>(m_eventBuffer);
                    OnSessionState((XrSessionState)changed.State);
                    break;
                case XrType.EventDataInstanceLossPending:
                    m_log("the runtime is leaving (instance loss pending)");
                    ExitRequested = true;
                    break;
                case XrType.EventDataReferenceSpaceChangePending:
                    var pending = Marshal.PtrToStructure<XrEventDataReferenceSpaceChangePending>(m_eventBuffer);
                    if (pending.ReferenceSpaceType != XrConst.ReferenceSpaceLocal) break;
                    m_log("recentring requested by the runtime");
                    m_recenterRequested = true;
                    break;
            }
        }

        private void OnSessionState(XrSessionState state)
        {
            m_log($"session state: {state}");
            switch (state)
            {
                case XrSessionState.Ready:
                    var begin = new XrSessionBeginInfo
                    {
                        Type = XrType.SessionBeginInfo,
                        PrimaryViewConfigurationType = XrConst.ViewConfigurationPrimaryStereo,
                    };
                    Session.Check(Session.Api.BeginSession(Session.Session, ref begin), "xrBeginSession");
                    State = OpenXrState.Running;
                    m_recenterRequested = true;
                    break;
                case XrSessionState.Stopping:
                    if (FrameWaited) SubmitEmpty();
                    EndSessionDone = false;
                    State = OpenXrState.Stopping;
                    OpenXrRenderThread.Issue(OpenXrRenderThread.EvEndSession, this);
                    break;
                case XrSessionState.Exiting:
                case XrSessionState.LossPending:
                    ExitRequested = true;
                    break;
            }
        }
    }
}

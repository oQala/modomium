using System.Text;
using Modomium.Features.VrWindow.OpenXr;
using UnityEngine;

namespace Modomium.Features.VrWindow
{
    /// <summary>
    /// A run of the window mode in the headset (OpenXR), driven by <see cref="VrWindowMode"/>. Every frame:
    /// <see cref="Update"/>, then <see cref="RenderEyes"/> before the game renders: <see cref="OpenXrBackend.BeginFrame"/>
    /// (blocks at the headset's pace, eye poses in the recentring space) → eyes rendered off-axis through the frame;
    /// then <see cref="Submit"/> at the end of the frame (<see cref="OpenXrBackend.SubmitFrame"/>): eyes in a projection
    /// layer (or one quad per eye in place of the frame, <c>EyeLayer</c>), then the flat HUD at the frame. Recentring
    /// is the backend's (head at recentring = origin, heading only).
    /// </summary>
    internal sealed class OpenXrWindowSession
    {
        private const float DefaultIpd = 0.064f;

        private readonly OpenXrBackend m_backend;
        private readonly UiCapture m_ui;
        private readonly WorldEyes m_eyes;
        private readonly VrStats m_stats = new VrStats();
        private readonly Vec3[] m_deltas = new Vec3[2];
        private readonly float m_maxOffset = VrWindowConfig.MaxHeadOffset.Value;
        private OpenXrFramePoses m_poses;
        private OpenXrSubmission m_submission;
        private bool m_frameBegun, m_worldRendered;
        private int m_recenters = -1;
        private int m_eyeFrameMismatches;
        private string m_lastFrameStats = "no summary yet";

        /// <summary>World rendering (eye cameras), read by the diagnostic dump.</summary>
        public WorldEyes Eyes => m_eyes;
        /// <summary>HUD image sent to the headset.</summary>
        public RenderTexture Hud => m_ui.Texture;
        /// <summary>True: the session will not be used any more (failure, runtime stopped); the mode stops.</summary>
        public bool Ended => m_backend.State == OpenXrState.Failed || m_backend.State == OpenXrState.Off;
        /// <summary>The headset receives images (session running, not waiting for the runtime).</summary>
        public bool Showing => m_backend.State == OpenXrState.Running;

        public static OpenXrWindowSession TryStart()
        {
            if (!OpenXrBackend.PlatformSupported)
            {
                Plugin.Log.LogWarning($"VrWindow: OpenXR requires the Windows game in Direct3D 11 ({Application.platform}, "
                    + $"{SystemInfo.graphicsDeviceType})");
                return null;
            }
            var session = new OpenXrWindowSession();
            return session.Ended ? session.Abort() : session;
        }

        private OpenXrWindowSession()
        {
            m_ui = new UiCapture();
            m_eyes = new WorldEyes(VrWindowConfig.CutDesktop.Value ? new DesktopCut() : null);
            // Eye swapchains created at the current resolution, then followed live (OpenXrBackend.FollowEyeSize).
            var eye = m_eyes.Size.For(Screen.width / (float)Mathf.Max(1, Screen.height));
            m_backend = new OpenXrBackend(new OpenXrOptions
            {
                EyeWidth = eye.x,
                EyeHeight = eye.y,
                HudWidth = m_ui.Texture.width,
                HudHeight = m_ui.Texture.height,
                ApplicationName = "Valheim (Modomium VrWindow)",
                PaceGameOnHeadset = VrWindowConfig.PaceOnHeadset.Value,
            });
            m_backend.Start();
            Reset(DefaultIpd);
        }

        private OpenXrWindowSession Abort()
        {
            Stop();
            return null;
        }

        private void Reset(float ipd)
        {
            m_deltas[0] = new Vec3(-ipd / 2, 0, 0);
            m_deltas[1] = new Vec3(ipd / 2, 0, 0);
        }

        public void RequestRecenter() => m_backend.Recenter();

        public void Update()
        {
            m_ui.Update();
            m_stats.Times.Hud(m_ui.TakeCostMs());
            m_stats.Tick(VrWindowConfig.StatsInterval.Value, m_deltas, m_eyes.Frame.Width, TakeFrameStats);
            if (m_backend.RecenterCount != m_recenters)
            {
                m_recenters = m_backend.RecenterCount;
                if (m_recenters > 0)
                    Plugin.Log.LogInfo($"VrWindow: recentred ({m_recenters}), frame {m_eyes.FrameDistance} m in front of the head");
            }
        }

        /// <summary>Pacing and eye consistency measurements for the periodic summary (kept for the dump).</summary>
        private string TakeFrameStats()
        {
            m_lastFrameStats = $"submission {EyeTests.SubmissionText()}, eyes from another Unity frame than the submission "
                + $"{m_eyeFrameMismatches}×, " + m_backend.TakeStats();
            m_eyeFrameMismatches = 0;
            return m_lastFrameStats;
        }

        /// <summary>Both images sent must be the ones rendered in this Unity frame (measurement).</summary>
        private void CheckEyeFrames()
        {
            int frame = Time.frameCount;
            if (m_eyes.Rig.Camera(0).RenderedFrame != frame || m_eyes.Rig.Camera(1).RenderedFrame != frame)
                m_eyeFrameMismatches++;
        }

        /// <summary>Waits for the headset's frame, then renders the eyes at their measured (clamped) position.</summary>
        public void RenderEyes()
        {
            m_worldRendered = false;
            m_frameBegun = m_backend.BeginFrame(out m_poses);
            m_eyes.Size.Limit = m_backend.MaxEyeSize;
            m_stats.Times.Waited(m_backend.LastWaitMs);
            if (!m_frameBegun || !m_poses.ShouldRender)
                return;
            float ipd = m_poses.Ipd > 0.03f && m_poses.Ipd < 0.1f ? m_poses.Ipd : DefaultIpd;
            var eyes = new[] { m_poses.Left.Position, m_poses.Right.Position };
            for (int i = 0; i < 2; i++)
            {
                var fallback = new Vec3((i == 0 ? -ipd : ipd) / 2, 0, 0);
                var eye = new Vec3(eyes[i].x, eyes[i].y, eyes[i].z);
                m_deltas[i] = WindowMath.ClampEye(eye, m_maxOffset, m_eyes.FrameDistance, fallback);
            }
            if (!m_eyes.Render(m_deltas))
                return;
            m_ui.SetDesktopNote(m_eyes.Cut != null);
            m_worldRendered = true;
            m_stats.Rendered(m_eyes.Rig.LastRenderMs, m_eyes.Rig.LastSkyMs, m_eyes.Sigma);
        }

        /// <summary>End of frame: eyes (if rendered) and HUD to the headset; an expected frame is always ended.</summary>
        public void Submit()
        {
            if (!m_frameBegun)
                return;
            m_frameBegun = false;
            if (m_worldRendered)
                CheckEyeFrames();
            var frame = m_eyes.Frame;
            var pose = new Pose(new Vector3(0f, (float)frame.CenterY, (float)frame.Distance), Quaternion.identity);
            var size = new Vector2((float)frame.Width, (float)frame.Height);
            m_submission = new OpenXrSubmission
            {
                LeftEye = m_worldRendered ? m_eyes.Rig.Eye(0) : null,
                RightEye = m_worldRendered ? m_eyes.Rig.Eye(1) : null,
                Hud = m_poses.ShouldRender ? m_ui.Texture : null,
                FramePose = pose,
                FrameSize = size,
                HudPose = pose,
                HudSize = size,
                HudUnpremultiplied = false,  // UiCapture renders a premultiplied alpha
                FlipY = VrWindowConfig.FlipVertical.Value,
                Projection = VrWindowConfig.EyeLayer.Value == EyeLayerMode.Projection,
                LeftView = View(m_deltas[0], frame),
                RightView = View(m_deltas[1], frame),
            };
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            m_backend.SubmitFrame(m_submission);
            m_stats.Times.Submitted((System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
        }

        /// <summary>
        /// View of an eye for the projection layer, Unity axes of the recentring space: position = rendered Δ
        /// (clamped), orientation = the frame's (looking straight ahead, like the off-axis frustum of
        /// <see cref="EyeRig"/>), angles = edges of the displayed frame seen from Δ. Head still at the render pose:
        /// image seen exactly as on the quads; head moved since: the compositor reprojects.
        /// </summary>
        private static OpenXrEye View(Vec3 delta, FrameGeometry frame)
        {
            var fov = WindowMath.FovAngles(delta, frame);
            return new OpenXrEye
            {
                Position = new Vector3((float)delta.X, (float)delta.Y, (float)delta.Z),
                Rotation = Quaternion.identity,
                AngleLeft = (float)fov.Left,
                AngleRight = (float)fov.Right,
                AngleUp = (float)fov.Up,
                AngleDown = (float)fov.Down,
            };
        }

        private static string Describe(OpenXrEye v)
            => $"{v.Position} angles l {v.AngleLeft * Mathf.Rad2Deg:0.0}° r {v.AngleRight * Mathf.Rad2Deg:0.0}° "
                + $"u {v.AngleUp * Mathf.Rad2Deg:0.0}° d {v.AngleDown * Mathf.Rad2Deg:0.0}°";

        /// <summary>State of the backend and the eyes for the dump summary.</summary>
        public void Describe(StringBuilder text)
        {
            text.AppendLine($"Backend: OpenXR, state {m_backend.State}, runtime \"{m_backend.RuntimeName}\", system "
                + $"\"{m_backend.SystemName}\", recentrings {m_backend.RecenterCount}, last error \"{m_backend.LastError}\"");
            var l = m_poses.Left;
            text.AppendLine($"OpenXR poses: left eye {l.Position} (angles l {l.AngleLeft:0.000} r {l.AngleRight:0.000} "
                + $"u {l.AngleUp:0.000} d {l.AngleDown:0.000} rad), right {m_poses.Right.Position}, IPD {m_poses.Ipd * 1000:0.#} mm, "
                + $"to display {m_poses.ShouldRender}");
            text.AppendLine($"Eye Δ (frame axes, clamped to ±{m_maxOffset} m): left {m_deltas[0]} right {m_deltas[1]}");
            text.AppendLine($"Eye resolution: {m_eyes.Size.Text}; runtime's max swapchain {m_backend.MaxEyeSize}");
            text.AppendLine($"Eye submission: {EyeTests.SubmissionText()}; views of the last submission (Unity axes "
                + $"of the recentring space): left {Describe(m_submission.LeftView)}, right "
                + $"{Describe(m_submission.RightView)}; frame {m_submission.FrameSize} m at {m_submission.FramePose.position}");
            text.AppendLine($"Frame loop (last periodic summary): {m_lastFrameStats}");
        }

        public void Stop()
        {
            m_backend.Stop();
            m_eyes.Cut?.Dispose();
            m_eyes.Destroy();
            m_ui.Destroy();
            Plugin.Log.LogInfo("VrWindow: stopped (OpenXR session closed, canvases given back to the screen)");
        }
    }
}

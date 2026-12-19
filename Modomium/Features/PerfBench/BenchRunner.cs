using System.Collections.Generic;
using Modomium.Features.VrWindow;
using Modomium.Perf;
using UnityEngine;

namespace Modomium.Features.PerfBench
{
    /// <summary>
    /// Drives a run (component added to the host object for the duration of the bench, destroyed at the end): steps
    /// <see cref="BenchSequence"/> once per frame and keeps watch. Stops and gives everything back (<see cref="Finish"/>)
    /// if the game session closes, the character dies, a VrWindow session starts, a frame rate limit sets in, on an
    /// exception, when the core unloads, when the host object is destroyed or when the game quits. Pauses (window redone)
    /// while the game is out of focus, the console is open or a frame rate limit is set. Camera movement: flagged in the
    /// report.
    /// </summary>
    internal sealed class BenchRunner : MonoBehaviour
    {
        /// <summary>Consecutive frames with a frame rate limit (game in focus, console closed) before stopping.</summary>
        private const int LimitedFramesMax = 120;
        private const float MoveMetres = 0.3f, TurnDegrees = 3f;

        private BenchSession m_session;
        private IEnumerator<object> m_steps;
        private Transform m_camera;
        private Vector3 m_startPosition;
        private Quaternion m_startRotation;
        private bool m_moved, m_wasPaused;
        private int m_limitedFrames;

        public void Begin()
        {
            m_session = new BenchSession { Paused = IsPaused };
            m_steps = BenchSequence.Steps(m_session).GetEnumerator();
        }

        public void Cancel() => Finish("cancelled (command run again)");

        private void Update()
        {
            if (m_session == null) return;
            try
            {
                string fatal = Fatal();
                if (fatal != null)
                {
                    Finish(fatal);
                    return;
                }
                Watch();
                if (m_session.SampleCounters && m_session.Probes.Attribution.Active) m_session.Counters?.Sample();
                if (!m_steps.MoveNext()) Finish(null);
            }
            catch (BenchAbort abort)
            {
                Finish(abort.Message);
            }
            catch (System.Exception e)
            {
                Plugin.Log.LogError($"PerfBench: {e}");
                Finish("error: " + e.Message);
            }
        }

        private string Fatal()
        {
            var player = Player.m_localPlayer;
            if (player == null || ZNet.instance == null) return "left the game";
            if (player.IsDead()) return "character dead";
            if (VrWindowMode.SessionActive) return "VrWindow session started";
            var failure = m_session.Probes?.Failure;
            if (failure != null)
            {
                Plugin.Log.LogError($"PerfBench: exception in a probe: {failure}");
                return "error in a probe: " + failure.Message;
            }
            var pacing = PacingSnapshot.Read();
            bool limited = pacing.Limited && Application.isFocused && !Console.IsVisible();
            m_limitedFrames = limited ? m_limitedFrames + 1 : 0;
            return m_limitedFrames > LimitedFramesMax ? $"vsync or frame rate limit in effect ({pacing.Describe()})" : null;
        }

        private bool IsPaused() => !Application.isFocused || Console.IsVisible() || PacingSnapshot.Read().Limited;

        /// <summary>Pauses and camera movement, noted in the report.</summary>
        private void Watch()
        {
            if (m_session.Probes == null) return;
            bool paused = IsPaused();
            if (paused && !m_wasPaused)
                m_session.Results.Warnings.Add($"paused during \"{m_session.Phase}\": "
                    + (!Application.isFocused ? "focus lost" : Console.IsVisible() ? "console open" : "frame rate limit"));
            m_wasPaused = paused;
            if (m_camera == null)
            {
                var camera = m_session.Census?.MainCamera;
                if (camera == null) return;
                m_camera = camera.transform;
                m_startPosition = m_camera.position;
                m_startRotation = m_camera.rotation;
                return;
            }
            float moved = Vector3.Distance(m_camera.position, m_startPosition);
            float turned = Quaternion.Angle(m_camera.rotation, m_startRotation);
            if (m_moved || (moved < MoveMetres && turned < TurnDegrees)) return;
            m_moved = true;
            m_session.Results.Warnings.Add(System.FormattableString.Invariant($"camera moved by {moved:0.00} m and turned by {turned:0.0}° ")
                + $"during \"{m_session.Phase}\": "
                + "later measurements taken from another viewpoint");
            PerfBenchCommand.Say("Bench: the camera moved, results less comparable", false);
        }

        /// <summary>Gives everything back, writes the report (complete or partial) and removes the component. Idempotent.</summary>
        private void Finish(string reason)
        {
            var session = m_session;
            if (session == null) return;
            m_session = null;
            session.Cleanup();
            var results = session.Results;
            results.Aborted = reason;
            results.Seconds = (System.DateTime.Now - results.Started).TotalSeconds;
            if (results.Labels == null && reason != null)
            {
                PerfBenchCommand.Say($"Bench stopped before any measurement: {reason}", true);
            }
            else
            {
                CategoryPhase.Summarize(results);
                string folder = BenchOutput.Write(results);
                PerfBenchCommand.Say(reason == null ? "Bench finished" : $"Bench aborted: {reason}", true);
                PerfBenchCommand.Say(folder == null ? "report not written (see the log)" : $"report: {folder}", false);
            }
            PerfBenchCommand.Finished(this);
            if (this != null) Destroy(this);
        }

        private void OnDestroy() => Finish("host object destroyed");

        private void OnApplicationQuit() => Finish("game quitting");

        /// <summary>Core unloading (hot reload, update): give everything back right away.</summary>
        public void Unload() => Finish("Modomium unloading");
    }
}

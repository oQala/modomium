using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.LowLevel;

namespace Modomium.Features.PerfBench
{
    /// <summary>
    /// Bench probes in Unity's PlayerLoop: one before each subsystem of each phase and one at the end of each phase
    /// (<see cref="LoopAttribution"/>), plus the camera callbacks (<see cref="CameraTimeline"/>). The probes framing
    /// end-of-frame rendering (<c>FinishFrameRendering</c>, otherwise the whole <c>PostLateUpdate</c> phase) call
    /// <see cref="BeforeRender"/> and <see cref="AfterRender"/>: cuts made there are never seen by the game's scripts.
    /// Work done in a probe counts for the bench, not for the subsystem. Removal: <see cref="Remove"/> takes out of the
    /// current PlayerLoop only the systems marked as ours.
    /// </summary>
    internal sealed class LoopProbes
    {
        /// <summary>Type marking our systems in the PlayerLoop (recognised by its full name, even from another core version).</summary>
        private sealed class ProbeMarker { }

        private readonly List<string> m_labels = new List<string>();
        private int m_renderStart = -1, m_renderEnd = -1;
        private bool m_inRender, m_installed;

        public LoopAttribution Attribution { get; private set; }
        public CameraTimeline Cameras { get; } = new CameraTimeline();
        public IReadOnlyList<string> Labels => m_labels;
        public int WaitLabel { get; private set; } = -1;
        public int RenderLabel { get; private set; } = -1;
        /// <summary>Interval framed by <see cref="BeforeRender"/> / <see cref="AfterRender"/>.</summary>
        public string RenderWindow { get; private set; }

        public Action BeforeRender, AfterRender, WindowStarted, WindowEnded;
        /// <summary>Exception thrown by a bench callback in a probe (the bench must stop).</summary>
        public Exception Failure { get; private set; }

        public void Install()
        {
            var root = PlayerLoop.GetCurrentPlayerLoop();
            var phases = (PlayerLoopSystem[])root.subSystemList.Clone();
            for (int p = 0; p < phases.Length; p++)
                phases[p].subSystemList = Instrument(phases[p]);
            if (m_labels.Count == 0) throw new InvalidOperationException("PlayerLoop without subsystems");
            m_labels[m_labels.Count - 1] = LoopLabels.BetweenFrames;
            root.subSystemList = phases;
            WaitLabel = LoopLabels.IndexOf(m_labels, LoopLabels.Wait);
            RenderLabel = LoopLabels.IndexOf(m_labels, LoopLabels.Render);
            FindRenderWindow();
            Attribution = new LoopAttribution(m_labels.Count, Stopwatch.Frequency);
            PlayerLoop.SetPlayerLoop(root);
            m_installed = true;
            Camera.onPreCull += OnPreCull;
            Camera.onPreRender += OnPreRender;
            Camera.onPostRender += OnPostRender;
        }

        public void Remove()
        {
            Camera.onPreCull -= OnPreCull;
            Camera.onPreRender -= OnPreRender;
            Camera.onPostRender -= OnPostRender;
            if (!m_installed) return;
            m_installed = false;
            Strip();
        }

        /// <summary>Removes from the current PlayerLoop every system marked <see cref="ProbeMarker"/> (leaves the others'
        /// alone); touches nothing if there is none.</summary>
        public static void Strip()
        {
            var root = PlayerLoop.GetCurrentPlayerLoop();
            if (root.subSystemList == null) return;
            var phases = (PlayerLoopSystem[])root.subSystemList.Clone();
            int removed = 0;
            for (int p = 0; p < phases.Length; p++)
            {
                var children = phases[p].subSystemList;
                if (children == null) continue;
                var kept = new List<PlayerLoopSystem>(children.Length);
                foreach (var child in children)
                    if (!IsOurs(child)) kept.Add(child);
                removed += children.Length - kept.Count;
                phases[p].subSystemList = kept.ToArray();
            }
            if (removed == 0) return;
            root.subSystemList = phases;
            PlayerLoop.SetPlayerLoop(root);
        }

        private static bool IsOurs(PlayerLoopSystem system) => system.type != null && system.type.FullName == typeof(ProbeMarker).FullName;

        private PlayerLoopSystem[] Instrument(PlayerLoopSystem phase)
        {
            var children = phase.subSystemList;
            if (children == null || children.Length == 0) return children;
            string name = phase.type?.Name ?? "?";
            var list = new List<PlayerLoopSystem>(children.Length * 2 + 1);
            foreach (var child in children)
            {
                list.Add(Marker($"{name}.{child.type?.Name ?? "?"}"));
                list.Add(child);
            }
            list.Add(Marker(LoopLabels.AfterPrefix + name));
            return list.ToArray();
        }

        private PlayerLoopSystem Marker(string label)
        {
            int index = m_labels.Count;
            m_labels.Add(label);
            return new PlayerLoopSystem { type = typeof(ProbeMarker), updateDelegate = () => OnMark(index) };
        }

        /// <summary>End-of-frame rendering, otherwise the whole PostLateUpdate phase.</summary>
        private void FindRenderWindow()
        {
            if (RenderLabel >= 0)
            {
                m_renderStart = RenderLabel;
                m_renderEnd = RenderLabel + 1;
                RenderWindow = LoopLabels.Render;
                return;
            }
            for (int i = 0; i < m_labels.Count; i++)
                if (LoopLabels.Phase(m_labels[i]) == "PostLateUpdate" || m_labels[i] == LoopLabels.BetweenFrames)
                {
                    if (m_renderStart < 0) m_renderStart = i;
                    m_renderEnd = i;
                }
            RenderWindow = m_renderStart < 0 ? "none (PostLateUpdate not found)" : "whole PostLateUpdate phase";
        }

        private void OnMark(int k)
        {
            long t = Stopwatch.GetTimestamp();
            Cameras.Boundary(t);
            var signal = Attribution.Arrive(k, t);
            try
            {
                if (signal == LoopAttribution.Signal.WindowEnded)
                {
                    Cameras.Active = false;
                    WindowEnded?.Invoke();
                }
                else if (signal == LoopAttribution.Signal.WindowStarted)
                {
                    Cameras.Reset();
                    Cameras.Active = true;
                    WindowStarted?.Invoke();
                }
                if (k == m_renderStart)
                {
                    m_inRender = true;
                    BeforeRender?.Invoke();
                }
                else if (k == m_renderEnd && m_inRender)
                {
                    m_inRender = false;
                    AfterRender?.Invoke();
                }
            }
            catch (Exception e)
            {
                Failure ??= e;
            }
            Attribution.Leave(Stopwatch.GetTimestamp());
        }

        private void OnPreCull(Camera camera) => OnCamera(camera, CameraTimeline.Kind.PreCull);
        private void OnPreRender(Camera camera) => OnCamera(camera, CameraTimeline.Kind.PreRender);
        private void OnPostRender(Camera camera) => OnCamera(camera, CameraTimeline.Kind.PostRender);

        private void OnCamera(Camera camera, CameraTimeline.Kind kind)
        {
            long t = Stopwatch.GetTimestamp();
            int id = camera.GetInstanceID();
            if (!Cameras.Knows(id)) Cameras.Add(id, camera.name);
            Cameras.Event(id, kind, t, m_inRender, Attribution.Current);
        }
    }
}

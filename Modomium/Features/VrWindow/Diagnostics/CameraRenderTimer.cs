using System;
using System.Diagnostics;
using UnityEngine;

namespace Modomium.Features.VrWindow
{
    /// <summary>
    /// CPU time (main thread) of the rendering of a camera rendered by Unity, from <c>Camera.onPreCull</c> to
    /// <c>Camera.onPostRender</c>: culling and command submission, without <c>OnRenderImage</c> nor canvas preparation
    /// (<c>willRenderCanvases</c>, before the cameras). Measures: <see cref="TakeMs"/>. Release with <see cref="Dispose"/>.
    /// </summary>
    internal sealed class CameraRenderTimer : IDisposable
    {
        private readonly Camera m_camera;
        private long m_start, m_ticks;

        public CameraRenderTimer(Camera camera)
        {
            m_camera = camera;
            Camera.onPreCull += OnPreCull;
            Camera.onPostRender += OnPostRender;
        }

        private void OnPreCull(Camera camera)
        {
            if (ReferenceEquals(camera, m_camera)) m_start = Stopwatch.GetTimestamp();
        }

        private void OnPostRender(Camera camera)
        {
            if (!ReferenceEquals(camera, m_camera) || m_start == 0) return;
            m_ticks += Stopwatch.GetTimestamp() - m_start;
            m_start = 0;
        }

        /// <summary>Accumulated time (ms) since the last call.</summary>
        public double TakeMs()
        {
            double ms = m_ticks * 1000.0 / Stopwatch.Frequency;
            m_ticks = 0;
            return ms;
        }

        public void Dispose()
        {
            Camera.onPreCull -= OnPreCull;
            Camera.onPostRender -= OnPostRender;
        }
    }
}

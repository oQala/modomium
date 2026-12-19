using System.Collections.Generic;

namespace Modomium.Features.PerfBench
{
    /// <summary>
    /// Main thread time per camera, from Unity's callbacks (built-in pipeline): culling from <c>onPreCull</c> to
    /// <c>onPreRender</c>, submit (preparing and sending commands to the render thread, shadows included) from
    /// <c>onPreRender</c> to <c>onPostRender</c>, image effects (<c>OnRenderImage</c>) from <c>onPostRender</c> to the
    /// next event. That last segment is only counted during end-of-frame rendering (<c>FinishFrameRendering</c>): after
    /// a <c>Camera.Render()</c> called by a script, what follows belongs to the script. Nested renders not told apart.
    /// Pure logic (timestamps and ids supplied), tested.
    /// </summary>
    internal sealed class CameraTimeline
    {
        public enum Kind { PreCull, PreRender, PostRender }

        private enum Segment { None, Cull, Draw, Post }

        private readonly Dictionary<int, CameraTimes> m_cameras = new Dictionary<int, CameraTimes>();
        private Segment m_open;
        private CameraTimes m_openCamera;
        private long m_openT;

        /// <summary>Accumulates only when true (measurement window open).</summary>
        public bool Active { get; set; }

        public bool Knows(int id) => m_cameras.ContainsKey(id);

        public void Add(int id, string name) => m_cameras[id] = new CameraTimes(name);

        /// <param name="where">Current PlayerLoop label (where the render happens).</param>
        public void Event(int id, Kind kind, long t, bool inFrameRendering, int where)
        {
            Close(t);
            if (!m_cameras.TryGetValue(id, out var camera)) return;
            m_openCamera = camera;
            m_openT = t;
            switch (kind)
            {
                case Kind.PreCull:
                    m_open = Segment.Cull;
                    if (!Active) break;
                    camera.Renders++;
                    if (camera.Where < 0) camera.Where = where;
                    break;
                case Kind.PreRender:
                    m_open = Segment.Draw;
                    break;
                default:
                    m_open = inFrameRendering ? Segment.Post : Segment.None;
                    break;
            }
        }

        /// <summary>PlayerLoop probe reached: the open segment ends there.</summary>
        public void Boundary(long t) => Close(t);

        public void Reset()
        {
            foreach (var camera in m_cameras.Values)
                camera.Clear();
            m_open = Segment.None;
        }

        /// <summary>Cameras rendered during the window (copies).</summary>
        public List<CameraTimes> Snapshot()
        {
            var list = new List<CameraTimes>();
            foreach (var camera in m_cameras.Values)
                if (camera.Renders > 0) list.Add(camera.Copy());
            return list;
        }

        private void Close(long t)
        {
            if (m_open != Segment.None && Active)
            {
                long d = t - m_openT;
                if (m_open == Segment.Cull) m_openCamera.Cull += d;
                else if (m_open == Segment.Draw) m_openCamera.Draw += d;
                else m_openCamera.Post += d;
            }
            m_open = Segment.None;
        }
    }

    /// <summary>Accumulated times (timestamps) of a camera.</summary>
    internal sealed class CameraTimes
    {
        public CameraTimes(string name) => Name = name;

        public string Name { get; }
        public long Cull, Draw, Post;
        public int Renders;
        /// <summary>PlayerLoop label of the first render, -1 if none.</summary>
        public int Where = -1;

        public void Clear()
        {
            Cull = Draw = Post = 0;
            Renders = 0;
            Where = -1;
        }

        public CameraTimes Copy() => new CameraTimes(Name) { Cull = Cull, Draw = Draw, Post = Post, Renders = Renders, Where = Where };
    }
}

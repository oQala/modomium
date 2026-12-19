using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Modomium.Features.VrWindow.OpenXr;

namespace Modomium.Features.VrWindow
{
    /// <summary>What the probe knows at a given time (immutable object, replaced as a whole).</summary>
    internal sealed class ProbeReading
    {
        public readonly bool SteamVr;
        public readonly VrAutoStart.Headset Headset;
        /// <summary>Reason why VR is impossible despite SteamVR (logged once), otherwise null.</summary>
        public readonly string Obstacle;
        /// <summary>Proton: OpenXR unusable until the game is restarted.</summary>
        public readonly bool RelaunchNeeded;

        public ProbeReading(bool steamVr, VrAutoStart.Headset headset, string obstacle = null, bool relaunchNeeded = false)
        {
            SteamVr = steamVr;
            Headset = headset;
            Obstacle = obstacle;
            RelaunchNeeded = relaunchNeeded;
        }

        public bool SameAs(ProbeReading other)
            => other != null && other.SteamVr == SteamVr && other.Headset == Headset && other.Obstacle == Obstacle;
    }

    /// <summary>
    /// Headset probe on its own thread, every <see cref="PollMs"/> ms, never starting SteamVR:
    /// 1. <c>vrserver</c> running (<see cref="SteamVrProcess"/>), otherwise headset absent and no OpenXR call
    ///    (SteamVR's <c>xrCreateInstance</c> may start it, or block, if it is not running);
    /// 2. under Proton, OpenXR usable for this run (<see cref="OpenXrLoader.ProtonOpenXrReady"/>);
    /// 3. OpenXR instance without a session, kept, and <c>xrGetSystem(HMD)</c>: success = headset present,
    ///    <c>XR_ERROR_FORM_FACTOR_UNAVAILABLE</c> = absent (the specification allows retrying on the same instance;
    ///    recreated anyway every <see cref="RecreateMs"/> ms while it is absent, in case a runtime froze its
    ///    answer). With <c>AutoStart</c> off (then only SteamVR running matters, for the manual toggle), no OpenXR:
    ///    SteamVR running is enough.
    /// Paused during a session (instance destroyed: one instance at a time, shared lock
    /// <see cref="OpenXrSession.InstanceAlive"/>, which the session's creation waits for).
    /// </summary>
    internal sealed class HeadsetProbe
    {
        public const int PollMs = 5000;
        private const int RecreateMs = 60000, RetryMs = 30000;

        private readonly object m_lock = new object();
        private readonly bool m_openXr;
        private readonly IList<string> m_loaderPaths;
        private readonly Stopwatch m_clock = Stopwatch.StartNew();
        private volatile bool m_stop, m_paused;
        private volatile ProbeReading m_reading = new ProbeReading(false, VrAutoStart.Headset.Unknown);
        private XrApi m_api;
        private ulong m_instance;
        private long m_createdAt, m_retryAt;
        private IntPtr m_events;

        /// <summary>Main thread (loader paths read through Unity). <paramref name="openXr"/>: headset presence asked
        /// of OpenXR, otherwise SteamVR running is enough.</summary>
        public HeadsetProbe(bool openXr)
        {
            m_openXr = openXr;
            m_loaderPaths = openXr ? OpenXrBackend.LoaderPaths() : null;
            new Thread(Loop) { IsBackground = true, Name = "Modomium headset" }.Start();
        }

        public ProbeReading Reading => m_reading;

        /// <summary>Session wanted: the probe's instance destroyed as soon as possible (the session waits for it).</summary>
        public void Pause() => Wake(paused: true);

        public void Resume() => Wake(paused: false);

        /// <summary>Final stop (unload): the thread destroys its instance then ends.</summary>
        public void Stop()
        {
            m_stop = true;
            Wake(m_paused);
        }

        private void Wake(bool paused)
        {
            lock (m_lock)
            {
                m_paused = paused;
                Monitor.PulseAll(m_lock);
            }
        }

        private void Loop()
        {
            m_events = Marshal.AllocHGlobal(XrEventBuffer.Size);
            try
            {
                while (!m_stop)
                {
                    m_reading = SafePoll();
                    lock (m_lock)
                        if (!m_stop) Monitor.Wait(m_lock, m_paused ? 500 : PollMs);
                }
            }
            finally
            {
                DestroyInstance();
                Marshal.FreeHGlobal(m_events);
            }
        }

        private ProbeReading SafePoll()
        {
            try { return Poll(); }
            catch (Exception e)
            {
                DestroyInstance();
                m_retryAt = m_clock.ElapsedMilliseconds + RetryMs;
                return new ProbeReading(m_reading.SteamVr, VrAutoStart.Headset.Absent, $"headset probe failed, next try in {RetryMs / 1000} s ({e.Message})");
            }
        }

        private ProbeReading Poll()
        {
            bool test = OpenXrLoader.TestRuntimeSet;
            if (!test && !SteamVrProcess.Running())
            {
                DestroyInstance();
                return new ProbeReading(false, VrAutoStart.Headset.Absent);
            }
            if (m_paused || m_stop)
            {
                DestroyInstance();
                return new ProbeReading(true, m_reading.Headset);  // session running: only it is authoritative
            }
            if (!m_openXr)
                return new ProbeReading(true, VrAutoStart.Headset.Present);
            if (!test && OpenXrLoader.ProtonOpenXrReady() == false)
            {
                DestroyInstance();
                return new ProbeReading(true, VrAutoStart.Headset.Absent, "SteamVR was not running with the headset on "
                    + "when the game started: under Proton, OpenXR is only usable after restarting the game", relaunchNeeded: true);
            }
            if (m_instance == 0 && m_clock.ElapsedMilliseconds < m_retryAt)
                return m_reading;
            return new ProbeReading(true, QuerySystem());
        }

        private VrAutoStart.Headset QuerySystem()
        {
            if (m_instance != 0 && m_reading.Headset != VrAutoStart.Headset.Present
                && m_clock.ElapsedMilliseconds - m_createdAt > RecreateMs)
                DestroyInstance();
            if (m_instance == 0 && !CreateInstance())
                return m_reading.Headset;
            if (InstanceLost())
            {
                DestroyInstance();
                return VrAutoStart.Headset.Absent;
            }
            var info = new XrSystemGetInfo { Type = XrType.SystemGetInfo, FormFactor = XrConst.FormFactorHeadMountedDisplay };
            int result = m_api.GetSystem(m_instance, ref info, out _);
            if (result == XrResult.ErrorFormFactorUnavailable)
                return VrAutoStart.Headset.Absent;
            if (result < 0)
                throw new XrException("xrGetSystem", result, m_api.Describe(m_instance, result));
            return VrAutoStart.Headset.Present;
        }

        /// <summary>False if an instance (session being destroyed, previous version of the mod) still exists.</summary>
        private bool CreateInstance()
        {
            if (OpenXrSession.InstanceAlive)
                return false;
            var api = new XrApi(OpenXrLoader.Load(m_loaderPaths, out _));
            var info = new XrInstanceCreateInfo
            {
                Type = XrType.InstanceCreateInfo,
                ApplicationInfo = new XrApplicationInfo
                {
                    ApplicationName = "Valheim (Modomium VrWindow)",
                    ApplicationVersion = 1,
                    EngineName = "Unity",
                    EngineVersion = 6000,
                    ApiVersion = XrConst.ApiVersion10,
                },
            };
            int result = api.CreateInstance(ref info, out ulong instance);
            if (result < 0)
                throw new XrException("xrCreateInstance", result);
            OpenXrSession.InstanceAlive = true;
            m_api = api;
            m_instance = instance;
            m_createdAt = m_clock.ElapsedMilliseconds;
            api.LoadProbeFunctions(instance);
            return true;
        }

        /// <summary>Empties the event queue; true if the runtime announces it is leaving.</summary>
        private bool InstanceLost()
        {
            while (true)
            {
                Marshal.WriteInt32(m_events, XrType.EventDataBuffer);
                Marshal.WriteIntPtr(m_events, 8, IntPtr.Zero);
                int result = m_api.PollEvent(m_instance, m_events);
                if (result == XrResult.EventUnavailable) return false;
                if (result < 0) return true;
                if (Marshal.ReadInt32(m_events) == XrType.EventDataInstanceLossPending) return true;
            }
        }

        private void DestroyInstance()
        {
            if (m_instance == 0)
                return;
            try { m_api.DestroyInstance(m_instance); }
            catch (Exception) { }  // runtime gone: nothing to give back
            m_instance = 0;
            m_api = null;
            OpenXrSession.InstanceAlive = false;
        }
    }
}

using System;
using System.Collections;
using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;
using Modomium.Features.VrWindow.OpenXr;
using Modomium.I18n;
using UnityEngine;

namespace Modomium.Features.VrWindow
{
    /// <summary>
    /// "Window on the world" VR mode: the game is played normally (mouse, keyboard, game camera untouched) and the
    /// headset shows, in a fixed frame, the world in head-tracked stereo with the HUD and menus flat on top.
    /// Available on the Windows game (Proton included) when VHVR is not loaded; the launch option
    /// <c>-modomium-vrwindow</c> forces it by neutralising VHVR (game copy set up for VR). Native Linux game: nothing.
    /// Sessions started and stopped by the headset (<c>AutoStart</c>, <see cref="HeadsetProbe"/>,
    /// <see cref="VrAutoStart"/>) or by F8. Without a session, nothing of the game is changed (patches conditioned on
    /// <see cref="SessionActive"/>). Driver: component on the loader's host object; headset session in
    /// <see cref="OpenXrWindowSession"/>; diagnostics in <see cref="VrDiagnostics"/>.
    /// </summary>
    internal sealed class VrWindowMode : MonoBehaviour
    {
        public const string LaunchArgument = "-modomium-vrwindow";

        private static VrWindowMode s_instance;
        private OpenXrWindowSession m_session;
        private Coroutine m_submitLoop;
        private bool m_beforeRenderSeen;
        private int m_lateFrames;
        private float m_autoDumpAt = -1f;
        private readonly DesktopPerfWatch m_desktop = new DesktopPerfWatch();
        private int m_stops, m_auditFrame = -1;
        private readonly VrAutoStart m_auto = new VrAutoStart();
        private HeadsetProbe m_probe;
        private ProbeReading m_lastReading;
        private bool m_autoStart;

        private static bool? s_requested;

        /// <summary>Launched with <c>-modomium-vrwindow</c> (read once: the command line does not change).</summary>
        public static bool Requested()
        {
            if (s_requested.HasValue)
                return s_requested.Value;
            bool found = false;
            foreach (var arg in Environment.GetCommandLineArgs())
                found |= string.Equals(arg, LaunchArgument, StringComparison.OrdinalIgnoreCase);
            s_requested = found;
            return found;
        }

        /// <summary>Headset session running (mode on, not stopped by its toggle key or a failure).</summary>
        public static bool SessionActive => s_instance != null && s_instance.m_session != null;

        /// <summary>When the core loads (loader's Awake, VHVR not necessarily loaded yet: decided in <see cref="Start"/>).</summary>
        public static void Install(GameObject host, Harmony harmony)
        {
            if (Application.platform != RuntimePlatform.WindowsPlayer)
            {
                if (Requested())
                    Plugin.Log.LogWarning($"VrWindow: {LaunchArgument} ignored, Windows game required ({Application.platform})");
                return;
            }
            if (Requested())
            {
                Plugin.Log.LogInfo($"VrWindow: option {LaunchArgument} present, VHVR neutralised");
                VhvrBlocker.Block(harmony);
            }
            if (host.GetComponent<VrWindowMode>() == null)
                s_instance = host.AddComponent<VrWindowMode>();
        }

        private static void LogKeys()
        {
            Plugin.Log.LogInfo($"VrWindow: VR window mode available, AutoStart {(VrWindowConfig.AutoStart.Value ? "yes" : "no")} "
                + $"({VrWindowConfig.ToggleKey.Value}: on/off, {VrWindowConfig.RecenterKey.Value}: recenter, "
                + $"{VrWindowConfig.FrameWiderKey.Value} / {VrWindowConfig.FrameNarrowerKey.Value}: frame angle, "
                + $"{VrWindowConfig.ScreenFartherKey.Value} / {VrWindowConfig.ScreenCloserKey.Value}: screen distance, "
                + $"{VrWindowConfig.WorldScaleUpKey.Value} / {VrWindowConfig.WorldScaleDownKey.Value}: world scale, "
                + $"{VrWindowConfig.FramingKey.Value}: framing, {VrWindowConfig.FirstPersonViewKey.Value}: first-person "
                + $"eyes, {VrWindowConfig.DumpKey.Value}: PNG dump)");
        }

        /// <summary>Keys of the image effects of the rendered eyes (command <c>modomium_vrfx</c>).</summary>
        public static IEnumerable<string> EffectKeys()
        {
            var rig = s_instance?.m_session?.Eyes.Rig;
            return rig == null ? new string[0] : rig.Camera(0).Effects.Keys();
        }

        /// <summary>All plugins are loaded: VHVR present without the launch option → immersive VR, mode removed.</summary>
        private void Start()
        {
            if (!Requested() && VhvrBlocker.Loaded())
            {
                Plugin.Log.LogInfo($"VrWindow: VHVR loaded (immersive VR), VR window inactive ({LaunchArgument} to force it)");
                s_instance = null;
                Destroy(this);
                return;
            }
            LogKeys();
            VrDiagnostics.Install();
            if (Requested())
                VrDiagnostics.EnableConsole();
            Application.onBeforeRender += OnBeforeRender;
            float delay = VrWindowConfig.DumpAfterSeconds.Value;
            if (delay > 0f)
                m_autoDumpAt = Time.unscaledTime + delay;
            StartProbe();
        }

        private void StartProbe()
        {
            m_autoStart = VrWindowConfig.AutoStart.Value;
            if (!OpenXrBackend.PlatformSupported)
            {
                m_autoStart = false;  // F8 will say why (OpenXrWindowSession.TryStart)
                Plugin.Log.LogWarning($"VrWindow: OpenXR requires Direct3D 11 ({SystemInfo.graphicsDeviceType}), headset not watched");
            }
            else
                m_probe = new HeadsetProbe(m_autoStart);
            if (!m_autoStart && Requested())
                m_auto.Toggle(running: false);  // launch option without AutoStart: session from launch
        }

        private void Update()
        {
            FollowProbe();
            if (IsPressed(VrWindowConfig.ToggleKey.Value))
                ManualToggle();
            WatchSession();
            Steer();
            UpdateDiagnostics();
            if (m_session == null)
            {
                m_desktop.Tick();
                return;
            }
            if (IsPressed(VrWindowConfig.RecenterKey.Value))
                m_session.RequestRecenter();
            FrameKeys.Update();
            m_session.Update();
        }

        /// <summary>New probe reading: logged; with AutoStart, the headset state drives the session.</summary>
        private void FollowProbe()
        {
            var reading = m_probe?.Reading;
            if (reading == null || reading.SameAs(m_lastReading))
                return;
            var previous = m_lastReading;
            m_lastReading = reading;
            string headset = !m_autoStart ? "not watched (AutoStart off)"
                : reading.Headset == VrAutoStart.Headset.Present ? "present"
                : reading.Headset == VrAutoStart.Headset.Absent ? "absent" : "unknown";
            Plugin.Log.LogInfo($"VrWindow: SteamVR {(reading.SteamVr ? "running" : "absent")}, headset {headset}"
                + (reading.Obstacle != null ? $" ({reading.Obstacle})" : ""));
            if (reading.RelaunchNeeded && previous?.RelaunchNeeded != true)
                Say(RelaunchMessage());
            if (m_autoStart)
                m_auto.SetHeadset(reading.Headset);
        }

        // i18n: top-left message in game; "on" means turned on (SteamVR running, headset switched on)
        private static string RelaunchMessage() => L.T("VR: restart the game with SteamVR and the headset on");

        /// <summary>Manual toggle; without the launch option, turning on requires a usable SteamVR (no SteamVR started
        /// by mistake, no screen cut for players without a headset).</summary>
        private void ManualToggle()
        {
            bool running = m_session != null;
            var reading = m_probe?.Reading;
            if (!running && !Requested() && reading != null && (!reading.SteamVr || reading.RelaunchNeeded))
            {
                string why = reading.SteamVr ? "restart the game with SteamVR and the headset on" : "SteamVR is not running";
                Plugin.Log.LogInfo($"VrWindow: {VrWindowConfig.ToggleKey.Value} has no effect, {why}");
                // i18n: top-left message in game, after pressing the VR on/off key
                Say(reading.SteamVr ? RelaunchMessage() : L.T("VR: SteamVR is not running"));
                return;
            }
            m_auto.Toggle(running);
        }

        /// <summary>Session failed, lost, or no image in the headset for a while: stopped, not restarted on its own.</summary>
        private void WatchSession()
        {
            if (m_session == null)
                return;
            string problem = m_session.Ended ? "headset lost or start failed"
                : m_auto.Stalled(m_session.Showing, Time.unscaledTime) ? $"no image in the headset for {VrAutoStart.StallSeconds:0} s"
                : null;
            if (problem == null)
                return;
            Plugin.Log.LogWarning($"VrWindow: {problem}, mode stopped; {VrWindowConfig.ToggleKey.Value} to try again"
                + (m_autoStart ? ", or turn the headset off and on again" : ""));
            m_auto.Failed();
            TurnOff();
        }

        private void Steer()
        {
            bool wanted = m_auto.Wanted(m_autoStart);
            if (wanted && m_session == null)
                TurnOn();
            else if (!wanted && m_session != null)
                TurnOff();
        }

        private void UpdateDiagnostics()
        {
            if (IsPressed(VrWindowConfig.DumpKey.Value))
                VrDiagnostics.Request();
            if (m_autoDumpAt >= 0f && Time.unscaledTime >= m_autoDumpAt)
            {
                m_autoDumpAt = -1f;
                VrDiagnostics.Request();
            }
            if (m_auditFrame >= 0 && Time.frameCount >= m_auditFrame)
            {
                m_auditFrame = -1;
                SessionAudit.Log($"after stop {m_stops}");
            }
        }

        /// <summary>Top-left message in game (nothing in the menu, log only).</summary>
        private static void Say(string message) => MessageHud.instance?.ShowMessage(MessageHud.MessageType.TopLeft, message);

        private void TurnOn()
        {
            m_probe?.Pause();  // creating the session waits for the probe's instance to be destroyed
            m_desktop.Stop();
            m_auditFrame = -1;
            SessionAudit.Log($"before session {m_stops + 1}");
            m_session = OpenXrWindowSession.TryStart();
            if (m_session == null)
            {
                Plugin.Log.LogWarning($"VrWindow: mode not started (OpenXR); {VrWindowConfig.ToggleKey.Value} to try again");
                m_auto.Failed();
                m_probe?.Resume();
                return;
            }
            m_auto.Started(Time.unscaledTime);
            VrDiagnostics.EnableConsole();
            Plugin.Log.LogInfo($"VrWindow: started (OpenXR); eye toggles on the numeric keypad ({VrWindowConfig.TestStatusKey.Value}: state)");
            m_submitLoop = StartCoroutine(SubmitLoop());
        }

        private void TurnOff()
        {
            if (m_submitLoop != null)
                StopCoroutine(m_submitLoop);
            m_submitLoop = null;
            FrameKeys.Stop();
            if (m_session == null)
                return;
            m_session.Stop();
            m_session = null;
            m_stops++;
            m_auditFrame = Time.frameCount + 2;  // Object.Destroy acts at the end of the frame
            m_desktop.Start(m_stops);
            m_probe?.Resume();
        }

        /// <summary>Fallback if <c>Application.onBeforeRender</c> were never called without XR: eyes rendered in our
        /// LateUpdate (order not guaranteed against GameCamera's, hence the choice of onBeforeRender).</summary>
        private void LateUpdate()
        {
            if (m_beforeRenderSeen || ++m_lateFrames < 30)
                return;
            if (m_lateFrames == 30)
                Plugin.Log.LogWarning("VrWindow: Application.onBeforeRender never called, eyes rendered in LateUpdate");
            RenderEyes();
        }

        /// <summary>After all LateUpdates (game camera placed), before the frame is rendered.</summary>
        private void OnBeforeRender()
        {
            m_beforeRenderSeen = true;
            RenderEyes();
        }

        private void RenderEyes()
        {
            try { m_session?.RenderEyes(); }
            catch (Exception e)
            {
                Plugin.Log.LogError($"VrWindow: eye rendering failed, mode stopped: {e}");
                m_auto.Failed();
                TurnOff();
            }
            VrDiagnostics.Tick(m_session);
        }

        private IEnumerator SubmitLoop()
        {
            var endOfFrame = new WaitForEndOfFrame();
            while (true)
            {
                yield return endOfFrame;
                try { m_session?.Submit(); }
                catch (Exception e)
                {
                    Plugin.Log.LogError($"VrWindow: sending to the headset failed, mode stopped: {e}");
                    m_submitLoop = null;  // TurnOff would stop the running coroutine
                    m_auto.Failed();
                    TurnOff();
                    yield break;
                }
            }
        }

        /// <summary>Read through <c>ZInput</c> (Input System since 1.0), like HotbarSlots. Exact modifiers: F7 does not
        /// trigger with Ctrl + F7.</summary>
        public static bool IsPressed(KeyboardShortcut shortcut)
            => shortcut.MainKey != KeyCode.None && ZInput.GetKeyDown(shortcut.MainKey) && ModifiersMatch(shortcut);

        /// <summary>The shortcut's modifiers held, and no other.</summary>
        public static bool ModifiersMatch(KeyboardShortcut shortcut)
        {
            var wanted = new List<KeyCode>(shortcut.Modifiers);
            foreach (var modifier in wanted)
                if (!ZInput.GetKey(modifier))
                    return false;
            return Held(wanted, KeyCode.LeftControl, KeyCode.RightControl) && Held(wanted, KeyCode.LeftAlt, KeyCode.RightAlt)
                && Held(wanted, KeyCode.LeftShift, KeyCode.RightShift);
        }

        /// <summary>True if the state of this modifier (left or right) matches the shortcut.</summary>
        private static bool Held(List<KeyCode> wanted, KeyCode left, KeyCode right)
            => wanted.Contains(left) || wanted.Contains(right) || !(ZInput.GetKey(left) || ZInput.GetKey(right));

        private void OnDestroy()
        {
            Application.onBeforeRender -= OnBeforeRender;
            TurnOff();
            m_probe?.Stop();
            m_probe = null;
        }

        /// <summary>Hot reload: session closed, cameras and textures destroyed, canvases given back to the screen,
        /// console commands removed, headset probe stopped (its OpenXR instance destroyed by its thread). VHVR is not
        /// reactivated.</summary>
        public static void Unload()
        {
            if (s_instance != null)
            {
                s_instance.TurnOff();
                s_instance.m_probe?.Stop();
                s_instance.m_probe = null;
                Destroy(s_instance);
            }
            s_instance = null;
            VrDiagnostics.Unload();
            VhvrBlocker.Unload();
            SessionAudit.Unload();
        }
    }
}

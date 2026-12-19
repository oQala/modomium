using HarmonyLib;
using UnityEngine;

namespace Modomium.Features.VrWindow.OpenXr
{
    /// <summary>
    /// Game pacing during a session: vsync off and no frame rate limit (<c>xrWaitFrame</c> paces on the headset; the
    /// monitor's vsync would make the headset miss images), <c>runInBackground</c> (the window loses focus when the
    /// headset takes it). The game's <c>PresentManager</c>, which sets vsync and limit again (60 in the menu or when
    /// paused, 30 in the background, otherwise the Graphics setting), is kept out of the way meanwhile
    /// (<see cref="PresentPatch"/>) and then takes over again. Game settings restored at the end.
    /// </summary>
    internal sealed class FramePacing
    {
        /// <summary>A session paces the game (read by <see cref="PresentPatch"/>).</summary>
        private static bool s_active;

        /// <summary>Game pacing held by a session (stop state).</summary>
        public static bool Active => s_active;

        private bool m_applied;
        private int m_vSync, m_targetFrameRate;
        private bool m_runInBackground;

        public void Follow(bool running)
        {
            if (running == m_applied) return;
            if (running)
            {
                m_vSync = QualitySettings.vSyncCount;
                m_targetFrameRate = Application.targetFrameRate;
                m_runInBackground = Application.runInBackground;
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
                Application.runInBackground = true;
            }
            else
            {
                QualitySettings.vSyncCount = m_vSync;
                Application.targetFrameRate = m_targetFrameRate;
                Application.runInBackground = m_runInBackground;
                ForgetPresentState();
            }
            m_applied = s_active = running;
        }

        /// <summary>The <c>PresentManager</c> sets vsync and limit again only when what it believes is in force changes:
        /// once that is forgotten, it reapplies its own (the current ones, not those from before the session) on its
        /// next frame.</summary>
        private static void ForgetPresentState()
        {
            var manager = GraphicsSettingsManager.Instance;
            var present = manager != null ? manager.m_presentManager : null;
            if (present == null) return;
            present.m_actualFrameRateLimit = null;
            present.m_actualVSyncCount = null;
        }

        /// <summary>During a session, instead of its update (every frame, <c>GraphicsSettingsManager.Update</c>): neither
        /// limit nor vsync, set only on change as it does, its state kept accurate (read by <see cref="PacingWatch"/>).
        /// Its target and its change event wait for the end of the session. Its first frames (workaround for a Vulkan
        /// crash) stay its own.</summary>
        [HarmonyPatch(typeof(PresentManager), "UpdatePresentSettingsWithVsyncCount", new System.Type[0])]
        private static class PresentPatch
        {
            private static bool Prefix(PresentManager __instance)
            {
                if (!s_active || __instance.m_framesForVulkanCrashWorkaround > 0) return true;
                if (__instance.m_actualFrameRateLimit != -1)
                {
                    __instance.m_actualFrameRateLimit = -1;
                    Application.targetFrameRate = -1;
                }
                if (__instance.m_actualVSyncCount != 0)
                {
                    __instance.m_actualVSyncCount = 0;
                    QualitySettings.vSyncCount = 0;
                }
                return false;
            }
        }
    }
}

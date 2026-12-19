using System;
using UnityEngine;

namespace Modomium.Perf
{
    /// <summary>
    /// Frame pacing imposed on the game, read in one go: Unity's vsync and frame rate limit, what the game's
    /// <c>PresentManager</c> asks for (it writes <c>vSyncCount</c> and <c>targetFrameRate</c> itself whenever its
    /// computed limit changes: 60 in the menu or when paused, 30 in the background with the vanilla reduction, otherwise
    /// the Graphics tab setting), and whether the window is in the foreground.
    /// </summary>
    internal readonly struct PacingSnapshot : IEquatable<PacingSnapshot>
    {
        public readonly int VSync, Target, PmTarget, PmRequested, PmLimit;
        public readonly bool PmVSync, Focused, HasPm;

        private PacingSnapshot(PresentManager pm)
        {
            VSync = QualitySettings.vSyncCount;
            Target = Application.targetFrameRate;
            Focused = Application.isFocused;
            HasPm = pm != null;
            PmVSync = HasPm && pm.m_setVSyncEnabled;
            PmTarget = HasPm ? pm.m_targetFrameRate : 0;
            PmRequested = HasPm ? pm.m_requestedTargetFrameRate : 0;
            PmLimit = HasPm ? (pm.m_actualFrameRateLimit ?? -2) : 0;
        }

        public static PacingSnapshot Read()
        {
            var manager = GraphicsSettingsManager.Instance;
            return new PacingSnapshot(manager != null ? manager.m_presentManager : null);
        }

        /// <summary>Vsync or frame rate limit in effect (Unity's effective values, which the PresentManager sets).</summary>
        public bool Limited => VSync > 0 || Target > 0;

        public bool Equals(PacingSnapshot other) => VSync == other.VSync && Target == other.Target
            && PmTarget == other.PmTarget && PmRequested == other.PmRequested && PmLimit == other.PmLimit
            && PmVSync == other.PmVSync && Focused == other.Focused && HasPm == other.HasPm;

        public override bool Equals(object obj) => obj is PacingSnapshot other && Equals(other);

        public override int GetHashCode() => (VSync * 397) ^ Target ^ (PmLimit << 8);

        public string Describe()
        {
            string game = !HasPm ? "PresentManager missing"
                : $"PresentManager: vsync requested {(PmVSync ? "yes" : "no")}, limit requested {PmRequested}, "
                  + $"target {PmTarget}, limit set {(PmLimit == -2 ? "none yet" : PmLimit.ToString())}";
            return $"vSyncCount {VSync}, targetFrameRate {Target}; {game}; window in foreground "
                + $"{(Focused ? "yes" : "no")}, background reduction {(global::Settings.ReduceBackgroundUsage ? "yes" : "no")}, "
                + FormattableString.Invariant($"screen {Screen.currentResolution.refreshRateRatio.value:0.##} Hz");
        }
    }
}

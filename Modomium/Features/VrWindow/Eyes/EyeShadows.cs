using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Modomium.Features.VrWindow
{
    /// <summary>Shadow setting of the eyes: distance (0 = the game's, negative = no shadows), sun cascades (0 = the
    /// game's) and cap on shadowed point lights (−1 = the game's).</summary>
    internal readonly struct EyeShadowSetting
    {
        public readonly float Distance;
        public readonly int Cascades, PointLights;

        public EyeShadowSetting(float distance, int cascades, int pointLights)
        {
            Distance = distance;
            Cascades = cascades;
            PointLights = pointLights;
        }

        public bool None => Distance < 0f;
        public bool IsGame => Distance == 0f && Cascades == 0 && PointLights < 0;

        public bool Same(EyeShadowSetting o) => Distance == o.Distance && Cascades == o.Cascades && PointLights == o.PointLights;

        public override string ToString()
        {
            if (None) return "no shadows";
            if (IsGame) return "the game's";
            return $"distance {(Distance > 0f ? $"{Distance:0} m" : "of the game")}, "
                + $"{(Cascades > 0 ? $"{Cascades} cascade{(Cascades > 1 ? "s" : "")}" : "cascades of the game")}, "
                + $"shadowed point lights {(PointLights < 0 ? "as in the game" : $"≤ {PointLights}")}";
        }
    }

    /// <summary>
    /// Lighter shadows in the eyes only (options <c>EyeShadowDistance</c>, <c>EyeShadowCascades</c>,
    /// <c>EyePointLightShadows</c>) to reduce their CPU cost. Unity's global settings (<c>QualitySettings</c>,
    /// <c>Light.shadows</c>) set just before rendering both eyes and restored just after, in the same call
    /// (<c>onBeforeRender</c>): the game, the desktop camera and other cameras never see them change, nothing stays set
    /// between two frames (hot reload, mode stop: nothing to give back). Game settings:
    /// <c>GraphicsSettingsManager.ApplyQualitySettings</c> (shadow quality: 80/120/150 m, 2/3/4 cascades),
    /// <c>LightLod</c> (shadow of a point light turned on within 20 m of the player, cap <c>m_shadowLimit</c>).
    /// </summary>
    internal static class EyeShadows
    {
        /// <summary>Presets of the test key (<see cref="EyeTests"/>).</summary>
        private static readonly EyeShadowSetting[] s_presets =
        {
            new EyeShadowSetting(0f, 0, -1),
            new EyeShadowSetting(80f, 2, 1),
            new EyeShadowSetting(40f, 1, 0),
            new EyeShadowSetting(-1f, 0, 0),
        };

        private static readonly List<(Light Light, LightShadows Shadows)> s_cut = new List<(Light, LightShadows)>();
        private static readonly List<Light> s_shadowed = new List<Light>();
        private static readonly System.Comparison<Light> s_nearest = (a, b)
            => (a.transform.position - s_from).sqrMagnitude.CompareTo((b.transform.position - s_from).sqrMagnitude);
        private static Vector3 s_from;
        private static float s_distance;
        private static int s_cascades;
        private static ShadowQuality s_quality;
        private static bool s_distanceSet, s_cascadesSet, s_qualitySet;
        private static bool s_logged;
        private static (ShadowQuality, float, int, ShadowResolution, ShadowProjection, int) s_loggedGame;
        private static EyeShadowSetting s_loggedWant;

        /// <summary>Point lights shadowed by the game, and those deprived of shadows in the eyes, at the last render.</summary>
        public static int LastShadowed { get; private set; }
        public static int LastCut { get; private set; }

        public static EyeShadowSetting Current()
            => new EyeShadowSetting(VrWindowConfig.EyeShadowDistance.Value, VrWindowConfig.EyeShadowCascades.Value,
                VrWindowConfig.EyePointLightShadows.Value);

        /// <summary>Sets the eye shadows; <paramref name="from"/>: position of the game camera (nearest lights kept).
        /// Always followed by <see cref="Restore"/>.</summary>
        public static void Apply(Vector3 from)
        {
            var want = Current();
            LogIfChanged(want);
            LastShadowed = LastCut = 0;
            if (want.IsGame)
                return;
            if (want.None)
            {
                s_quality = QualitySettings.shadows;
                QualitySettings.shadows = ShadowQuality.Disable;
                s_qualitySet = true;
                return;
            }
            if (want.Distance > 0f)
            {
                s_distance = QualitySettings.shadowDistance;
                QualitySettings.shadowDistance = want.Distance;
                s_distanceSet = true;
            }
            if (want.Cascades > 0)
            {
                s_cascades = QualitySettings.shadowCascades;
                QualitySettings.shadowCascades = want.Cascades;
                s_cascadesSet = true;
            }
            if (want.PointLights >= 0)
                CapPointLights(want.PointLights, from);
        }

        /// <summary>Restores everything <see cref="Apply"/> set.</summary>
        public static void Restore()
        {
            if (s_qualitySet) QualitySettings.shadows = s_quality;
            if (s_distanceSet) QualitySettings.shadowDistance = s_distance;
            if (s_cascadesSet) QualitySettings.shadowCascades = s_cascades;
            s_qualitySet = s_distanceSet = s_cascadesSet = false;
            foreach (var (light, shadows) in s_cut)
                if (light != null)
                    light.shadows = shadows;
            s_cut.Clear();
        }

        /// <summary>Keeps the shadow of the <paramref name="cap"/> nearest shadowed lights (those managed by
        /// <c>LightLod</c>: fires, torches, sconces, etc.), cuts the others.</summary>
        private static void CapPointLights(int cap, Vector3 from)
        {
            s_shadowed.Clear();
            foreach (var lod in LightLod.m_lights)
            {
                var light = lod != null ? lod.m_light : null;
                if (light != null && light.isActiveAndEnabled && light.shadows != LightShadows.None
                    && light.type != LightType.Directional)
                    s_shadowed.Add(light);
            }
            LastShadowed = s_shadowed.Count;
            if (s_shadowed.Count <= cap)
                return;
            s_from = from;
            s_shadowed.Sort(s_nearest);
            for (int i = cap; i < s_shadowed.Count; i++)
            {
                s_cut.Add((s_shadowed[i], s_shadowed[i].shadows));
                s_shadowed[i].shadows = LightShadows.None;
            }
            LastCut = s_shadowed.Count - cap;
        }

        /// <summary>One line at the first render and at each change of the game or eye settings (compared without
        /// allocating: called every frame).</summary>
        private static void LogIfChanged(EyeShadowSetting want)
        {
            var game = (QualitySettings.shadows, QualitySettings.shadowDistance, QualitySettings.shadowCascades,
                QualitySettings.shadowResolution, QualitySettings.shadowProjection, LightLod.m_shadowLimit);
            if (s_logged && game == s_loggedGame && want.Same(s_loggedWant))
                return;
            s_logged = true;
            s_loggedGame = game;
            s_loggedWant = want;
            Plugin.Log.LogInfo($"VrWindow: shadows: game {GameText()}; eyes: {want}");
        }

        private static string GameText()
            => $"{QualitySettings.shadows}, {QualitySettings.shadowDistance:0} m, {QualitySettings.shadowCascades} cascades, "
               + $"resolution {QualitySettings.shadowResolution}, projection {QualitySettings.shadowProjection}, "
               + $"shadowed point lights ≤ {(LightLod.m_shadowLimit < 0 ? "no cap" : LightLod.m_shadowLimit.ToString())}";

        /// <summary>Short summary for the periodic perf line.</summary>
        public static string Short()
        {
            var want = Current();
            return want.IsGame ? "game" : want.None ? "none"
                : $"{(want.Distance > 0f ? $"{want.Distance:0}" : "game")} m/{(want.Cascades > 0 ? want.Cascades.ToString() : "game")} "
                  + $"casc./point {(want.PointLights < 0 ? "game" : want.PointLights.ToString())}";
        }

        /// <summary>Next preset of the test key, saved in the cfg; returns its description. Hand-set values outside
        /// the presets: back to the game's shadows.</summary>
        public static string Cycle()
        {
            var now = Current();
            int next = 0;
            for (int i = 0; i < s_presets.Length; i++)
                if (s_presets[i].Same(now))
                    next = (i + 1) % s_presets.Length;
            var p = s_presets[next];
            VrWindowConfig.EyeShadowDistance.Value = p.Distance;
            VrWindowConfig.EyeShadowCascades.Value = p.Cascades;
            VrWindowConfig.EyePointLightShadows.Value = p.PointLights;
            return p.ToString();
        }

        public static void Describe(StringBuilder text)
            => text.AppendLine($"Shadows: game {GameText()}; eyes: {Current()} (last render: {LastShadowed} point lights "
                + $"shadowed by the game, {LastCut} deprived of shadows in the eyes)");
    }
}

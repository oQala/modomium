using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using BepInEx.Bootstrap;
using Modomium.Features.VrWindow;
using Modomium.Perf;
using UnityEngine;
using static System.FormattableString;

namespace Modomium.Features.PerfBench
{
    /// <summary>
    /// Context of a measurement (key, value pairs): versions, hardware, graphics API and render threading, resolution,
    /// Unity and game graphics settings, frame pacing, position and in-game time, instances. Read only.
    /// </summary>
    internal static class BenchContext
    {
        public static List<KeyValuePair<string, string>> Capture(Camera camera)
        {
            var c = new List<KeyValuePair<string, string>>();
            void Add(string key, object value) => c.Add(new KeyValuePair<string, string>(key, Convert.ToString(value, CultureInfo.InvariantCulture)));
            Add("modomium", Plugin.Version);
            Add("valheim", global::Version.GetVersionString());
            Add("unity", Application.unityVersion);
            Add("development_build", Debug.isDebugBuild);
            Add("wine_proton", SteamVrProcess.UnderWine);
            Add("os", SystemInfo.operatingSystem);
            Add("cpu", $"{SystemInfo.processorType} ({SystemInfo.processorCount} logical threads)");
            Add("ram_mb", SystemInfo.systemMemorySize);
            Add("gpu", $"{SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsMemorySize} MB)");
            Add("graphics_api", $"{SystemInfo.graphicsDeviceType} ({SystemInfo.graphicsDeviceVersion})");
            Add("render_threading", SystemInfo.renderingThreadingMode);
            Add("multithreaded_rendering", SystemInfo.graphicsMultiThreaded);
            Add("screen", Invariant($"{Screen.width}x{Screen.height} {Screen.fullScreenMode}, {Screen.currentResolution.refreshRateRatio.value:0.##} Hz"));
            Add("vram", SessionAudit.VideoMemoryText());
            Add("pacing", PacingSnapshot.Read().Describe());
            AddQuality(Add);
            AddCamera(Add, camera);
            AddGameSettings(Add);
            AddWorld(Add, camera);
            Add("mods", Mods());
            return c;
        }

        private static void AddQuality(Action<string, object> add)
        {
            int level = QualitySettings.GetQualityLevel();
            add("unity_quality", level < QualitySettings.names.Length ? QualitySettings.names[level] : level.ToString());
            add("shadows", Invariant($"{QualitySettings.shadows}, distance {QualitySettings.shadowDistance:0} m, {QualitySettings.shadowCascades} cascades, ")
                + $"{QualitySettings.shadowResolution}, projection {QualitySettings.shadowProjection}");
            add("lod_bias", QualitySettings.lodBias);
            add("lod_max", QualitySettings.maximumLODLevel);
            add("pixel_lights", QualitySettings.pixelLightCount);
            add("msaa", QualitySettings.antiAliasing);
            add("anisotropic", QualitySettings.anisotropicFiltering);
            add("textures_mip_limit", QualitySettings.globalTextureMipmapLimit);
            add("soft_particles", QualitySettings.softParticles);
            add("realtime_probes", QualitySettings.realtimeReflectionProbes);
        }

        private static void AddCamera(Action<string, object> add, Camera camera)
        {
            if (camera == null)
            {
                add("camera", "not found");
                return;
            }
            var target = camera.targetTexture;
            add("camera", $"{camera.name}, {camera.actualRenderingPath}, HDR {camera.allowHDR}, MSAA {camera.allowMSAA}, "
                + Invariant($"field of view {camera.fieldOfView:0.#}°, planes {camera.nearClipPlane:0.###}-{camera.farClipPlane:0} m"));
            add("resolution_3d", target != null ? $"{target.width}x{target.height} (render texture)" : $"{camera.pixelWidth}x{camera.pixelHeight}");
        }

        /// <summary>Active game settings (Graphics tab): fields of <c>GraphicsSettingsState</c>.</summary>
        private static void AddGameSettings(Action<string, object> add)
        {
            var manager = GraphicsSettingsManager.Instance;
            if (manager == null) return;
            object state = manager.ActiveSettings;
            foreach (var field in state.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                add("game." + (field.Name.StartsWith("m_") ? field.Name.Substring(2) : field.Name), field.GetValue(state));
        }

        private static void AddWorld(Action<string, object> add, Camera camera)
        {
            var player = Player.m_localPlayer;
            if (player != null)
            {
                var p = player.transform.position;
                add("position", Invariant($"{p.x:0.0} {p.y:0.0} {p.z:0.0}, biome {Heightmap.FindBiome(p)}"));
            }
            if (camera != null)
                add("camera_view", $"{camera.transform.position:F1} rotation {camera.transform.eulerAngles:F0}");
            var env = EnvMan.instance;
            if (env != null)
                add("time_weather", Invariant($"day {env.GetDayFraction():0.000}, {env.GetCurrentEnvironment()?.m_name}"));
            add("network_instances", ZNetScene.instance != null ? ZNetScene.instance.NrOfInstances() : -1);
            add("characters", Character.GetAllCharacters().Count);
            add("server", ZNet.instance == null ? "?" : ZNet.instance.IsServer() ? "local host" : "client");
            add("connected_players", ZNet.instance != null ? ZNet.instance.GetNrOfPlayers() : -1);
        }

        private static string Mods()
        {
            var names = new List<string>();
            foreach (var info in Chainloader.PluginInfos.Values)
                names.Add($"{info.Metadata.Name} {info.Metadata.Version}");
            return string.Join(", ", names);
        }
    }
}

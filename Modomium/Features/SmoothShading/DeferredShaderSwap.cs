using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityGraphicsSettings = UnityEngine.Rendering.GraphicsSettings;

namespace Modomium.Features.SmoothShading
{
    /// <summary>
    /// Replaces the game's deferred lighting shader (<c>ToonDeferredShading2017</c>, which takes the place of
    /// <c>Hidden/Internal-DeferredShading</c> and whose hard-coded ramp creates colour bands) with ours, read from the
    /// embedded bundle (<c>smoothshading.bundle</c>, made by tools/build-shaders.sh). Global Unity setting
    /// (<c>GraphicsSettings</c>, never rewritten by the game's code): set at load, undone when unticked and at Unload.
    /// </summary>
    internal static class DeferredShaderSwap
    {
        private const string ResourceName = "Modomium.SmoothShading.bundle";
        /// <summary>Load name given at build time (tools/unity-shaders/Assets/Editor/BuildShaderBundle.cs).</summary>
        private const string AssetName = "SmoothDeferredShading";
        /// <summary>
        /// Vanilla state (mode, shader) kept in the AppDomain: a hot-reloaded version must not mistake our shader, left in
        /// place by a previous version that did not unload properly, for the game's.
        /// </summary>
        private const string VanillaKey = "Modomium.SmoothShading.Vanilla";

        private static AssetBundle s_bundle;
        private static Shader s_shader;

        internal static void Install()
        {
            Vanilla();
            SmoothShadingConfig.Enabled.SettingChanged += (_, __) => Refresh();
            Refresh();
        }

        /// <summary>Back to the game's shader, then bundle unloaded: the next version loads the same one again.</summary>
        internal static void Unload()
        {
            Restore();
            if (s_bundle != null)
                s_bundle.Unload(true);
            s_bundle = null;
            s_shader = null;
        }

        private static void Refresh()
        {
            if (SmoothShadingConfig.Enabled.Value)
                Apply();
            else
                Restore();
        }

        private static void Apply()
        {
            var shader = LoadShader();
            if (shader == null || UnityGraphicsSettings.GetCustomShader(BuiltinShaderType.DeferredShading) == shader)
                return;
            UnityGraphicsSettings.SetShaderMode(BuiltinShaderType.DeferredShading, BuiltinShaderMode.UseCustom);
            UnityGraphicsSettings.SetCustomShader(BuiltinShaderType.DeferredShading, shader);
            Plugin.Log.LogInfo($"SmoothShading: deferred lighting replaced with {shader.name}");
        }

        /// <summary>Restores the vanilla state if our shader (from this version or a previous one) is in place.</summary>
        private static void Restore()
        {
            var current = UnityGraphicsSettings.GetCustomShader(BuiltinShaderType.DeferredShading);
            if (current == null || (current != s_shader && current.name != ShaderName()))
                return;
            var vanilla = Vanilla();
            UnityGraphicsSettings.SetCustomShader(BuiltinShaderType.DeferredShading, (Shader)vanilla[1]);
            UnityGraphicsSettings.SetShaderMode(BuiltinShaderType.DeferredShading, (BuiltinShaderMode)vanilla[0]);
            Plugin.Log.LogInfo("SmoothShading: game's deferred lighting restored");
        }

        private static string ShaderName() => s_shader != null ? s_shader.name : "Hidden/Modomium/SmoothDeferredShading";

        /// <summary>The game's { mode, shader }, read once per game start (before any replacement) and logged.</summary>
        private static object[] Vanilla()
        {
            var domain = System.AppDomain.CurrentDomain;
            if (domain.GetData(VanillaKey) is object[] saved)
                return saved;
            var mode = UnityGraphicsSettings.GetShaderMode(BuiltinShaderType.DeferredShading);
            var shader = UnityGraphicsSettings.GetCustomShader(BuiltinShaderType.DeferredShading);
            Plugin.Log.LogInfo($"SmoothShading: game's deferred lighting: {(shader != null ? shader.name : "none")} (mode {mode})");
            saved = new object[] { mode, shader };
            domain.SetData(VanillaKey, saved);
            return saved;
        }

        /// <summary>Shader loaded and supported by the graphics card, otherwise null (logged: we stay vanilla).</summary>
        private static Shader LoadShader()
        {
            if (s_shader != null)
                return s_shader;
            if (s_bundle == null)
                s_bundle = FindLoadedBundle() ?? LoadEmbeddedBundle();
            if (s_bundle == null)
                return null;
            var shader = s_bundle.LoadAsset<Shader>(AssetName);
            if (shader == null)
                Plugin.Log.LogWarning($"SmoothShading: \"{AssetName}\" missing from the bundle: game's lighting kept");
            else if (!shader.isSupported)
                Plugin.Log.LogWarning($"SmoothShading: {shader.name} not supported ({SystemInfo.graphicsDeviceType}): "
                    + "game's lighting kept");
            else
                s_shader = shader;
            return s_shader;
        }

        /// <summary>
        /// Bundle left loaded by a previous version that did not unload properly: Unity would refuse to load a second copy
        /// (same internal files).
        /// </summary>
        private static AssetBundle FindLoadedBundle()
        {
            foreach (var bundle in AssetBundle.GetAllLoadedAssetBundles())
                if (bundle != null && bundle.Contains(AssetName))
                    return bundle;
            return null;
        }

        private static AssetBundle LoadEmbeddedBundle()
        {
            using (var stream = typeof(DeferredShaderSwap).Assembly.GetManifestResourceStream(ResourceName))
            {
                if (stream == null)
                {
                    Plugin.Log.LogWarning("SmoothShading: shader bundle missing from the DLL (tools/build-shaders.sh not run "
                        + "yet): game's lighting kept");
                    return null;
                }
                using (var bytes = new MemoryStream())
                {
                    stream.CopyTo(bytes);
                    var bundle = AssetBundle.LoadFromMemory(bytes.ToArray());
                    if (bundle == null)
                        Plugin.Log.LogWarning("SmoothShading: bundle load refused by Unity (error above): "
                            + "game's lighting kept");
                    return bundle;
                }
            }
        }
    }
}

using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds the bundle of the SmoothShading shader, run by tools/build-shaders.sh
/// (<c>-executeMethod BuildShaderBundle.Build</c>). A single StandaloneWindows64 bundle compiled for Direct3D 11,
/// Vulkan and OpenGL Core, loaded by the mod on Windows (D3D11) as on Linux (Vulkan). Any error (shader, build) ends
/// the editor with a non-zero code.
/// </summary>
public static class BuildShaderBundle
{
    private const string ShaderPath = "Assets/Shaders/SmoothDeferredShading.shader";
    private const string BundleName = "smoothshading.bundle";
    /// <summary>Load name in the bundle, read by the mod (DeferredShaderSwap.AssetName).</summary>
    private const string AssetName = "SmoothDeferredShading";
    private const BuildTarget Target = BuildTarget.StandaloneWindows64;
    private static readonly GraphicsDeviceType[] Apis =
        { GraphicsDeviceType.Direct3D11, GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLCore };

    public static void Build()
    {
        try
        {
            Run();
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            Debug.LogError("BuildShaderBundle: FAILED: " + e.Message);
            EditorApplication.Exit(1);
        }
    }

    private static void Run()
    {
        PlayerSettings.SetUseDefaultGraphicsAPIs(Target, false);
        PlayerSettings.SetGraphicsAPIs(Target, Apis);

        AssetDatabase.ImportAsset(ShaderPath, ImportAssetOptions.ForceUpdate);
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
        if (shader == null)
            throw new Exception("shader not found: " + ShaderPath);
        CheckShader(shader);

        var outDir = Path.Combine(Path.GetTempPath(), "modomium-shader-bundle");
        Directory.CreateDirectory(outDir);
        var build = new AssetBundleBuild
        {
            assetBundleName = BundleName,
            assetNames = new[] { ShaderPath },
            addressableNames = new[] { AssetName },
        };
        int errors = 0;
        Application.LogCallback count = (_, __, type) =>
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                errors++;
        };
        Application.logMessageReceived += count;
        AssetBundleManifest manifest;
        try
        {
            // StrictMode: fails if an error is logged during the build (compile error of a variant, for one of the
            // three APIs, for instance).
            manifest = BuildPipeline.BuildAssetBundles(outDir, new[] { build },
                BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode, Target);
        }
        finally
        {
            Application.logMessageReceived -= count;
        }
        if (manifest == null || errors > 0)
            throw new Exception($"bundle build failed (errors logged above: {errors})");

        var destination = Path.GetFullPath(Path.Combine(Application.dataPath,
            "../../../Modomium/Features/SmoothShading", BundleName));
        if (!Directory.Exists(Path.GetDirectoryName(destination)))
            throw new Exception("feature folder not found: " + Path.GetDirectoryName(destination));
        File.Copy(Path.Combine(outDir, BundleName), destination, true);
        Debug.Log($"BuildShaderBundle: OK: {destination} ({new FileInfo(destination).Length} bytes, "
            + $"APIs: {string.Join(", ", Apis)})");
    }

    /// <summary>Compile errors known to the editor (those specific to one API come out at build time, StrictMode).</summary>
    private static void CheckShader(Shader shader)
    {
        foreach (var message in ShaderUtil.GetShaderMessages(shader))
            Debug.Log($"BuildShaderBundle: shader {message.severity} ({message.platform}) line {message.line}: {message.message}");
        if (ShaderUtil.ShaderHasError(shader))
            throw new Exception("the shader has compile errors: " + ShaderPath);
        Debug.Log($"BuildShaderBundle: shader \"{shader.name}\" imported without errors");
    }
}

using HarmonyLib;
using UnityEngine;

namespace Modomium.Features.AmbientOcclusion
{
    /// <summary>
    /// SSAO intensity multiplied. <c>EnvMan.SetEnv</c> calls <c>SetEnvironmentAOParams</c> every FixedUpdate with the
    /// current environment's intensity, so a setting change applies at once.
    /// </summary>
    [HarmonyPatch(typeof(CameraEffects), nameof(CameraEffects.SetEnvironmentAOParams), new System.Type[] { typeof(Color), typeof(float) })]
    internal static class AmbientOcclusionPatch
    {
        private static void Prefix(ref float intensity)
        {
            if (AmbientOcclusionConfig.Enabled.Value)
                intensity *= AmbientOcclusionConfig.Intensity.Value;
        }
    }
}

using System.Collections.Generic;
using AmplifyOcclusion;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace Modomium.Features.VrWindow
{
    /// <summary>
    /// Adapts Amplify's ambient occlusion to the eye cameras (off-axis frustum, rendered by hand), without touching the
    /// flat screen's.
    /// </summary>
    internal static class EyeAmplify
    {
        private static readonly int s_uvToView = Shader.PropertyToID("_AO_UVToView");
        private static readonly int s_halfProjScale = Shader.PropertyToID("_AO_HalfProjScale");

        /// <summary>Eye cameras (kept by <see cref="EyeCamera"/>).</summary>
        public static readonly HashSet<Camera> Eyes = new HashSet<Camera>();

        private static bool IsEye(Camera camera) => Eyes.Count > 0 && Eyes.Contains(camera);

        /// <summary>Toggles the reprojection of the occlusion in the eyes (option <c>EyeAoMatrixReprojection</c>).</summary>
        public static void ToggleReprojection()
            => VrWindowConfig.EyeAoMatrixReprojection.Value = !VrWindowConfig.EyeAoMatrixReprojection.Value;

        public static string ReprojectionText()
            => VrWindowConfig.EyeAoMatrixReprojection.Value ? "eye matrices" : "motion vectors";

        /// <summary>
        /// <c>UpdateGlobalShaderConstants</c> derives the projection from <c>Camera.fieldOfView</c> (the game's, symmetric
        /// frustum): pixel positions (<c>_AO_UVToView</c>) and on-screen radius (<c>_AO_HalfProjScale</c>). The eyes have
        /// a narrower frustum, offset differently for each eye, hence a shifted occlusion, different between the eyes and
        /// with a small radius. Set again here from their true projection (scales P00, P11; offsets P02, P12).
        /// </summary>
        [HarmonyPatch(typeof(AmplifyOcclusionCommon), nameof(AmplifyOcclusionCommon.UpdateGlobalShaderConstants),
            new[] { typeof(CommandBuffer), typeof(TargetDesc), typeof(Camera), typeof(bool), typeof(bool) },
            new[] { ArgumentType.Normal, ArgumentType.Ref, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal })]
        private static class ProjectionPatch
        {
            private static void Postfix(CommandBuffer cb, ref TargetDesc aTarget, Camera aCamera, bool isDownsample,
                bool isFilterDownsample)
            {
                if (!IsEye(aCamera))
                    return;
                var p = aCamera.projectionMatrix;
                // View = ((2u − 1 + P02) / P00; (2v − 1 + P12) / P11) × depth; symmetric: P02 = P12 = 0 (original).
                cb.SetGlobalVector(s_uvToView, new Vector4(2f / p.m00, 2f / p.m11, (p.m02 - 1f) / p.m00, (p.m12 - 1f) / p.m11));
                // Original: fullHeight / (2 tan(fov / 2)), where 1 / tan(fov / 2) = P11 of a symmetric projection.
                float scale = isDownsample || isFilterDownsample ? 0.25f : 0.5f;
                cb.SetGlobalFloat(s_halfProjScale, aTarget.fullHeight * p.m11 * 0.5f * scale);
            }
        }

        /// <summary>
        /// The temporal filter follows the occlusion history through the camera's motion vectors, wrong in the eyes
        /// (as for TAA and motion blur); without them, Amplify reprojects through the camera matrices, read at render
        /// time, so right here. Short getter that Mono could in theory have inlined into its callers already: its ~23
        /// bytes of IL exceed the limit (20), and it is patched before any camera.
        /// </summary>
        [HarmonyPatch(typeof(AmplifyOcclusionEffect), nameof(AmplifyOcclusionEffect.UsingMotionVectors), MethodType.Getter)]
        private static class ReprojectionPatch
        {
            private static void Postfix(AmplifyOcclusionEffect __instance, ref bool __result)
            {
                if (__result && IsEye(__instance.m_targetCamera) && VrWindowConfig.EyeAoMatrixReprojection.Value)
                    __result = false;
            }
        }
    }
}

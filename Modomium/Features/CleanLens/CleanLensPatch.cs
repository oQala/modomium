using HarmonyLib;
using UnityEngine;
using UnityEngine.PostProcessing;

namespace Modomium.Features.CleanLens
{
    /// <summary>
    /// Bloom drawn without its lens dirt texture, on every camera: the final material gets the plain bloom keyword
    /// instead of the lens dirt one. Nothing to restore: <c>PostProcessingBehaviour.OnRenderImage</c> clears the
    /// keywords of that material every frame before <c>Prepare</c> sets them again.
    /// </summary>
    [HarmonyPatch(typeof(BloomComponent), nameof(BloomComponent.Prepare),
        new System.Type[] { typeof(RenderTexture), typeof(Material), typeof(Texture) })]
    internal static class CleanLensPatch
    {
        private const string BloomWithDirt = "BLOOM_LENS_DIRT", PlainBloom = "BLOOM";

        private static void Postfix(Material uberMaterial)
        {
            if (!CleanLensConfig.Enabled.Value || !uberMaterial.IsKeywordEnabled(BloomWithDirt))
                return;
            uberMaterial.DisableKeyword(BloomWithDirt);
            uberMaterial.EnableKeyword(PlainBloom);
        }
    }
}

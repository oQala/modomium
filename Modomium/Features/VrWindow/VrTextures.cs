using UnityEngine;

namespace Modomium.Features.VrWindow
{
    /// <summary>Freeing of the mode's render textures.</summary>
    internal static class VrTextures
    {
        /// <summary>Releases then destroys <paramref name="texture"/> (no effect if null). If it is still the active
        /// target (<c>Graphics.Blit</c> leaves it so), the active target is first set back to the screen: otherwise
        /// Unity warns "Releasing render texture that is set to be RenderTexture.active!" (seen at every stop).</summary>
        public static void Free(RenderTexture texture)
        {
            if (texture == null)
                return;
            if (RenderTexture.active == texture)
                RenderTexture.active = null;
            texture.Release();
            Object.Destroy(texture);
        }
    }
}

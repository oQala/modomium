using HarmonyLib;

namespace Modomium.Features.Grappling
{
    /// <summary>
    /// <c>GrapplingPoint</c> (only caller) sets a temporary FOV <c>m_FOVTarget</c> when it attaches, then
    /// <c>ResetTempFOV</c> when it lets go. Without <c>SetTempFOV</c>, the reset does nothing (<c>m_fovBase</c> and
    /// <c>m_fovInertia</c> stay at 0); if it was already used, it restores the original FOV: disabling in mid-flight is safe.
    /// </summary>
    [HarmonyPatch(typeof(GameCamera), nameof(GameCamera.SetTempFOV), new System.Type[] { typeof(float), typeof(float) })]
    internal static class GrapplingFovPatch
    {
        private static bool Prefix() => !GrapplingConfig.FixedFov.Value;
    }
}

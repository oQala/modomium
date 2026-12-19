using HarmonyLib;
using Modomium.Features.SettingsMenu;
using Valheim.SettingsGui;

namespace Modomium.Features.GraphicsPreview
{
    /// <summary>
    /// Tab opened: stores the current settings, and adds <see cref="SliderPeek"/> to the quality sliders (not the frame
    /// rate limit one, which has no visible effect): the window fades out while a slider is dragged.
    /// </summary>
    [HarmonyPatch(typeof(GraphicsSettings), nameof(GraphicsSettings.Initialize), new System.Type[0])]
    internal static class GraphicsPreviewInitializePatch
    {
        private static void Postfix(GraphicsSettings __instance)
        {
            GraphicsPreview.Begin();
            foreach (var slider in __instance.m_dynamicQualitySliders)
                if (slider != null && slider.GetComponent<SliderPeek>() == null)
                    slider.gameObject.AddComponent<SliderPeek>();
        }
    }

    /// <summary>An integer setting (list, slider) changed in the tab.</summary>
    [HarmonyPatch(typeof(GraphicsSettings), "ModifySetting", new[] { typeof(GraphicsSettingInt), typeof(int) })]
    internal static class GraphicsPreviewModifyIntPatch
    {
        private static void Postfix() => GraphicsPreview.MarkDirty();
    }

    /// <summary>A toggle changed in the tab.</summary>
    [HarmonyPatch(typeof(GraphicsSettings), "ModifySetting", new[] { typeof(GraphicsSettingBool), typeof(bool) })]
    internal static class GraphicsPreviewModifyBoolPatch
    {
        private static void Postfix() => GraphicsPreview.MarkDirty();
    }

    /// <summary>
    /// Preset changed with the arrows: does not touch <c>m_currentSettingsRaw</c> (the UI is set without notification),
    /// the preset is applied over the raw settings when applying, as for OK.
    /// </summary>
    [HarmonyPatch(typeof(GraphicsSettings), nameof(GraphicsSettings.ChangePreset), new[] { typeof(int) })]
    internal static class GraphicsPreviewChangePresetPatch
    {
        private static void Postfix() => GraphicsPreview.MarkDirty();
    }

    /// <summary>At most one application per frame, however many changes.</summary>
    [HarmonyPatch(typeof(GraphicsSettings), "Update", new System.Type[0])]
    internal static class GraphicsPreviewUpdatePatch
    {
        private static void Postfix(GraphicsSettings __instance) => GraphicsPreview.Flush(__instance);
    }

    /// <summary>
    /// <c>UpdateUI</c> is subscribed to <c>GraphicsSettingsChanged</c>: it would overwrite the state being edited with
    /// the manager's and lengthen <c>m_qualityDropdowns</c> at each call (vanilla bug of <c>PopulateRenderScales</c>).
    /// Skipped while we apply.
    /// </summary>
    [HarmonyPatch(typeof(GraphicsSettings), "UpdateUI", new System.Type[0])]
    internal static class GraphicsPreviewUpdateUIPatch
    {
        private static bool Prefix() => !GraphicsPreview.Applying;
    }

    /// <summary>OK: the game saves and applies, the preview has nothing left to restore.</summary>
    [HarmonyPatch(typeof(GraphicsSettings), nameof(GraphicsSettings.OnOkAsync), new[] { typeof(OkActionCompletedHandler) })]
    internal static class GraphicsPreviewOkPatch
    {
        private static void Prefix() => GraphicsPreview.Confirm();
    }

    /// <summary>Window closed (Cancel, Esc, or any other destruction): restored if not OK.</summary>
    [HarmonyPatch(typeof(GraphicsSettings), nameof(GraphicsSettings.Terminate), new System.Type[0])]
    internal static class GraphicsPreviewTerminatePatch
    {
        private static void Postfix() => GraphicsPreview.End();
    }
}

using System;
using System.Collections.Generic;
using System.Text;
using BepInEx.Configuration;
using UnityEngine;

namespace Modomium.Features.VrWindow
{
    /// <summary>OpenXR layer of the eyes (option <c>EyeLayer</c>, keypad /).</summary>
    internal enum EyeLayerMode { Projection, Quads }

    /// <summary>
    /// Eye toggles on the numeric keypad: submission to the headset (<c>EyeLayer</c>, projection layer, one quad per eye as a
    /// fallback), image effects turned off in the eyes (saved in <c>EyeEffectsOff</c>,
    /// like <c>modomium_vrfx</c>), eye shadow presets (<see cref="EyeShadows"/>) and ambient occlusion tracking
    /// (<see cref="EyeAmplify"/>). Everything is saved in the cfg: nothing to give back to the game when the mode stops.
    /// State shown at the top left on each press and written in the dump. Test tool: English only, not translated,
    /// like the console commands.
    /// </summary>
    internal static class EyeTests
    {
        private const float NoteSeconds = 6f;

        /// <summary>Image effects toggled by the keys: key (<see cref="EyeEffects"/>) and displayed name.</summary>
        private static readonly (Func<ConfigEntry<KeyboardShortcut>> Key, string Effect, string Name)[] s_effects =
        {
            (() => VrWindowConfig.TestAoKey, "AmplifyOcclusionEffect", "ambient occlusion"),
            (() => VrWindowConfig.TestSunShaftsKey, "SunShafts", "sun shafts"),
            (() => VrWindowConfig.TestPostKey, "PostProcessingBehaviour", "post-processing"),
            (() => VrWindowConfig.TestHeatKey, "HeatDistortImageEffect", "heat"),
        };

        /// <summary>Numeric keypad keys (text input already ruled out by <see cref="FrameKeys"/>).</summary>
        public static void Update()
        {
            if (Pressed(VrWindowConfig.EyeLayerKey))
                Show("Eye submission: " + Describe(VrWindowConfig.EyeLayer.Value =
                    VrWindowConfig.EyeLayer.Value == EyeLayerMode.Projection ? EyeLayerMode.Quads : EyeLayerMode.Projection));
            foreach (var effect in s_effects)
                if (Pressed(effect.Key()))
                    Show($"{Capitalize(effect.Name)} in the eyes: {(WorldEyes.ToggleEffect(effect.Effect) ? "off" : "on")}");
            if (Pressed(VrWindowConfig.TestAoReprojectionKey))
            {
                EyeAmplify.ToggleReprojection();
                Show("Ambient occlusion of the eyes, tracking: " + EyeAmplify.ReprojectionText());
            }
            if (Pressed(VrWindowConfig.TestShadowsKey))
                Show("Eye shadows: " + EyeShadows.Cycle());
            if (Pressed(VrWindowConfig.TestStatusKey))
                Show("Eye toggles");
            if (Pressed(VrWindowConfig.TestResetKey))
            {
                ResetEffects();
                Show("Effects of the keys turned back on in the eyes");
            }
        }

        /// <summary>Turns back on in the eyes the effects turned off by the keys (the other keys of
        /// <c>EyeEffectsOff</c> stay).</summary>
        private static void ResetEffects()
        {
            foreach (var effect in s_effects)
                if (WorldEyes.EffectsOff().Contains(effect.Effect))
                    WorldEyes.ToggleEffect(effect.Effect);
        }

        public static void Describe(StringBuilder text) => text.AppendLine("Eye toggles: " + Summary().Replace('\n', ' '));

        private static void Show(string change)
        {
            SettingNote.Show(change + "\n" + Summary(), NoteSeconds);
            Plugin.Log.LogInfo($"VrWindow: toggle: {change}");
        }

        private static string Summary()
        {
            var parts = new List<string>();
            var off = WorldEyes.EffectsOff();
            foreach (var effect in s_effects)
                parts.Add($"{Key(effect.Key())} {effect.Name} {(off.Contains(effect.Effect) ? "off" : "on")}");
            return string.Join(" · ", parts) + $"\n{Key(VrWindowConfig.EyeLayerKey)} {SubmissionText()}"
                + $" · {Key(VrWindowConfig.TestShadowsKey)} shadows {EyeShadows.Current()}"
                + $" · {Key(VrWindowConfig.TestAoReprojectionKey)} occlusion tracked by {EyeAmplify.ReprojectionText()}"
                + $"\n{Key(VrWindowConfig.TestStatusKey)} state · {Key(VrWindowConfig.TestResetKey)} turn the effects back on";
        }

        /// <summary>Submission of the eyes to the headset, for the periodic summary and the dump.</summary>
        public static string SubmissionText() => Describe(VrWindowConfig.EyeLayer.Value);

        private static string Key(ConfigEntry<KeyboardShortcut> entry)
        {
            var key = entry.Value.MainKey;
            switch (key)
            {
                case KeyCode.KeypadDivide: return "N/";
                case KeyCode.KeypadMultiply: return "N*";
                case KeyCode.KeypadPeriod: return "N.";
                case KeyCode.KeypadPlus: return "N+";
                case KeyCode.KeypadMinus: return "N−";
            }
            return key >= KeyCode.Keypad0 && key <= KeyCode.Keypad9 ? "N" + (int)(key - KeyCode.Keypad0) : entry.Value.ToString();
        }

        private static string Describe(EyeLayerMode mode)
            => mode == EyeLayerMode.Projection ? "projection layer" : "one quad per eye";

        private static string Capitalize(string text) => char.ToUpperInvariant(text[0]) + text.Substring(1);

        private static bool Pressed(ConfigEntry<KeyboardShortcut> entry) => VrWindowMode.IsPressed(entry.Value);
    }
}

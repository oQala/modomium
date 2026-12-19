using System;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace Modomium.Features.VrWindow
{
    /// <summary>
    /// Ambient occlusion alone of each eye in the diagnostic dump: <c>ao-left.png</c>, <c>ao-right.png</c> and a block
    /// of figures comparing the eyes (<see cref="AoMeasures"/>). Read from the history of Amplify's temporal filter,
    /// where the eye has just written the occlusion it applied (at the computation size, before upscaling): nothing
    /// more is rendered or changed, and the previous frame is still there. An occlusion that is right here but wrong
    /// in the image therefore points at how it is applied.
    /// </summary>
    internal static class AoDump
    {
        private const int Columns = 8, Rows = 4;

        /// <summary>A failure here (Amplify changed by a game update) does not lose the rest of the dump.</summary>
        public static void Write(EyeRig rig, string dir, StringBuilder text)
        {
            text.AppendLine().AppendLine("Ambient occlusion of the eyes (share of light kept, 0-255, 255 = no occlusion):");
            try { WriteEyes(rig, dir, text); }
            catch (Exception e)
            {
                text.AppendLine($"  read failed: {e.Message}");
                Plugin.Log.LogError($"VrWindow: ambient occlusion dump failed: {e}");
            }
        }

        private static void WriteEyes(EyeRig rig, string dir, StringBuilder text)
        {
            var left = WriteEye(rig.Camera(0).Camera, "  left eye: ", Path.Combine(dir, "ao-left.png"), text, out int width);
            var right = WriteEye(rig.Camera(1).Camera, "  right eye: ", Path.Combine(dir, "ao-right.png"), text, out _);
            if (left != null && right != null && left.Length == right.Length)
                Compare(left, right, width, text);
        }

        /// <summary>Image and figures of one eye; null (and the reason in the summary) without computed occlusion.</summary>
        private static byte[] WriteEye(Camera eye, string title, string path, StringBuilder text, out int width)
        {
            width = 0;
            var effect = eye.GetComponent<AmplifyOcclusionEffect>();
            string missing = Missing(effect);
            text.Append(title);
            if (missing != null)
            {
                text.AppendLine(missing);
                return null;
            }
            var texture = effect.m_temporalAccumRT[effect.m_curTemporalIdx];
            width = texture.width;
            var look = Look(effect, eye);
            var history = Bytes(texture);
            var image = AoMeasures.Shade(history, look);
            Save(image, width, texture.height, path);
            text.Append($"{Path.GetFileName(path)} {width}×{texture.height}, mean {AoMeasures.Mean(image):0.0}, grain "
                + $"{AoMeasures.Grain(image, width):0.00}, filter confidence {100 * AoMeasures.Confidence(history):0} %");
            if (effect.m_sampleStep > 1)
            {
                var before = AoMeasures.Shade(Bytes(effect.m_temporalAccumRT[effect.m_prevTemporalIdx]), look);
                text.Append($", shimmer {AoMeasures.Difference(before, image):0.00} (difference with the previous frame: "
                    + "meaningful only with camera and head still)");
            }
            text.AppendLine();
            Describe(effect, eye, text);
            return image;
        }

        /// <summary>Why the eye has no occlusion to show, or null if it has one.</summary>
        private static string Missing(AmplifyOcclusionEffect effect)
        {
            if (effect == null)
                return "none (the game camera has no such effect, in the menu for instance)";
            if (!effect.enabled)
                return WorldEyes.EffectsOff().Contains(nameof(AmplifyOcclusionEffect))
                    ? "turned off in the eyes (EyeEffectsOff)" : "turned off by the game (graphics options)";
            var history = effect.m_temporalAccumRT;
            if (history == null || Array.Exists(history, texture => texture == null || !texture.IsCreated()))
                return "unreadable (temporal filter off, or no frame yet)";
            return null;
        }

        private static AoLook Look(AmplifyOcclusionEffect effect, Camera eye) => new AoLook
        {
            Intensity = effect.Intensity, Power = effect.PowerExponent, Tint = effect.Tint.linear.grayscale,
            FarClip = eye.farClipPlane, Fade = effect.FadeEnabled, FadeStart = effect.FadeStart,
            FadeLength = Math.Max(0.01, effect.FadeLength), FadeIntensity = effect.FadeToIntensity,
            FadePower = effect.FadeToPowerExponent, FadeTint = effect.FadeToTint.linear.grayscale,
        };

        private static void Describe(AmplifyOcclusionEffect effect, Camera eye, StringBuilder text)
        {
            string follow = !effect.UsingTemporalFilter ? "off"
                : effect.UsingMotionVectors ? "by motion vectors" : "by eye matrices";
            text.AppendLine($"    temporal filter {follow}, SampleCount {effect.SampleCount}, normals {effect.PerPixelNormals}, "
                + $"apply method {effect.ApplyMethod}, radius {effect.Radius}, intensity {effect.Intensity}, power "
                + $"{effect.PowerExponent}, tint {effect.Tint}, frame {effect.m_sampleStep}");
            var buffers = eye.GetCommandBuffers(CameraEvent.BeforeImageEffectsOpaque);
            text.AppendLine("    command buffers before image effects: "
                + string.Join(", ", Array.ConvertAll(buffers, buffer => buffer.name)));
        }

        /// <summary>Difference between the eyes by cells: parallax rules out a pixel-by-pixel comparison.</summary>
        private static void Compare(byte[] left, byte[] right, int width, StringBuilder text)
        {
            var l = AoMeasures.CellMeans(left, width, Columns, Rows);
            var r = AoMeasures.CellMeans(right, width, Columns, Rows);
            var gap = AoMeasures.Gap(l, r);
            text.AppendLine($"  right − left, by cells ({Columns} × {Rows}): mean difference {gap.Mean:0.0}, largest {gap.Max:0.0}");
            for (int row = Rows - 1; row >= 0; row--)  // pixels stored bottom to top
            {
                text.Append("   ");
                for (int column = 0; column < Columns; column++)
                {
                    int cell = row * Columns + column;
                    text.Append((r[cell] - l[cell]).ToString("+0.0;-0.0;0.0").PadLeft(8));
                }
                text.AppendLine();
            }
        }

        private static byte[] Bytes(RenderTexture texture)
        {
            var image = VrDump.Read(texture);
            try { return image.GetRawTextureData(); }
            finally { UnityEngine.Object.Destroy(image); }
        }

        private static void Save(byte[] values, int width, int height, string path)
        {
            var image = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                image.SetPixels32(Array.ConvertAll(values, v => new Color32(v, v, v, 255)));
                File.WriteAllBytes(path, image.EncodeToPNG());
            }
            finally
            {
                UnityEngine.Object.Destroy(image);
            }
        }
    }
}

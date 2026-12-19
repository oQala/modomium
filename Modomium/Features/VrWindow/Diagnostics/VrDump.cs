using System;
using System.IO;
using System.Text;
using BepInEx;
using UnityEngine;

namespace Modomium.Features.VrWindow
{
    /// <summary>
    /// A diagnostic dump, written to <c>BepInEx/vrwindow-dumps/&lt;date&gt;/</c>: images of both eyes, of their ambient
    /// occlusion (<see cref="AoDump"/>), of the HUD and of the game camera at the same moment (rendered as is, desktop
    /// screen cut or not) as PNG, and <c>summary.txt</c> (cameras, matrices, formats, game/eye effects, measures of
    /// each image: mean colour and sharpness, to compare the eyes with the game image without a headset).
    /// </summary>
    internal static class VrDump
    {
        public static string Folder => Path.Combine(Paths.BepInExRootPath, "vrwindow-dumps");

        /// <summary>Main thread, eyes of the frame already rendered. Returns the path of the folder written.</summary>
        public static string Write(WorldEyes eyes, OpenXrWindowSession session)
        {
            string dir = Path.Combine(Folder, DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(dir);
            var text = new StringBuilder();
            Header(text, eyes, session);
            text.AppendLine().AppendLine("Images (mean colour 0-255, sharpness = mean difference between neighbouring pixels, mean alpha):");
            for (int i = 0; i < 2; i++)
                Save(eyes.Rig.Eye(i), Path.Combine(dir, i == 0 ? "eye-left.png" : "eye-right.png"), text);
            if (session?.Hud != null)
                Save(session.Hud, Path.Combine(dir, "hud.png"), text);
            SaveOriginal(eyes, Path.Combine(dir, "game.png"), text);
            AoDump.Write(eyes.Rig, dir, text);
            text.AppendLine().AppendLine("Game camera:");
            DescribeCamera(text, eyes.Source);
            eyes.Rig.Describe(text);
            File.WriteAllText(Path.Combine(dir, "summary.txt"), text.ToString());
            return dir;
        }

        private static void Header(StringBuilder text, WorldEyes eyes, OpenXrWindowSession session)
        {
            text.AppendLine($"Modomium VrWindow, dump of {DateTime.Now:yyyy-MM-dd HH:mm:ss}, frame {Time.frameCount}");
            text.AppendLine($"Graphics: {SystemInfo.graphicsDeviceType} ({SystemInfo.graphicsDeviceName}), platform "
                + $"{Application.platform}, colour space {QualitySettings.activeColorSpace}, screen {Screen.width}×{Screen.height}, "
                + $"quality anti-aliasing {QualitySettings.antiAliasing}, lodBias {QualitySettings.lodBias}");
            text.AppendLine($"Unity fog: {RenderSettings.fog}, {RenderSettings.fogMode}, density {RenderSettings.fogDensity}, "
                + $"start {RenderSettings.fogStartDistance} end {RenderSettings.fogEndDistance}, colour {RenderSettings.fogColor}");
            if (session != null)
                session.Describe(text);
            else
                text.AppendLine("Backend: none (dump without a headset, eyes placed at the recenter point)");
            var shot = eyes.Shot;
            var f = shot.Quad;
            text.AppendLine($"Frame: {f.Width:0.000} × {f.Height:0.000} m at {f.Distance} m "
                + $"({WindowShot.AngleOf(f.Width, f.Distance):0.#}°), centre at {f.CenterY} m; {FrameKeys.Describe(shot.Framing)}, "
                + $"frustums through a frame of {shot.View.Width:0.000} m, pull-back {shot.PullBack:0.00} m; world scale σ "
                + $"{shot.Sigma:0.000}; desktop cut {(eyes.Cut != null ? "yes" : "no")}");
            var off = WorldEyes.EffectsOff();
            text.AppendLine($"Effects off in the eyes (EyeEffectsOff): {(off.Count == 0 ? "none" : string.Join(", ", off))}");
            text.AppendLine($"Screen profile: {ScreenProfile.Name(ScreenProfile.Menu)}");
            EyeTests.Describe(text);
        }

        /// <summary>Game camera (and its sky) rendered as the game sets it, at the eyes' size.</summary>
        private static void SaveOriginal(WorldEyes eyes, string path, StringBuilder text)
        {
            var source = eyes.Source;
            var eye = eyes.Rig.Eye(0);
            var target = new RenderTexture(eye.width, eye.height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default)
            { name = "Modomium VrWindow game dump" };
            target.Create();
            try
            {
                Action render = () =>
                {
                    RenderInto(EyeRig.RenderedSky(eyes.Sky, source.clearFlags), target);  // camera untouched here
                    RenderInto(source, target);
                };
                if (eyes.Cut != null) eyes.Cut.WithOriginal(render);
                else render();
                Save(target, path, text);
            }
            finally
            {
                target.Release();
                UnityEngine.Object.Destroy(target);
            }
        }

        private static void RenderInto(Camera camera, RenderTexture target)
        {
            if (camera == null)
                return;
            var previous = camera.targetTexture;
            camera.targetTexture = target;
            try { camera.Render(); }
            finally { camera.targetTexture = previous; }
        }

        private static void Save(RenderTexture texture, string path, StringBuilder text)
        {
            var image = Read(texture);
            try
            {
                File.WriteAllBytes(path, image.EncodeToPNG());
                text.AppendLine($"  {Path.GetFileName(path)}: {texture.width}×{texture.height} {texture.format} "
                    + $"sRGB {texture.sRGB}, {Measure(image.GetPixels32(), texture.width)}");
            }
            finally
            {
                UnityEngine.Object.Destroy(image);
            }
        }

        /// <summary>RGBA copy of a render texture, bytes as they are (to be destroyed by the caller).</summary>
        public static Texture2D Read(RenderTexture texture)
        {
            var previous = RenderTexture.active;
            var image = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false, !texture.sRGB);
            try
            {
                RenderTexture.active = texture;
                image.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0, false);
                image.Apply(false);
                return image;
            }
            catch
            {
                UnityEngine.Object.Destroy(image);
                throw;
            }
            finally
            {
                RenderTexture.active = previous;
            }
        }

        private static string Measure(Color32[] pixels, int width)
        {
            double r = 0, g = 0, b = 0, a = 0, edge = 0;
            int edges = 0;
            for (int i = 0; i < pixels.Length; i++)
            {
                var p = pixels[i];
                r += p.r; g += p.g; b += p.b; a += p.a;
                if ((i + 1) % width != 0 && i + 1 < pixels.Length)
                {
                    edge += Math.Abs(Luma(p) - Luma(pixels[i + 1]));
                    edges++;
                }
                if (i + width < pixels.Length)
                {
                    edge += Math.Abs(Luma(p) - Luma(pixels[i + width]));
                    edges++;
                }
            }
            double n = Math.Max(1, pixels.Length);
            return $"mean {r / n:0} {g / n:0} {b / n:0}, sharpness {edge / Math.Max(1, edges):0.00}, alpha {a / n:0}";
        }

        private static double Luma(Color32 p) => 0.299 * p.r + 0.587 * p.g + 0.114 * p.b;

        public static void DescribeCamera(StringBuilder text, Camera c)
        {
            if (c == null)
            {
                text.AppendLine("  (none)");
                return;
            }
            var t = c.targetTexture;
            text.AppendLine($"  \"{c.name}\" active {c.isActiveAndEnabled}, rendering {c.renderingPath} → {c.actualRenderingPath}, "
                + $"HDR {c.allowHDR}, MSAA {c.allowMSAA}, clear {c.clearFlags} {c.backgroundColor}, depth {c.depth}, "
                + $"textures {c.depthTextureMode}");
            text.AppendLine($"  planes {c.nearClipPlane:0.###}–{c.farClipPlane:0.#}, field of view {c.fieldOfView:0.##}°, aspect "
                + $"{c.aspect:0.###}, pixels {c.pixelWidth}×{c.pixelHeight}, mask 0x{c.cullingMask:X8}, target "
                + (t == null ? "screen" : $"{t.name} {t.width}×{t.height} {t.format} sRGB {t.sRGB} MSAA {t.antiAliasing}"));
            text.AppendLine($"  position {c.transform.position} rotation {c.transform.rotation.eulerAngles}");
            text.AppendLine($"  projection {Rows(c.projectionMatrix)}");
            text.AppendLine($"  non-jittered projection {Rows(c.nonJitteredProjectionMatrix)}");
        }

        private static string Rows(Matrix4x4 m)
        {
            var rows = new string[4];
            for (int i = 0; i < 4; i++)
                rows[i] = $"[{m[i, 0]:0.####} {m[i, 1]:0.####} {m[i, 2]:0.####} {m[i, 3]:0.####}]";
            return string.Join(" ", rows);
        }
    }
}

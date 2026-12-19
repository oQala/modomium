using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using BepInEx;
using UnityEngine;

namespace Modomium.Features.LoadingArt
{
    /// <summary>
    /// List of the folder's images (read once at startup) and on-demand loading of an image picked at random,
    /// different from the previous one. A single live texture at a time: the artworks are ~6000 × 3300 px, i.e.
    /// ~80 MB of VRAM each.
    /// </summary>
    internal static class LoadingArtLibrary
    {
        /// <summary>
        /// <c>ImageConversion.LoadImage(Texture2D, byte[], bool)</c> resolved by reflection: Unity 6's
        /// <c>ReadOnlySpan&lt;byte&gt;</c> overload breaks the net48 build (predefined type missing).
        /// </summary>
        private static readonly System.Func<Texture2D, byte[], bool, bool> LoadImage =
            (System.Func<Texture2D, byte[], bool, bool>)System.Delegate.CreateDelegate(
                typeof(System.Func<Texture2D, byte[], bool, bool>),
                typeof(ImageConversion).GetMethod("LoadImage", new[] { typeof(Texture2D), typeof(byte[]), typeof(bool) }));

        private static string[] s_files;
        private static volatile bool s_rescan;
        private static bool s_folderMissing;
        private static int s_last = -1;
        private static Texture2D s_texture;
        private static Sprite s_sprite;
        private static bool s_keepForGame;

        internal static bool Available
        {
            get
            {
                // Folder appeared since (download finished by an unloaded assembly): read again.
                if (s_files == null || s_rescan || (s_folderMissing && Directory.Exists(Folder)))
                    Scan();
                return LoadingArtConfig.Enabled.Value && s_files.Length > 0;
            }
        }

        /// <summary>
        /// Image folder, absolute (Folder setting relative to BepInEx/plugins/Modomium/). Not Assembly.Location:
        /// empty, the loader starts the core from its bytes.
        /// </summary>
        internal static string Folder
        {
            get
            {
                string folder = LoadingArtConfig.Folder.Value;
                return Path.IsPathRooted(folder) ? folder : Path.Combine(Paths.PluginPath, Plugin.Name, folder);
            }
        }

        /// <summary>
        /// Asks for the folder to be read again at the next access (main thread). Callable from another thread: the
        /// downloader uses it once the artworks are in place.
        /// </summary>
        internal static void Invalidate() => s_rescan = true;

        private static void Scan()
        {
            s_rescan = false;
            s_files = new string[0];
            string folder = Folder;
            s_folderMissing = !Directory.Exists(folder);
            if (s_folderMissing)
            {
                Plugin.Log.LogInfo($"LoadingArt: folder missing, feature inactive: {folder}");
                return;
            }
            var files = new List<string>();
            foreach (string file in Directory.GetFiles(folder))
                if (LoadingArtImages.IsImage(Path.GetFileName(file)))
                    files.Add(file);
            files.Sort(System.StringComparer.Ordinal);
            s_files = files.ToArray();
            Plugin.Log.LogInfo($"LoadingArt: {s_files.Length} image(s) in {folder}");
        }

        /// <summary>Current image if it is still alive (texture included), otherwise null.</summary>
        internal static Sprite Current => s_sprite != null && s_texture != null ? s_sprite : null;

        /// <summary>
        /// Reserves the current image for the next in-game loading screen: loading a game keeps the menu's image
        /// for the player's spawn. The reservation lives in a static, so it survives the scene change (not a hot
        /// reload: new draw, harmless).
        /// </summary>
        internal static void KeepForGame() => s_keepForGame = true;

        /// <summary>Image of the in-game screen: the one reserved by the menu if still alive, otherwise a new draw.</summary>
        internal static Sprite NextForGame()
        {
            bool keep = s_keepForGame;
            s_keepForGame = false;
            Sprite current = Current;
            if (keep && current != null)
            {
                Plugin.Log.LogInfo("LoadingArt: menu image kept in game");
                return current;
            }
            if (keep)
                Plugin.Log.LogWarning("LoadingArt: menu image lost at the scene change, new draw");
            return Next();
        }

        /// <summary>Loads a new random image; the former one is destroyed.</summary>
        internal static Sprite Next()
        {
            int index = Random.Range(0, s_files.Length);
            if (s_files.Length > 1 && index == s_last)
                index = (index + 1) % s_files.Length;
            s_last = index;
            Release();
            var watch = Stopwatch.StartNew();
            s_texture = new Texture2D(2, 2, TextureFormat.RGB24, false);
            if (!LoadImage(s_texture, File.ReadAllBytes(s_files[index]), true))
            {
                Plugin.Log.LogWarning($"LoadingArt: unreadable image: {s_files[index]}");
                Release();
                return null;
            }
            s_sprite = Sprite.Create(s_texture, new Rect(0, 0, s_texture.width, s_texture.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            Plugin.Log.LogInfo($"LoadingArt: {Path.GetFileName(s_files[index])} ({s_texture.width}×{s_texture.height}) in {watch.ElapsedMilliseconds} ms");
            return s_sprite;
        }

        /// <summary>Releases the current texture (and the sprite); safe without a texture.</summary>
        internal static void Release()
        {
            if (s_sprite != null)
                Object.Destroy(s_sprite);
            if (s_texture != null)
                Object.Destroy(s_texture);
            s_sprite = null;
            s_texture = null;
        }
    }
}

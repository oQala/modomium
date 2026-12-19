using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Modomium.Features.LoadingArt
{
    /// <summary>
    /// Sets up a full-screen background image, whole and undistorted (black bars if needed), inserted into a vanilla
    /// loading screen hierarchy: black backdrop then artwork at the requested index, the vanilla plain backgrounds of
    /// the same parent (opaque Image without a sprite) disabled so they do not cover the artwork. The artwork stays
    /// disabled as long as it has no sprite (an Image without a sprite draws as plain white).
    /// Everything put in the scene is found again by name (never by type: hot reload) and remembered for
    /// <see cref="Unload"/>.
    /// </summary>
    internal static class LoadingArtView
    {
        private const string BackdropName = "ModomiumLoadingBackdrop";
        private const string ArtName = "ModomiumLoadingArt";

        private static readonly List<Transform> s_parents = new List<Transform>();
        private static readonly List<Image> s_hidden = new List<Image>();

        /// <summary>
        /// Creates black backdrop + artwork under <paramref name="parent"/> from <paramref name="siblingIndex"/>, or
        /// reuses those already in place (idempotent).
        /// </summary>
        internal static Image Install(Transform parent, int siblingIndex)
        {
            if (!s_parents.Contains(parent))
                s_parents.Add(parent);
            Image black = Find(parent, BackdropName) ?? CreateImage(parent, BackdropName);
            black.color = Color.black;
            black.transform.SetSiblingIndex(siblingIndex);
            Image art = Find(parent, ArtName) ?? CreateImage(parent, ArtName);
            art.transform.SetSiblingIndex(siblingIndex + 1);
            art.enabled = !IsBlank(art);
            DisableSolidBackgrounds(parent);
            return art;
        }

        /// <summary>Gives <paramref name="image"/> an image picked at random, stretched to its parent.</summary>
        internal static void Apply(Image image) => Apply(image, LoadingArtLibrary.Next());

        /// <summary>Gives <paramref name="sprite"/> (nothing if null) to <paramref name="image"/>, stretched to its parent.</summary>
        internal static void Apply(Image image, Sprite sprite)
        {
            if (sprite == null)
                return;
            image.sprite = sprite;
            image.type = Image.Type.Simple;
            image.preserveAspect = true;
            image.color = Color.white;
            image.enabled = true;
            Stretch(image.rectTransform);
        }

        /// <summary>
        /// True if the artwork would draw as white: sprite missing or destroyed, or texture destroyed (an Image without
        /// a valid sprite renders a plain white rectangle).
        /// </summary>
        internal static bool IsBlank(Image image)
        {
            return image == null || image.sprite == null || image.sprite.texture == null;
        }

        /// <summary>Disables a vanilla Image, remembered for <see cref="Unload"/>.</summary>
        internal static void Hide(Image image)
        {
            if (image == null || !image.enabled)
                return;
            image.enabled = false;
            s_hidden.Add(image);
        }

        /// <summary>Disables the Images of <paramref name="root"/> whose sprite starts with <paramref name="spritePrefix"/>.</summary>
        internal static int HideSprites(Transform root, string spritePrefix)
        {
            int hidden = 0;
            foreach (Image image in root.GetComponentsInChildren<Image>(true))
                if (image.sprite != null && image.sprite.name.StartsWith(spritePrefix, System.StringComparison.OrdinalIgnoreCase))
                {
                    Hide(image);
                    hidden++;
                }
            return hidden;
        }

        /// <summary>
        /// Restores the scene (plugin unload): our objects destroyed, the vanilla Images enabled again, the current
        /// texture released. Parents destroyed in the meantime (back to the menu) are skipped.
        /// </summary>
        internal static void Unload()
        {
            foreach (Transform parent in s_parents)
                if (parent != null)
                    DestroyNamed(parent);
            foreach (Image image in s_hidden)
                if (image != null)
                    image.enabled = true;
            s_parents.Clear();
            s_hidden.Clear();
            LoadingArtLibrary.Release();
        }

        /// <summary>Diagnostics: direct children of each parent, with their Image if any.</summary>
        internal static void LogHierarchy(params Transform[] parents)
        {
            foreach (Transform parent in parents)
            {
                if (parent == null)
                    continue;
                for (int i = 0; i < parent.childCount; i++)
                {
                    Transform child = parent.GetChild(i);
                    Image image = child.GetComponent<Image>();
                    string tint = image == null ? "-"
                        : $"{(image.enabled ? "" : "(disabled) ")}{image.color} {(image.sprite == null ? "no sprite" : image.sprite.name)}";
                    Plugin.Log.LogInfo($"LoadingArt:   {parent.name}[{i}] {child.name} active={child.gameObject.activeSelf} image={tint}");
                }
            }
        }

        /// <summary>Vanilla plain background: opaque Image without a sprite, direct child, other than ours.</summary>
        private static void DisableSolidBackgrounds(Transform parent)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (child.name == BackdropName || child.name == ArtName)
                    continue;
                Image image = child.GetComponent<Image>();
                if (image != null && image.enabled && image.sprite == null && image.color.a >= 0.99f)
                {
                    Hide(image);
                    Plugin.Log.LogInfo($"LoadingArt: vanilla plain background disabled: {parent.name}/{child.name}");
                }
            }
        }

        /// <summary>Named direct child, by name (a component set by another assembly has another type).</summary>
        private static Image Find(Transform parent, string name)
        {
            Transform child = parent.Find(name);
            return child == null ? null : child.GetComponent<Image>();
        }

        /// <summary>
        /// Destroys every direct child with our names (duplicates from earlier reloads included). Immediate: the new
        /// assembly searches by name right after, an object waiting for destruction would still be found.
        /// </summary>
        private static void DestroyNamed(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Transform child = parent.GetChild(i);
                if (child.name == BackdropName || child.name == ArtName)
                    Object.DestroyImmediate(child.gameObject);
            }
        }

        private static Image CreateImage(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            Image image = go.GetComponent<Image>();
            image.raycastTarget = false;
            Stretch(image.rectTransform);
            return image;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}

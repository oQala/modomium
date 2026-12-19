using System.Collections.Generic;
using Modomium.I18n;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Modomium.Features.VrWindow
{
    /// <summary>
    /// HUD and menus in a screen-sized texture (HUD overlay): each root canvas in "Screen Space - Overlay" switches to
    /// "Screen Space - Camera" on an orthographic camera of the mod, placed so that the canvas's world coordinates stay
    /// the screen's pixels (plane z = 0, as in Overlay): the game, which places health bars, damage and chat bubbles
    /// by <c>transform.position = screen point</c>, and clicks (<c>GraphicRaycaster</c> rays,
    /// <c>RectTransformUtility</c> without a camera) stay right. An Overlay canvas of the mod copies the texture back
    /// to the desktop screen, with the software cursor (the hardware cursor is not in the headset).
    /// </summary>
    internal sealed class UiCapture
    {
        private const float ScanSeconds = 0.2f;

        private readonly List<Canvas> m_converted = new List<Canvas>();
        private readonly Dictionary<GameObject, int> m_layers = new Dictionary<GameObject, int>();
        private readonly GameObject m_root;
        private readonly Camera m_camera;
        private readonly Canvas m_mirror;
        private readonly RawImage m_mirrorImage;
        private readonly RectTransform m_cursor;
        private readonly CameraRenderTimer m_renderTimer;
        private float m_nextScan;
        private long m_updateTicks;
        private Text m_note;

        public RenderTexture Texture { get; private set; }

        public UiCapture()
        {
            m_root = new GameObject("Modomium VrWindow HUD");
            Object.DontDestroyOnLoad(m_root);
            m_camera = CreateCamera(m_root.transform);
            m_mirror = CreateMirror(m_root.transform, out m_mirrorImage);
            m_cursor = CursorSprite.Create(m_root.transform, m_camera);
            m_renderTimer = new CameraRenderTimer(m_camera);
            Resize();
            Plugin.Log.LogInfo($"VrWindow: HUD captured at {Texture.width}×{Texture.height} px");
        }

        private static Camera CreateCamera(Transform parent)
        {
            var go = new GameObject("Modomium VrWindow HUD camera");
            go.transform.SetParent(parent, false);
            var camera = go.AddComponent<Camera>();
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.cullingMask = 1 << LayerMask.NameToLayer("UI");
            camera.nearClipPlane = 0.01f;
            camera.farClipPlane = 100000f;  // the game puts the depth of the target point in z (health bars)
            camera.depth = 100f;
            camera.useOcclusionCulling = false;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            camera.renderingPath = RenderingPath.Forward;
            return camera;
        }

        private static Canvas CreateMirror(Transform parent, out RawImage image)
        {
            var go = new GameObject("Modomium VrWindow HUD mirror");
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;
            image = new GameObject("image").AddComponent<RawImage>();
            image.transform.SetParent(go.transform, false);
            image.raycastTarget = false;
            var rect = image.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return canvas;
        }

        /// <summary>Message on the desktop screen when the world is no longer drawn there (<see cref="DesktopCut"/>).</summary>
        public void SetDesktopNote(bool visible)
        {
            if (m_note == null && visible)
            {
                m_note = CreateNote(m_mirror.transform);
                ShowNoteText();
                L.Changed += ShowNoteText;
            }
            if (m_note != null && m_note.gameObject.activeSelf != visible)
                m_note.gameObject.SetActive(visible);
        }

        private void ShowNoteText()
        {
            if (m_note != null)
                // i18n: small line at the bottom of the desktop screen while the headset shows the game; {0} is a key
                m_note.text = L.T("World image off on this screen during VR ({0}: stop VR)", VrWindowConfig.ToggleKey.Value);
        }

        private static Text CreateNote(Transform parent)
        {
            var text = new GameObject("message").AddComponent<Text>();
            text.transform.SetParent(parent, false);
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 18;
            text.color = new Color(1f, 1f, 1f, 0.6f);
            text.alignment = TextAnchor.LowerCenter;
            text.raycastTarget = false;
            var rect = text.rectTransform;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 8f);
            rect.sizeDelta = new Vector2(0f, 30f);
            return text;
        }

        /// <summary>CPU time (ms, main thread) of the HUD since the last call: <see cref="Update"/> and rendering of its
        /// camera (<see cref="CameraRenderTimer"/>).</summary>
        public double TakeCostMs()
        {
            double ms = m_updateTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency + m_renderTimer.TakeMs();
            m_updateTicks = 0;
            return ms;
        }

        /// <summary>Every frame: screen size, new canvases, cursor.</summary>
        public void Update()
        {
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            UpdateCore();
            m_updateTicks += System.Diagnostics.Stopwatch.GetTimestamp() - start;
        }

        private void UpdateCore()
        {
            if (Texture.width != Screen.width || Texture.height != Screen.height)
                Resize();
            if (Time.unscaledTime >= m_nextScan)
            {
                m_nextScan = Time.unscaledTime + ScanSeconds;
                ConvertCanvases();
            }
            bool cursor = Cursor.visible && Cursor.lockState != CursorLockMode.Locked && Mouse.current != null;
            m_cursor.gameObject.SetActive(cursor);
            if (cursor)
                m_cursor.position = (Vector3)Mouse.current.position.ReadValue();
        }

        private void Resize()
        {
            if (Texture != null)
            {
                m_camera.targetTexture = null;
                VrTextures.Free(Texture);
            }
            int w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
            Texture = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default)
            { name = "Modomium VrWindow HUD" };
            Texture.Create();
            m_camera.targetTexture = Texture;
            m_camera.orthographicSize = h / 2f;
            m_camera.transform.position = new Vector3(w / 2f, h / 2f, -1f);
            m_camera.transform.rotation = Quaternion.identity;
            m_mirrorImage.texture = Texture;
        }

        private void ConvertCanvases()
        {
            foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (canvas == m_mirror || canvas.renderMode != RenderMode.ScreenSpaceOverlay || !IsRoot(canvas))
                    continue;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = m_camera;
                canvas.planeDistance = 1f;
                m_converted.Add(canvas);
                MoveToUiLayer(canvas);
            }
            m_converted.RemoveAll(c => c == null);
        }

        /// <summary>
        /// Canvas outside the UI layer (e.g. "Canvas" on Default): moved to UI with its nested
        /// canvases, rather than adding its layer to the HUD camera, which then drew the world objects of that layer
        /// (clouds, terrain near the origin) orthographically into the HUD, under zero alpha so added to the world by
        /// the premultiplied composition, and hiding pieces of the interface (depth test of "Screen Space - Camera"
        /// canvases). Original layers given back on stop.
        /// </summary>
        private void MoveToUiLayer(Canvas canvas)
        {
            int ui = UiLayer;
            if (canvas.gameObject.layer == ui)
                return;
            foreach (var nested in canvas.GetComponentsInChildren<Canvas>(true))
                if (nested.gameObject.layer != ui && !m_layers.ContainsKey(nested.gameObject))
                {
                    m_layers[nested.gameObject] = nested.gameObject.layer;
                    nested.gameObject.layer = ui;
                }
            Plugin.Log.LogInfo($"VrWindow: HUD: canvas \"{canvas.name}\" moved from layer "
                + $"{LayerMask.LayerToName(m_layers[canvas.gameObject])} to layer UI");
        }

        private static int UiLayer => LayerMask.NameToLayer("UI");

        /// <summary>Layer of the captured HUD, to exclude from the cameras that see the world.</summary>
        public static int HudLayerMask => 1 << UiLayer;

        private static bool IsRoot(Canvas canvas)
        {
            var parent = canvas.transform.parent;
            return parent == null || parent.GetComponentInParent<Canvas>(true) == null;
        }

        /// <summary>Gives the canvases back to the screen (Overlay) and destroys camera, texture and mirror.</summary>
        public void Destroy()
        {
            L.Changed -= ShowNoteText;
            m_renderTimer.Dispose();
            foreach (var canvas in m_converted)
            {
                if (canvas == null || canvas.worldCamera != m_camera)
                    continue;
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.worldCamera = null;
            }
            m_converted.Clear();
            foreach (var pair in m_layers)
                if (pair.Key != null)
                    pair.Key.layer = pair.Value;
            m_layers.Clear();
            if (m_camera != null)
                m_camera.targetTexture = null;
            var cursor = m_cursor != null ? m_cursor.GetComponent<RawImage>() : null;
            if (cursor != null && cursor.texture != null)
                Object.Destroy(cursor.texture);  // texture made by CursorSprite, not destroyed with the objects
            Object.Destroy(m_root);
            VrTextures.Free(Texture);
            Texture = null;
        }
    }
}

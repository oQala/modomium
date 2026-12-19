using System;
using UnityEngine;

namespace Modomium.Features.VrWindow
{
    /// <summary>
    /// Eye resolution, followed live: height = the "3D resolution" setting of the game's Graphics menu, capped at the
    /// screen height (native, <c>int.MaxValue</c>, or automatic, 0, never offered on PC: screen height); width = height
    /// × eye aspect ratio. This setting serves nothing else in the VR window: the game applies it to the
    /// <c>UpscaledFrameBuffer</c> of the desktop camera, which is cut. Fallback if unreadable: option <c>EyeWidth</c>.
    /// At least <see cref="MinWidth"/> px wide, at most <see cref="Limit"/> (runtime).
    /// Value read: the one the menu shows (<c>GetCurrentSettingsWithCurrentPresetApplied(includeBackground:
    /// false)</c>, preset included, not the "background" mode of an unfocused window), read again only when the game
    /// applies its settings (fields compared every frame: menu OK, live preview of GraphicsPreview, resolution change),
    /// or when the screen, the aspect ratio or the option changes.
    /// </summary>
    internal sealed class EyeSize
    {
        public const int MinWidth = 640;

        private int m_active = int.MinValue, m_raw, m_preset, m_screenW, m_screenH, m_option;
        private float m_aspect;
        private Vector2Int m_size, m_limit;
        private bool m_warned;

        /// <summary>Last resolution and its reason (dump).</summary>
        public string Text { get; private set; } = "not computed yet";

        /// <summary>Maximum image size of the runtime (swapchain max), (0, 0) if unknown.</summary>
        public Vector2Int Limit
        {
            get => m_limit;
            set
            {
                if (value == m_limit) return;
                m_limit = value;
                m_active = int.MinValue;  // recompute
            }
        }

        /// <summary>Size (px) of each eye's image for eyes of aspect ratio <paramref name="aspect"/>.</summary>
        public Vector2Int For(float aspect)
        {
            if (!Changed(aspect)) return m_size;
            m_size = Compute(Mathf.Max(0.1f, aspect), out string reason);
            string text = $"{m_size.x}×{m_size.y} px ({reason})";
            if (text != Text) Plugin.Log.LogInfo("VrWindow: eye resolution: " + text);
            Text = text;
            return m_size;
        }

        /// <summary>Reads fields only (nothing allocated): true if a recompute is needed.</summary>
        private bool Changed(float aspect)
        {
            var manager = GraphicsSettingsManager.Instance;
            bool ready = manager != null && manager.m_isInitialized;
            int active = ready ? manager.m_activeSettings.m_target3DResolutionVertical : int.MinValue + 1;
            int raw = ready ? manager.m_currentPlayerSettings.m_target3DResolutionVertical : 0;
            int preset = ready ? manager.m_currentPresetID : 0;
            int option = VrWindowConfig.EyeWidth.Value;
            if (active == m_active && raw == m_raw && preset == m_preset && option == m_option && aspect == m_aspect
                && Screen.width == m_screenW && Screen.height == m_screenH)
                return false;
            m_active = active;
            m_raw = raw;
            m_preset = preset;
            m_option = option;
            m_aspect = aspect;
            m_screenW = Screen.width;
            m_screenH = Screen.height;
            return true;
        }

        private Vector2Int Compute(float aspect, out string reason)
        {
            int screen = Mathf.Max(1, Screen.height);
            int? target = Target3D();
            int width, height;
            if (target == null)
            {
                width = VrWindowConfig.EyeWidth.Value;
                height = Mathf.Max(1, Mathf.RoundToInt(width / aspect));
                reason = $"game 3D resolution unreadable: EyeWidth {width} from the cfg";
            }
            else
            {
                int t = target.Value;
                height = t <= 0 || t >= screen ? screen : t;
                width = Mathf.RoundToInt(height * aspect);
                reason = t == int.MaxValue ? $"game 3D resolution native: screen height {screen}"
                    : t <= 0 ? $"game 3D resolution automatic ({t}): screen height {screen}"
                    : t > screen ? $"game 3D resolution {t}, capped at the screen height {screen}"
                    : $"game 3D resolution {t}";
            }
            return Bound(width, height, aspect, ref reason);
        }

        /// <summary>At least <see cref="MinWidth"/> wide, at most <see cref="Limit"/>, aspect ratio kept.</summary>
        private Vector2Int Bound(int width, int height, float aspect, ref string reason)
        {
            if (width < MinWidth)
            {
                width = MinWidth;
                height = Mathf.Max(1, Mathf.RoundToInt(MinWidth / aspect));
                reason += $", raised to {MinWidth} px wide";
            }
            double scale = 1.0;
            if (m_limit.x > 0) scale = Math.Min(scale, m_limit.x / (double)width);
            if (m_limit.y > 0) scale = Math.Min(scale, m_limit.y / (double)height);
            if (scale < 1.0)
            {
                width = Math.Max(1, (int)(width * scale));
                height = Math.Max(1, (int)(height * scale));
                reason += $", capped by the runtime ({m_limit.x}×{m_limit.y} at most)";
            }
            return new Vector2Int(width, height);
        }

        /// <summary>3D resolution chosen in the menu (preset included), null if unreadable.</summary>
        private int? Target3D()
        {
            var manager = GraphicsSettingsManager.Instance;
            if (manager == null || !manager.m_isInitialized)
                return null;
            try
            {
                return manager.GetCurrentSettingsWithCurrentPresetApplied(false, false).m_target3DResolutionVertical;
            }
            catch (Exception e)
            {
                if (!m_warned)
                    Plugin.Log.LogWarning($"VrWindow: game 3D resolution unreadable, EyeWidth from the cfg as fallback: {e.Message}");
                m_warned = true;
                return null;
            }
        }
    }
}

using System.Text;
using UnityEngine;

namespace Modomium.Features.SettingsMenu
{
    /// <summary>Writes an object's hierarchy (names, components) to the log, to study an unknown prefab.</summary>
    internal static class HierarchyDump
    {
        public static void Log(Transform root, int maxDepth = 5)
        {
            var sb = new StringBuilder();
            sb.Append("Hierarchy of ").Append(root.name).AppendLine(":");
            Append(sb, root, 0, maxDepth);
            Plugin.Log.LogInfo(sb.ToString());
        }

        private static void Append(StringBuilder sb, Transform t, int depth, int maxDepth)
        {
            sb.Append(' ', depth * 2).Append(t.name);
            if (!t.gameObject.activeSelf)
                sb.Append(" (inactive)");
            sb.Append(" [");
            var first = true;
            foreach (var c in t.GetComponents<Component>())
            {
                if (c == null || c is Transform)
                    continue;
                if (!first)
                    sb.Append(", ");
                sb.Append(c.GetType().Name);
                first = false;
            }
            sb.Append(']');
            if (t is RectTransform rect)
                sb.Append(" rect=").Append(rect.rect.size.ToString("F0")).Append(" anchors=").Append(rect.anchorMin.ToString("F2"))
                  .Append('-').Append(rect.anchorMax.ToString("F2")).Append(" pivot=").Append(rect.pivot.ToString("F2"))
                  .Append(" pos=").Append(rect.anchoredPosition.ToString("F0"));
            if (t.GetComponent<TMPro.TMP_Text>() is TMPro.TMP_Text text)
                sb.Append(" text=\"").Append(text.text).Append("\" color=").Append(text.color.ToString("F2"))
                  .Append(" size=").Append(text.fontSize);
            sb.AppendLine();
            if (depth >= maxDepth)
                return;
            for (var i = 0; i < t.childCount; i++)
                Append(sb, t.GetChild(i), depth + 1, maxDepth);
        }
    }
}

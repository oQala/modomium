using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Modomium.Ui
{
    /// <summary>Vanilla menu buttons found by what they call, and the mod's clones removed by name.</summary>
    internal static class MenuButtons
    {
        /// <summary>The first button under <paramref name="root"/> (inactive ones too) with a persistent listener (wired
        /// in the prefab) calling <paramref name="method"/>, or null.</summary>
        public static Button FindByPersistentListener(Transform root, string method)
        {
            foreach (var button in root.GetComponentsInChildren<Button>(true))
                for (var i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                    if (button.onClick.GetPersistentMethodName(i) == method)
                        return button;
            return null;
        }

        /// <summary>Destroys every descendant of <paramref name="root"/> named <paramref name="name"/>, inactive ones too
        /// (a hidden menu keeps its clones); at the end of the frame, or at once with <paramref name="immediate"/>.</summary>
        public static void DestroyNamed(Transform root, string name, bool immediate = false)
        {
            var doomed = new List<GameObject>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t != root && t.name == name)
                    doomed.Add(t.gameObject);
            foreach (var go in doomed)
            {
                if (immediate)
                    Object.DestroyImmediate(go);
                else
                    Object.Destroy(go);
            }
        }
    }
}

using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Modomium.Features.SettingsMenu
{
    /// <summary>
    /// On a slider of the Modomium window: while it is dragged (button held), the Settings window and the game menu
    /// behind it become almost transparent, to see the setting's effect on the rendering.
    /// All handlers of a GameObject run: the Slider keeps its own dragging.
    /// </summary>
    internal sealed class SliderPeek : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        private const float PeekAlpha = 0.1f;

        public void OnPointerDown(PointerEventData eventData)
        {
            // Slider of a disabled section (non-interactable CanvasGroup): it does not move, nothing to show.
            var slider = GetComponent<Selectable>();
            if (slider == null || slider.IsInteractable())
                SetAlpha(PeekAlpha);
        }
        public void OnPointerUp(PointerEventData eventData) => SetAlpha(1f);
        private void OnDisable() => SetAlpha(1f);

        private void SetAlpha(float alpha)
        {
            var settings = GetComponentInParent<Settings>();
            if (settings != null)
                GroupOf(settings.gameObject).alpha = alpha;
            if (Menu.instance != null && Menu.instance.m_root != null)
                GroupOf(Menu.instance.m_root.gameObject).alpha = alpha;
        }

        private static CanvasGroup GroupOf(GameObject go)
            => go.GetComponent<CanvasGroup>() ?? go.AddComponent<CanvasGroup>();
    }
}

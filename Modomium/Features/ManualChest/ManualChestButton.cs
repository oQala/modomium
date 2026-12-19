using Modomium.I18n;
using Modomium.Ui;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Modomium.Features.ManualChest
{
    /// <summary>
    /// The vanilla "Place stacks" button of the chest panel (<c>InventoryGui.m_stackAllButton</c>, listener
    /// <c>OnStackAll</c> added in <c>Awake</c>) becomes the switch of the open chest's manual flag, with its own label
    /// and tooltip. Its original action moves to holding E (<see cref="ManualChestHoldPatch"/>).
    /// <see cref="Unload"/> restores label, listener and tooltip.
    /// </summary>
    internal static class ManualChestButton
    {
        private const string MarkerName = "ModomiumManualChestMarker";
        private static readonly Color ManualColor = new Color(0.6f, 0.6f, 0.6f);

        private static Button s_button;
        private static TMP_Text s_label;
        private static Color s_originalColor;
        private static bool s_manual;
        private static UITooltip s_tooltip;
        private static bool s_tooltipAdded;
        private static string s_tooltipOriginalText;
        private static string s_tooltipOriginalTopic;

        private static bool Installed => s_button != null;

        /// <summary>Hot reload: InventoryGui's <c>Awake</c> has already run, the button is in the scene.</summary>
        public static void Install()
        {
            if (InventoryGui.instance != null) Attach(InventoryGui.instance);
        }

        internal static void Unload() => Detach();

        /// <summary>Matches the button to the setting and the open chest: call it whenever the chest changes.</summary>
        public static void Refresh(InventoryGui gui)
        {
            if (!ManualChestConfig.Enabled.Value) { Detach(); return; }
            if (!Installed) Attach(gui);
            if (!Installed) return;
            s_manual = ManualChest.IsManual(gui.m_currentContainer);
            ShowTexts();
        }

        /// <summary>Label and tooltip in the current language: on every refresh and when the language changes.</summary>
        private static void ShowTexts()
        {
            if (!Installed) return;
            // i18n: on the chest panel button, which is narrow; "no" means the chest is manual
            s_label.text = s_manual ? L.T("Auto chest: no") : L.T("Auto chest: yes");
            s_label.color = s_manual ? ManualColor : s_originalColor;
            if (s_tooltip == null) return;
            s_tooltip.m_topic = L.T("Automatic chest");
            // i18n: tooltip of the same button; "Yes" and "No" refer to "Auto chest: yes / no"
            s_tooltip.m_text = L.T("Yes: quick stash, crafting and fuel from chests can use it.\n"
                + "No (manual chest): ignored by all of these.\n\n"
                + "Hold E with the chest open to place stacks without closing it.");
        }

        private static void Attach(InventoryGui gui)
        {
            if (Installed || !ManualChestConfig.Enabled.Value || gui.m_stackAllButton == null) return;
            var button = gui.m_stackAllButton;
            var label = button.GetComponentInChildren<TMP_Text>(true);
            if (label == null)
            {
                Plugin.Log.LogWarning("ManualChest: no TMP_Text in the \"Place stacks\" button, button left vanilla");
                return;
            }
            bool residue = button.transform.Find(MarkerName) != null;
            if (residue) Plugin.Log.LogWarning("ManualChest: button left modified by a previous version, vanilla label assumed");
            s_button = button;
            s_label = label;
            s_originalColor = label.color;
            if (!residue) new GameObject(MarkerName).transform.SetParent(button.transform, false);
            // UIInputHint runs ReLocalizeVisible on the inventory each time it opens: without this, the Localization
            // cache would put "$inventory_stackall" back over our label.
            Localization.instance.RemoveTextFromCache(label);
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(OnClick);
            ClonedControls.RebindClickSound(button);
            AttachTooltip(gui);
            s_manual = ManualChest.IsManual(gui.m_currentContainer);
            ShowTexts();
            L.Changed += ShowTexts;
        }

        private static void AttachTooltip(InventoryGui gui)
        {
            s_tooltip = s_button.GetComponent<UITooltip>();
            s_tooltipAdded = s_tooltip == null;
            if (s_tooltipAdded)
            {
                UITooltip model = gui.m_craftButton != null ? gui.m_craftButton.GetComponent<UITooltip>() : null;
                if (model == null) return;
                s_tooltip = s_button.gameObject.AddComponent<UITooltip>();
                s_tooltip.m_tooltipPrefab = model.m_tooltipPrefab;
            }
            s_tooltipOriginalText = s_tooltip.m_text;
            s_tooltipOriginalTopic = s_tooltip.m_topic;
        }

        private static void Detach()
        {
            if (!Installed) return;
            L.Changed -= ShowTexts;
            s_button.onClick.RemoveAllListeners();
            InventoryGui gui = InventoryGui.instance;
            if (gui != null) s_button.onClick.AddListener(gui.OnStackAll);
            ClonedControls.RebindClickSound(s_button);
            s_label.text = "$inventory_stackall";
            Localization.instance.Localize(s_label.transform); // puts the vanilla label back in the cache
            s_label.color = s_originalColor;
            Transform marker = s_button.transform.Find(MarkerName);
            if (marker != null) Object.Destroy(marker.gameObject);
            DetachTooltip();
            s_button = null;
            s_label = null;
        }

        private static void DetachTooltip()
        {
            if (s_tooltip == null) return;
            if (s_tooltipAdded) Object.Destroy(s_tooltip);
            else
            {
                s_tooltip.m_text = s_tooltipOriginalText;
                s_tooltip.m_topic = s_tooltipOriginalTopic;
            }
            s_tooltip = null;
        }

        private static void OnClick()
        {
            InventoryGui gui = InventoryGui.instance;
            if (gui == null || gui.m_currentContainer == null) return;
            ManualChest.SetManual(gui.m_currentContainer, !ManualChest.IsManual(gui.m_currentContainer));
            Refresh(gui);
        }
    }
}

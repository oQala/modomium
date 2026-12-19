using System.Collections.Generic;
using HarmonyLib;
using Modomium.I18n;
using UnityEngine;

namespace Modomium.Features.SkillTooltip
{
    /// <summary>
    /// Skills window: <c>SkillsDialog.Setup(Player)</c> sets again, at each opening and line by line
    /// (<c>m_elements[j]</c> ↔ <c>GetSkillList()[j]</c>), the <c>UITooltip</c> with the vanilla description. The postfix
    /// adds under that description the effect in numbers at the current level (status effect bonuses included, as the
    /// game does) and at level 100, and replaces the "bare text" prefab of these lines with the framed one of item
    /// tooltips (skill name as title). Idempotent: the game rewrites the vanilla text before each pass, which also
    /// picks up a language change.
    /// </summary>
    [HarmonyPatch(typeof(SkillsDialog), "Setup", new System.Type[] { typeof(Player) })]
    internal static class SkillTooltipPatch
    {
        private const string DimColor = "#9A9A9A";

        private static void Postfix(SkillsDialog __instance, Player player)
        {
            if (!SkillTooltipConfig.Enabled.Value)
                return;
            Skills skills = player.GetSkills();
            List<Skills.Skill> list = skills.GetSkillList();
            GameObject framed = ItemTooltipPrefab();
            for (int j = 0; j < list.Count && j < __instance.m_elements.Count; j++)
            {
                UITooltip tooltip = __instance.m_elements[j].GetComponentInChildren<UITooltip>();
                if (tooltip == null)
                    continue;
                Skills.SkillType type = list[j].m_info.m_skill;
                if (framed != null)
                {
                    tooltip.m_tooltipPrefab = framed;
                    tooltip.m_topic = "$skill_" + type.ToString().ToLower();
                }
                string extra = Describe(type, skills.GetSkillLevel(type));
                if (extra != null)
                    tooltip.m_text += extra;
            }
        }

        /// <summary>Framed prefab of item tooltips (the one of inventory slots), or null outside a game.</summary>
        private static GameObject ItemTooltipPrefab()
        {
            InventoryGui gui = InventoryGui.instance;
            if (gui == null || gui.m_playerGrid == null || gui.m_playerGrid.m_elementPrefab == null)
                return null;
            UITooltip model = gui.m_playerGrid.m_elementPrefab.GetComponentInChildren<UITooltip>();
            return model != null ? model.m_tooltipPrefab : null;
        }

        /// <summary>"Level N: …" block (values in orange) then "Level 100: …" in grey, or null if unknown.</summary>
        private static string Describe(Skills.SkillType type, float level)
        {
            string now = SkillEffects.Describe(type, Mathf.Clamp01(level / 100f), "orange");
            if (now == null)
                return null;
            // i18n: skill tooltip, under the game's description: {0} is a skill level (such as 25 or 100), {1} the effect
            // of the skill at that level (such as "−25% stamina while running, +6% speed")
            string text = "\n\n" + L.T("Level {0}: {1}", (int)level, now);
            if (level < 100f)
                text += $"\n<color={DimColor}>" + L.T("Level {0}: {1}", 100, SkillEffects.Describe(type, 1f, null)) + "</color>";
            return text;
        }
    }
}

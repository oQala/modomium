using Modomium.I18n;
using UnityEngine;

namespace Modomium.Features.SkillTooltip
{
    /// <summary>
    /// Effect of a skill in numbers for a factor f = level/100 (game formulas of 1.0.15: Player.CheckRun /
    /// GetRunSpeedFactor, Character.Jump, Player.OnSwimming / OnSneaking / UpdateStealth / GetDodgeStaminaUse,
    /// ItemData.GetBlockPower, Skills.GetRandomSkillRange, Attack.GetAttackStamina, ItemData.GetDrawStaminaDrain /
    /// GetWeaponLoadingTime, Humanoid.GetAttackDrawPercentage, FishingFloat.FixedUpdate, CookingStation.OnAddItem,
    /// Pickable.Interact, InventoryGui.UpdateRecipe / DoCrafting, Player.GetPlaceStamina / GetPlaceDurability,
    /// Sadle.UpdateStamina, Character.GetRunSpeedFactor). Constants marked "prefab" are the default values, an item or
    /// a plant may differ.
    /// </summary>
    internal static class SkillEffects
    {
        /// <summary>Text of a line, values coloured with <paramref name="valueColor"/> (null: no tag).</summary>
        public static string Describe(Skills.SkillType type, float f, string valueColor)
        {
            var w = new Writer(valueColor);
            switch (type)
            {
                case Skills.SkillType.Run:
                    // i18n: skill tooltip (Run). {0} and {1} are signed percentages such as "−25%" and "+12%"
                    return L.T("{0} stamina while running, {1} speed", w.Pct(-0.5f * f), w.Pct(0.25f * f));
                case Skills.SkillType.Jump:
                    // i18n: skill tooltip (Jump). {0} is a signed percentage such as "+20%"
                    return L.T("{0} jump force", w.Pct(0.4f * f));
                case Skills.SkillType.Swim:
                    // i18n: skill tooltip (Swim). {0} is a signed percentage such as "−30%"
                    return L.T("{0} stamina while swimming", w.Pct(Mathf.Lerp(5f, 2f, f) / 5f - 1f));
                case Skills.SkillType.Sneak:
                    return Sneak(w, f);
                case Skills.SkillType.Blocking:
                    // i18n: skill tooltip (Blocking). {0} is a signed percentage such as "+25%"
                    return L.T("{0} block power", w.Pct(0.5f * f));
                case Skills.SkillType.Dodge:
                    // i18n: skill tooltip (Dodge). {0} is a signed percentage such as "−25%"
                    return L.T("{0} stamina while dodging", w.Pct(-0.5f * f));
                case Skills.SkillType.Fishing:
                    // i18n: skill tooltip (Fishing). {0} is a signed percentage such as "−40%", {1} a reeling speed
                    // factor such as "×1.5"
                    return L.T("{0} stamina (taut line and pulling), reeling speed {1}",
                        w.Pct(-0.8f * f), w.Mul(Mathf.Lerp(1f, 2f, f)));
                case Skills.SkillType.Cooking:
                    // i18n: skill tooltip (Cooking). {0} is a percentage such as "12%"
                    return L.T("{0} chance of an extra dish", w.Pct(BonusChance() * f, signed: false));
                case Skills.SkillType.Farming:
                    // i18n: skill tooltip (Farming). {0} is a percentage such as "12%"
                    return L.T("{0} chance of an extra harvest, wider harvest radius", w.Pct(0.25f * f, signed: false));
                case Skills.SkillType.Crafting:
                    return Crafting(w, f);
                case Skills.SkillType.Ride:
                    // i18n: skill tooltip (Ride). {0} and {1} are signed percentages such as "−25%" and "+12%"
                    return L.T("{0} mount stamina, {1} speed", w.Pct(-0.5f * f), w.Pct(0.25f * f));
                default:
                    return IsWeapon(type) ? Weapon(w, type, f) : null;
            }
        }

        private static bool IsWeapon(Skills.SkillType type) => type >= Skills.SkillType.Swords && type <= Skills.SkillType.Crossbows;

        private static string Sneak(Writer w, float f)
        {
            float stamina = Mathf.Lerp(1f, 0.25f, Mathf.Pow(f, 0.5f)) - 1f;
            float dark = Mathf.Lerp(0.5f, 0.2f, f);
            float light = Mathf.Lerp(1f, 0.6f, f);
            // i18n: skill tooltip (Sneak). {0} is a signed percentage such as "−50%"; {1} and {2} are factors such as
            // "×0.35" applied to how easily enemies notice you
            return L.T("{0} stamina while crouching, detection at {1} in the dark / {2} in the light",
                w.Pct(stamina), w.Mul(dark), w.Mul(light));
        }

        private static string Crafting(Writer w, float f)
        {
            InventoryGui gui = InventoryGui.instance;
            float duration = gui != null ? gui.m_craftDurationSkillMaxDecrease : 0.6f;
            // i18n: skill tooltip (Crafting). {0} and {2} are signed percentages such as "−30%", {1} a percentage such
            // as "12%"
            return L.T("{0} crafting time, {1} chance of an extra stackable item, {2} stamina and tool wear when building",
                w.Pct(-duration * f), w.Pct(BonusChance() * f, signed: false), w.Pct(-0.5f * f));
        }

        private static string Weapon(Writer w, Skills.SkillType type, float f)
        {
            float mid = Mathf.Lerp(0.4f, 1f, f);
            string min = w.Pct(Mathf.Clamp01(mid - 0.15f), signed: false);
            string max = w.Pct(Mathf.Clamp01(mid + 0.15f), signed: false);
            string cost = w.Pct(-0.33f * f);
            if (type == Skills.SkillType.Bows)
                // i18n: skill tooltip (Bows). {0} to {1}: range of damage dealt, such as "25%" to "55%" of the weapon's;
                // {2}, {3}, {4}: signed percentages such as "−10%"
                return L.T("damage from {0} to {1}, {2} attack cost, {3} stamina and {4} time when drawing",
                    min, max, cost, w.Pct(-0.33f * f), w.Pct(-0.8f * f));
            if (type == Skills.SkillType.Crossbows)
                // i18n: skill tooltip (Crossbows). {0} to {1}: range of damage dealt, such as "25%" to "55%" of the
                // weapon's; {2}, {3}: signed percentages such as "−10%"
                return L.T("damage from {0} to {1}, {2} attack cost, {3} reload time", min, max, cost, w.Pct(-0.5f * f));
            // i18n: skill tooltip (weapon skills). {0} to {1}: range of damage dealt, such as "25%" to "55%" of the
            // weapon's; {2}: signed percentage such as "−10%"
            return L.T("damage from {0} to {1}, {2} attack cost", min, max, cost);
        }

        private static float BonusChance()
        {
            InventoryGui gui = InventoryGui.instance;
            return gui != null ? gui.m_craftBonusChance : 0.25f;
        }

        /// <summary>Formats the values ("−18%", "×1.5" in English) and colours them if a colour is given.</summary>
        private sealed class Writer
        {
            private readonly string m_color;

            public Writer(string color) => m_color = color;

            public string Pct(float ratio, bool signed = true)
            {
                int pct = Mathf.RoundToInt(ratio * 100f);
                string sign = !signed ? "" : pct < 0 ? "−" : "+";
                // i18n: a percentage in a skill tooltip; {0} is a whole number with its sign, such as "−18" or "+25".
                // Write the percent sign as your language does ("{0} %" in French, "%{0}" in Turkish)
                return Wrap(L.T("{0}%", sign + Mathf.Abs(pct)));
            }

            public string Mul(float factor) => Wrap("×" + factor.ToString("0.##", L.Numbers));

            private string Wrap(string value) => m_color == null ? value : $"<color={m_color}>{value}</color>";
        }
    }
}

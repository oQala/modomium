using System.Collections.Generic;

namespace Modomium.Food
{
    internal enum FoodStat { Health, Stamina, Eitr }

    /// <summary>
    /// Food profile of an item: total score and main stats. A raw dish is rated at the value of its cooked version.
    /// Same rule as the game's inventory badge (InventoryGrid): a stat dominates alone if the others are below half of
    /// it; otherwise the dish is mixed.
    /// </summary>
    internal readonly struct FoodProfile
    {
        private const float DominanceRatio = 0.5f;

        public readonly IReadOnlyList<FoodStat> Dominant;
        /// <summary>Health + stamina + eitr. Zero for anything that is not food.</summary>
        public readonly float Score;

        public bool IsFood => Score > 0f;
        public bool IsMixed => Dominant.Count > 1;

        /// <summary>Group rank for sorting: health, stamina, eitr, mixed dishes, then the rest.</summary>
        public int GroupRank => !IsFood ? 4 : IsMixed ? 3 : (int)Dominant[0];

        private FoodProfile(IReadOnlyList<FoodStat> dominant, float score)
        {
            Dominant = dominant;
            Score = score;
        }

        public static FoodProfile Of(ItemDrop.ItemData.SharedData shared)
        {
            shared = CookedFood.Resolve(shared);
            if (shared == null || shared.m_itemType != ItemDrop.ItemData.ItemType.Consumable)
                return new FoodProfile(new FoodStat[0], 0f);

            var values = new[] { shared.m_food, shared.m_foodStamina, shared.m_foodEitr };
            var score = values[0] + values[1] + values[2];
            if (score <= 0f)
                return new FoodProfile(new FoodStat[0], 0f);

            var max = System.Math.Max(values[0], System.Math.Max(values[1], values[2]));
            var dominant = new List<FoodStat>(3);
            for (int i = 0; i < values.Length; i++)
            {
                if (values[i] >= max * DominanceRatio)
                    dominant.Add((FoodStat)i);
            }
            return new FoodProfile(dominant, score);
        }
    }
}

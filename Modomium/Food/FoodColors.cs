namespace Modomium.Food
{
    /// <summary>Hex colors of the stats, those of the game's item tooltip (ItemDrop.ItemData.GetTooltip).</summary>
    internal static class FoodColors
    {
        public static string Hex(FoodStat stat)
        {
            switch (stat)
            {
                case FoodStat.Health: return "#ff8080";
                case FoodStat.Stamina: return "#ffff80";
                default: return "#9090ff";
            }
        }
    }
}

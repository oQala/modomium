using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using Modomium.Features.SettingsMenu;

namespace Modomium.Features.FoodRecipeSort
{
    /// <summary>Settings of the recipe sort at cooking stations.</summary>
    internal static class FoodRecipeSortConfig
    {
        public static ConfigEntry<bool> Enabled { get; private set; }
        public static ConfigEntry<bool> CraftableFirst { get; private set; }
        public static ConfigEntry<bool> GroupByStat { get; private set; }
        public static ConfigEntry<bool> LogSortOrder { get; private set; }
        private static ConfigEntry<string> s_stations;

        /// <summary>Names (m_name) of the stations whose recipe list is sorted.</summary>
        public static HashSet<string> Stations { get; private set; }

        public static void Bind(ConfigFile config)
        {
            const string section = "FoodRecipeSort";
            Enabled = config.Bind(section, "Enabled", true,
                new ConfigDescription("Sorts the recipes of cooking stations by food value (health + stamina + Eitr), highest first. " +
                    "A raw dish counts for the value of its cooked version.",
                    null, new SettingLabel("Enabled")));
            CraftableFirst = config.Bind(section, "CraftableFirst", true,
                new ConfigDescription("Keeps the recipes you can craft at the top of the list (as the base game does) before the other criteria.",
                    null, new SettingLabel("Craftable first")));
            GroupByStat = config.Bind(section, "GroupByStat", true,
                new ConfigDescription("Groups first by main stat (health, stamina, Eitr, then mixed dishes), then sorts by food value.",
                    null, new SettingLabel("Group by main stat")));
            s_stations = config.Bind(section, "Stations", "$piece_cauldron,$piece_preptable",
                "Stations concerned (internal names separated by commas): cauldron, food preparation table.");
            LogSortOrder = config.Bind(section, "LogSortOrder", false,
                "Write the sorted list (score, craftable, stats, name) to the BepInEx log each time a station is opened. For debugging.");

            s_stations.SettingChanged += (_, _) => ParseStations();
            ParseStations();
        }

        private static void ParseStations()
        {
            Stations = s_stations.Value.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToHashSet(StringComparer.Ordinal);
        }
    }
}

using System;
using System.Collections.Generic;

namespace BeaverTown
{
    /// <summary>What is stored in save.json (version 15). No Unity code here, so it can be tested outside Unity.</summary>
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 15;

        /// <summary>The version that was read from the file (1 = old save without beavers and trips, 2 = without acorns, nuts and the dam, 3 = without builders, 4 = without xp and orders, 5 = without apples, mushrooms, carrots and the Log Dam, 6 = with two different dams, 7 = without building tasks, 8 = with orders that are not from animals, 9 = without the game clock and the check sum, 10 = with one order slot for each animal and no daily order, 11 = with the daily order in a fourth slot, 12 = with acorns and nuts apart, without clay, flint, plots and quests, 13 = without the building time of the Great Lodge chambers, 14 = without the Forester's Nursery).</summary>
        public int version = CurrentVersion;
        /// <summary>Amount of wood.</summary>
        public double wood;
        /// <summary>When the game was saved: UTC time in seconds since 1970-01-01.</summary>
        public long lastSavedUtc;
        /// <summary>Nuts (from version 13; in older saves the acorns and the nuts together).</summary>
        public double nuts;
        /// <summary>Clay and flint (version 13).</summary>
        public double clay;
        public double flint;
        /// <summary>The building plots and the finished quests (version 13).</summary>
        public List<PlotData> plots = new List<PlotData>();
        public List<string> questsDone = new List<string>();
        /// <summary>When the building of each chamber of the Great Lodge started (version 14; an older save has every open chamber built).</summary>
        public List<LodgeBuildData> lodgeBuilds = new List<LodgeBuildData>();
        /// <summary>The Forester's Nursery (version 15). Null in an older save: not built.</summary>
        public ForesterData forester;
        /// <summary>The bridges (version 7; older saves had two dams, which become these).</summary>
        public List<BridgeData> bridges = new List<BridgeData>();
        /// <summary>Experience points (version 5).</summary>
        public double xp;
        /// <summary>The order board (version 5). Empty = new orders are drawn at the start.</summary>
        public List<OrderSlot> orders = new List<OrderSlot>();
        /// <summary>Only read from version 11 (the fourth slot); and the UTC day of the last daily order.</summary>
        public OrderSlot daily;
        public long dailyDay;
        /// <summary>Apples, mushrooms, carrots (version 6).</summary>
        public double apples;
        public double mushrooms;
        public double carrots;

        /// <summary>Unlocked resource sources (optional in the file, older saves do not have it).</summary>
        public List<string> sources = new List<string>();

        /// <summary>The game clock (version 10; see TrustedClock). Null in an older save.</summary>
        public ClockState clock;

        public int nextTripId = 1;
        /// <summary>Null for an old version 1 save (the game then creates the starting beavers).</summary>
        public List<Beaver> beavers;
        public List<Trip> trips = new List<Trip>();
    }
}

using System;
using BeaverTown;
using System.Collections.Generic;

namespace Old5
{
    /// <summary>What is stored in save.json (version 5). No Unity code here, so it can be tested outside Unity.</summary>
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 5;

        /// <summary>The version that was read from the file (1 = old save without beavers and trips, 2 = without acorns, nuts and the dam, 3 = without builders, 4 = without xp and orders).</summary>
        public int version = CurrentVersion;
        /// <summary>Amount of wood.</summary>
        public double wood;
        /// <summary>When the game was saved: UTC time in seconds since 1970-01-01.</summary>
        public long lastSavedUtc;
        /// <summary>Acorns and nuts (version 3).</summary>
        public double acorns;
        public double nuts;
        /// <summary>The Twig Dam (version 3). A new DamData means NotBuilt.</summary>
        public DamData dam = new DamData();
        /// <summary>Experience points (version 5).</summary>
        public double xp;
        /// <summary>True after the one-time xp for building the dam was given.</summary>
        public bool damXpGranted;
        /// <summary>The order board (version 5). Empty = new orders are drawn at the start.</summary>
        public List<OrderSlot> orders = new List<OrderSlot>();
        public int nextTripId = 1;
        /// <summary>Null for an old version 1 save (the game then creates the starting beavers).</summary>
        public List<Beaver> beavers;
        public List<Trip> trips = new List<Trip>();
    }
}

using System;
using BeaverTown;
using System.Collections.Generic;

namespace Old
{
    /// <summary>What is stored in save.json (version 6). No Unity code here, so it can be tested outside Unity.</summary>
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 6;

        /// <summary>The version that was read from the file (1 = old save without beavers and trips, 2 = without acorns, nuts and the dam, 3 = without builders, 4 = without xp and orders, 5 = without apples, mushrooms, carrots and the Log Dam).</summary>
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
        /// <summary>Apples, mushrooms, carrots and the Log Dam (version 6).</summary>
        public double apples;
        public double mushrooms;
        public double carrots;
        public DamData logDam = new DamData();
        /// <summary>True after the one-time xp for building the Log Dam was given.</summary>
        public bool logDamXpGranted;

        /// <summary>The state of the dam with this id (DamIds). "dam" is the Twig Dam (its old name in the file).</summary>
        public DamData GetDam(string id)
        {
            return id == DamIds.Log ? logDam : dam;
        }

        /// <summary>Unlocked resource sources (optional in the file, older saves do not have it).</summary>
        public List<string> sources = new List<string>();

        public int nextTripId = 1;
        /// <summary>Null for an old version 1 save (the game then creates the starting beavers).</summary>
        public List<Beaver> beavers;
        public List<Trip> trips = new List<Trip>();
    }
}

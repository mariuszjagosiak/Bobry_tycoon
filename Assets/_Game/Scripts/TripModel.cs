using System;
using System.Collections.Generic;

namespace BeaverTown
{
    /// <summary>One beaver. No Unity code, so it can be tested outside Unity.</summary>
    [Serializable]
    public class Beaver
    {
        public int id;
        /// <summary>How much wood this beaver carries on one trip.</summary>
        public double capacity;
        /// <summary>How strongly this beaver builds (a basic beaver 1.0). Better beavers can have more later.</summary>
        public double buildPower = 1.0;
        /// <summary>True while the beaver is away on a trip (not saved: it is worked out from the trips).</summary>
        public bool onTrip;
        /// <summary>True while the beaver builds something (not saved: it is worked out from the dam).</summary>
        public bool onBuild;

        /// <summary>A beaver is free only if it is neither on a trip nor building. One beaver, one task.</summary>
        public bool IsFree => !onTrip && !onBuild;    }

    /// <summary>One trip to the forest. The return time is an absolute UTC time, so it also runs while the game is off.</summary>
    [Serializable]
    public class Trip
    {
        public int id;
        public List<int> beaverIds = new List<int>();
        /// <summary>UTC seconds since 1970 when the trip started.</summary>
        public long startUtc;
        /// <summary>UTC seconds since 1970 when the beavers come back.</summary>
        public long endUtc;
        /// <summary>What comes back (the sum of the capacities of the beavers, times share).</summary>
        public double load;
        /// <summary>What the beavers fetch.</summary>
        public ResourceType resource = ResourceType.Wood;
        /// <summary>How much of its capacity each beaver carries of it (wood: 1).</summary>
        public double share = 1.0;
        /// <summary>True after the trip was boosted (one boost per trip).</summary>
        public bool boosted;
        /// <summary>The beavers are back (the return was announced). Not saved.</summary>
        [NonSerialized] public bool home;
    }
}

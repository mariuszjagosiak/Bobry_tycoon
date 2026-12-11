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
        /// <summary>True while the beaver is away on a trip (not saved: it is worked out from the trips).</summary>
        public bool onTrip;
    }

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
        /// <summary>Wood that comes back (the sum of the capacities of the beavers).</summary>
        public double load;
        /// <summary>True after the trip was boosted (one boost per trip).</summary>
        public bool boosted;
    }
}

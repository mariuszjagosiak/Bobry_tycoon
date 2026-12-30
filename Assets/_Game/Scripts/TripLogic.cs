using System;
using System.Collections.Generic;

namespace BeaverTown
{
    /// <summary>What TripLogic.Deliver did.</summary>
    public struct TripDelivery
    {
        public List<Trip> Arrived;
        public double Stored;
        /// <summary>The stored amounts by ResourceType.</summary>
        public double[] StoredBy;
        /// <summary>Something changed (save it).</summary>
        public bool Changed;
    }

    /// <summary>
    /// All rules for beavers and trips (no Unity code, testable outside Unity):
    /// sending a trip, remaining time, finishing trips and the boost.
    /// Times are UTC seconds since 1970 (double for "now", so the time can count smoothly).
    /// </summary>
    public class TripLogic
    {
        public readonly List<Beaver> Beavers = new List<Beaver>();
        public readonly List<Trip> Trips = new List<Trip>();
        public int NextTripId = 1;

        public static TripLogic CreateNew(int beaverCount, double capacity, double buildPower = 1.0)
        {
            var logic = new TripLogic();
            for (int i = 1; i <= Math.Max(0, beaverCount); i++)
                logic.Beavers.Add(new Beaver { id = i, capacity = capacity, buildPower = buildPower });
            return logic;
        }

        /// <summary>
        /// Builds the logic from a save. A save without beavers (version 1) gets startBeavers new beavers
        /// and no trips. Broken data (unknown beaver ids, beavers in two trips) is repaired.
        /// </summary>
        public static TripLogic FromSave(SaveData data, int startBeavers, double capacity, double buildPower = 1.0)
        {
            if (data == null || data.beavers == null || data.beavers.Count == 0) return CreateNew(startBeavers, capacity, buildPower);

            var logic = new TripLogic();
            foreach (Beaver b in data.beavers)
                logic.Beavers.Add(new Beaver { id = b.id, capacity = b.capacity, buildPower = b.buildPower > 0.0 ? b.buildPower : buildPower });

            int maxId = 0;
            if (data.trips != null)
            {
                foreach (Trip t in data.trips)
                {
                    logic.Trips.Add(new Trip
                    {
                        id = t.id,
                        beaverIds = new List<int>(t.beaverIds),
                        startUtc = t.startUtc,
                        endUtc = t.endUtc,
                        load = t.load,
                        resource = t.resource,
                        share = t.share,
                        boosted = t.boosted
                    });
                    maxId = Math.Max(maxId, t.id);
                }
            }
            logic.NextTripId = Math.Max(Math.Max(data.nextTripId, maxId + 1), 1);
            logic.RebuildState();
            return logic;
        }

        public SaveData ToSave(double wood, long lastSavedUtc)
        {
            var data = new SaveData { wood = wood, lastSavedUtc = lastSavedUtc, nextTripId = NextTripId };
            data.beavers = new List<Beaver>();
            foreach (Beaver b in Beavers) data.beavers.Add(new Beaver { id = b.id, capacity = b.capacity, buildPower = b.buildPower });
            data.trips = new List<Trip>();
            foreach (Trip t in Trips)
            {
                data.trips.Add(new Trip
                {
                    id = t.id,
                    beaverIds = new List<int>(t.beaverIds),
                    startUtc = t.startUtc,
                    endUtc = t.endUtc,
                    load = t.load,
                    resource = t.resource,
                    share = t.share,
                    boosted = t.boosted
                });
            }
            return data;
        }

        /// <summary>Works out which beavers are on a trip and repairs broken data.</summary>
        public void RebuildState()
        {
            // Remove beavers with a duplicate id (the first one stays).
            var seen = new HashSet<int>();
            var unique = new List<Beaver>();
            foreach (Beaver b in Beavers)
            {
                if (seen.Add(b.id)) unique.Add(b);
            }
            Beavers.Clear();
            Beavers.AddRange(unique);
            foreach (Beaver b in Beavers) { b.onTrip = false; b.onBuild = false; }

            var usedTripIds = new HashSet<int>();
            for (int i = 0; i < Trips.Count; i++)
            {
                Trip trip = Trips[i];

                // Keep only beavers that exist and are not already on an earlier trip.
                var kept = new List<int>();
                foreach (int beaverId in trip.beaverIds)
                {
                    Beaver beaver = FindBeaver(beaverId);
                    if (beaver == null || beaver.onTrip || kept.Contains(beaverId)) continue;
                    beaver.onTrip = true;
                    kept.Add(beaverId);
                }
                trip.beaverIds = kept;

                if (kept.Count == 0)
                {
                    Trips.RemoveAt(i);
                    i--;
                    continue;
                }
                if (!usedTripIds.Add(trip.id)) trip.id = NextTripId++;
                if (trip.id >= NextTripId) NextTripId = trip.id + 1;
            }
        }

        /// <summary>The build power of the first count free beavers (the ones a construction would take).</summary>
        public double PreviewBuildPower(int count)
        {
            double power = 0.0;
            int taken = 0;
            foreach (Beaver b in Beavers)
            {
                if (!b.IsFree) continue;
                if (taken >= count) break;
                power += b.buildPower;
                taken++;
            }
            return power;
        }

        /// <summary>Takes the first count free beavers for a construction (they are busy until ReleaseBuilders).</summary>
        public List<int> TakeBuilders(int count)
        {
            var ids = new List<int>();
            foreach (Beaver b in Beavers)
            {
                if (ids.Count >= count) break;
                if (!b.IsFree) continue;
                b.onBuild = true;
                ids.Add(b.id);
            }
            return ids;
        }

        /// <summary>The builders are free again.</summary>
        public void ReleaseBuilders(List<int> ids)
        {
            if (ids == null) return;
            foreach (int id in ids)
            {
                Beaver b = FindBeaver(id);
                if (b != null) b.onBuild = false;
            }
        }

        public Beaver FindBeaver(int id)
        {
            foreach (Beaver b in Beavers)
            {
                if (b.id == id) return b;
            }
            return null;
        }

        public int FreeCount
        {
            get
            {
                int free = 0;
                foreach (Beaver b in Beavers)
                {
                    if (b.IsFree) free++;
                }
                return free;
            }
        }

        /// <summary>The load of a trip with this many beavers (the first free ones are taken).</summary>
        public double PreviewLoad(int count)
        {
            double load = 0.0;
            int taken = 0;
            foreach (Beaver b in Beavers)
            {
                if (!b.IsFree) continue;
                if (taken >= count) break;
                load += b.capacity;
                taken++;
            }
            return load;
        }

        /// <summary>
        /// Starts a trip with count free beavers (at least 1, at most the free ones and maxBeavers; 0 = no limit).
        /// freeSlots = free task slots (0 = error "No free task slot"). On an error nothing changes.
        /// </summary>
        public bool TrySend(int count, long nowUtc, long durationSeconds, out Trip trip, out string error,
                            int maxBeavers = 0, int freeSlots = int.MaxValue,
                            ResourceType resource = ResourceType.Wood, double share = 1.0)
        {
            trip = null;
            error = null;

            if (durationSeconds <= 0) { error = "the trip time must be above 0"; return false; }
            if (freeSlots < 1) { error = "No free task slot"; return false; }
            if (count < 1) { error = "send at least 1 beaver"; return false; }
            if (maxBeavers > 0 && count > maxBeavers) { error = "max " + maxBeavers + " beavers"; return false; }
            int free = FreeCount;
            if (free < 1) { error = "all beavers are busy"; return false; }
            if (count > free) { error = "only " + free + " beavers are free"; return false; }

            if (!(share > 0.0)) share = 1.0;
            var newTrip = new Trip { id = NextTripId++, startUtc = nowUtc, endUtc = nowUtc + durationSeconds, resource = resource, share = share };
            foreach (Beaver b in Beavers)
            {
                if (!b.IsFree) continue;
                if (newTrip.beaverIds.Count >= count) break;
                b.onTrip = true;
                newTrip.beaverIds.Add(b.id);
                newTrip.load += b.capacity * share;
            }

            Trips.Add(newTrip);
            trip = newTrip;
            return true;
        }

        /// <summary>
        /// Seconds left. Never below 0 and never above maxDurationSeconds (in case the clock was set back).
        /// </summary>
        public static double RemainingSeconds(Trip trip, double nowUtc, double maxDurationSeconds)
        {
            double remaining = trip.endUtc - nowUtc;
            if (remaining < 0.0) remaining = 0.0;
            if (remaining > maxDurationSeconds) remaining = maxDurationSeconds;
            return remaining;
        }

        /// <summary>
        /// If the clock was set back, a trip could end far in the future. Such trips get the longest
        /// allowed time from now instead. Returns true if something was changed.
        /// </summary>
        public bool NormalizeClock(double nowUtc, double maxDurationSeconds)
        {
            bool changed = false;
            foreach (Trip trip in Trips)
            {
                if (trip.endUtc - nowUtc > maxDurationSeconds)
                {
                    trip.endUtc = (long)Math.Ceiling(nowUtc + maxDurationSeconds);
                    changed = true;
                }
            }
            return changed;
        }

        /// <summary>
        /// Finishes all trips with endUtc &lt;= now: they are removed and the beavers are free again.
        /// The caller puts the load of the returned trips into the wood store.
        /// </summary>
        public List<Trip> CompleteFinished(double nowUtc)
        {
            var finished = new List<Trip>();
            for (int i = 0; i < Trips.Count; i++)
            {
                Trip trip = Trips[i];
                if (trip.endUtc > nowUtc) continue;

                foreach (int beaverId in trip.beaverIds)
                {
                    Beaver beaver = FindBeaver(beaverId);
                    if (beaver != null) beaver.onTrip = false;
                }
                finished.Add(trip);
                Trips.RemoveAt(i);
                i--;
            }
            finished.Sort((a, b) => a.endUtc.CompareTo(b.endUtc));
            return finished;
        }

        /// <summary>A trip whose beavers are back but whose wood does not fit yet (or is not handled yet).</summary>
        public static bool IsWaiting(Trip trip, double nowUtc) => trip.endUtc <= nowUtc;

        /// <summary>The trips that are still out: only these take a task slot.</summary>
        public int RunningCount(double nowUtc)
        {
            int count = 0;
            foreach (Trip t in Trips) if (!IsWaiting(t, nowUtc)) count++;
            return count;
        }

        /// <summary>The beavers that are out for this resource now (the ones that are back and wait for room do not count).</summary>
        public int BeaversOut(ResourceType resource, double nowUtc)
        {
            int count = 0;
            foreach (Trip t in Trips) if (t.resource == resource && !IsWaiting(t, nowUtc)) count += t.beaverIds.Count;
            return count;
        }

        /// <summary>
        /// Brings home the loads of the trips that are over, as far as there is room (oldest first). Nothing is lost:
        /// what does not fit stays with the trip, and the beavers that still hold wood stay busy (the others are
        /// free again). Arrived = the trips that came back now, Stored = the wood to put into the store.
        /// </summary>
        /// <summary>All trips bring the same resource: room is how much of it fits.</summary>
        public TripDelivery Deliver(double nowUtc, double room, Predicate<Trip> mayCollect = null)
        {
            var rooms = new double[ResourceWallet.TypeCount];
            for (int i = 0; i < rooms.Length; i++) rooms[i] = room;
            return Deliver(nowUtc, rooms, mayCollect);
        }

        /// <summary>rooms = how much of each resource (by ResourceType) still fits.</summary>
        public TripDelivery Deliver(double nowUtc, double[] rooms, Predicate<Trip> mayCollect = null)
        {
            var result = new TripDelivery { Arrived = new List<Trip>(), StoredBy = new double[ResourceWallet.TypeCount] };
            var due = Trips.FindAll(t => IsWaiting(t, nowUtc));
            due.Sort((a, b) => a.endUtc != b.endUtc ? a.endUtc.CompareTo(b.endUtc) : a.id.CompareTo(b.id));
            foreach (Trip trip in due)
            {
                // A long trip without a confirmed time: its beavers wait with all of it.
                if (mayCollect != null && !mayCollect(trip)) continue;
                if (!trip.home)
                {
                    trip.home = true;
                    result.Arrived.Add(trip);
                    result.Changed = true;
                }
                int goods = (int)trip.resource;
                double take = Math.Max(0.0, Math.Min(trip.load, rooms[goods]));
                if (take > 0.0)
                {
                    trip.load -= take;
                    rooms[goods] -= take;
                    result.StoredBy[goods] += take;
                    result.Stored += take;
                    result.Changed = true;
                }
                if (trip.load <= 1e-6)
                {
                    foreach (int id in trip.beaverIds) Release(id);
                    Trips.Remove(trip);
                    result.Changed = true;
                    continue;
                }
                // The last beavers of the group whose share is gone are free.
                while (trip.beaverIds.Count > 1)
                {
                    double others = 0.0;
                    for (int i = 0; i < trip.beaverIds.Count - 1; i++)
                    {
                        Beaver b = FindBeaver(trip.beaverIds[i]);
                        if (b != null) others += b.capacity * trip.share;
                    }
                    if (others < trip.load - 1e-6) break;
                    Release(trip.beaverIds[trip.beaverIds.Count - 1]);
                    trip.beaverIds.RemoveAt(trip.beaverIds.Count - 1);
                    result.Changed = true;
                }
            }
            return result;
        }

        void Release(int beaverId)
        {
            Beaver beaver = FindBeaver(beaverId);
            if (beaver != null) beaver.onTrip = false;
        }

        /// <summary>
        /// One boost per trip: the remaining time is multiplied by factor (0..1).
        /// </summary>
        public bool TryBoost(Trip trip, double nowUtc, double factor, double maxDurationSeconds, out string error)
        {
            error = null;
            if (trip == null || !Trips.Contains(trip)) { error = "this trip is not running"; return false; }
            if (trip.boosted) { error = "already boosted"; return false; }

            double remaining = RemainingSeconds(trip, nowUtc, maxDurationSeconds);
            if (remaining <= 0.0) { error = "the trip is already finished"; return false; }

            if (double.IsNaN(factor)) factor = 1.0;
            factor = Math.Min(1.0, Math.Max(0.0, factor)); // a boost never makes the trip longer
            trip.endUtc = (long)Math.Ceiling(nowUtc + remaining * factor);
            trip.boosted = true;
            return true;
        }
    }
}

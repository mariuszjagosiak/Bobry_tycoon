using System;
using System.Collections.Generic;
using System.Linq;

namespace BeaverTown
{
    public enum BridgePhase { NotBuilt = 0, Building = 1, Built = 2 }

    // Tolls are switched off (GameBalance tollEnabled = false); this handling stays in the code.
    /// <summary>One thing an animal pays when it crosses a bridge.</summary>
    public struct TollPart
    {
        public ResourceType Resource;
        public double Amount;

        public TollPart(ResourceType resource, double amount)
        {
            Resource = resource;
            Amount = amount;
        }
    }

    /// <summary>A kind of animal that crosses a bridge and pays.</summary>
    public class TollAnimal
    {
        public string Name;
        public TollPart[] Pays;

        public TollAnimal(string name, params TollPart[] pays)
        {
            Name = name;
            Pays = pays;
        }
    }

    /// <summary>One line of the toll list of a level. An animal that pays two things has two lines.</summary>
    [Serializable]
    public class BridgeGuest
    {
        public string animal = "";
        public ResourceType resource;
        public double amount;

        public BridgeGuest() { }

        public BridgeGuest(string animal, ResourceType resource, double amount)
        {
            this.animal = animal;
            this.resource = resource;
            this.amount = amount;
        }
    }

    /// <summary>The numbers of one bridge level (they come from GameBalance).</summary>
    [Serializable]
    public class BridgeLevel
    {
        public double woodCost;
        /// <summary>Build time for one beaver of power 1.0.</summary>
        public float buildSeconds;
        public int requiredPlayerLevel = 1;
        public int maxBuilders = 5;
        /// <summary>One-time xp of each bridge for reaching this level.</summary>
        public double xpReward;
        public float tollIntervalSeconds = 20f;
        /// <summary>
        /// What one crossing pays: every good of the animal (its guest line, usually 1) is multiplied by this.
        /// First balance step (income per hour of one bridge, levels 1-5): 180, 240, 300, 300, 375 before;
        /// 108, 120, 132, 141, 150 now (60 % at level 1, 40 % at level 5, and an upgrade never lowers it).
        /// </summary>
        public double tollPerCrossing = 1.0;
        /// <summary>Where the animals walk on the picture of this level: 0 = its bottom, 1 = its top.</summary>
        public float walkLine = 0.82f;
        /// <summary>The animals cross in turns, in the order they first appear here.</summary>
        public List<BridgeGuest> guests = new List<BridgeGuest>();
        /// <summary>The resource source this level unlocks (ResourceSources), may be empty.</summary>
        public string sourceId = "";
    }

    /// <summary>The built-in bridge levels.</summary>
    /// <summary>The window a tap on a bridge (or on its sign or label) opens.</summary>
    public enum BridgeWindow { Build, Upgrade, Boost, Max }

    /// <summary>
    /// What a bridge shows in the world and where it can be tapped (no Unity code). Before it is built there is
    /// only its sign; while it is built or upgraded a label with the time and the bridge itself; after that only
    /// the bridge itself.
    /// </summary>
    public static class BridgeUi
    {
        public static bool SignShown(BridgePhase phase) => phase == BridgePhase.NotBuilt;
        public static bool LabelShown(BridgePhase phase) => phase == BridgePhase.Building;
        public static bool DeckTappable(BridgePhase phase) => phase != BridgePhase.NotBuilt;

        /// <summary>The text key of the label over the bridge; null = no label.</summary>
        public static string LabelKey(BridgePhase phase, int level) =>
            !LabelShown(phase) ? null : level == 0 ? "sign.building" : "sign.upgrading";

        public static BridgeWindow Window(BridgePhase phase, int level, bool hasNext) =>
            phase == BridgePhase.Building ? BridgeWindow.Boost
            : !hasNext ? BridgeWindow.Max
            : level == 0 ? BridgeWindow.Build : BridgeWindow.Upgrade;

        /// <summary>
        /// The band of a bridge: between its two ends, and its height with reach over and under it (world units,
        /// bottom = the lower edge of its picture).
        /// </summary>
        public static bool InBand(float x, float y, float left, float right, float bottom, float height, float reach) =>
            x >= left && x <= right && y >= bottom - reach && y <= bottom + height + reach;
    }

    public static class BridgeDefaults
    {
        public static List<BridgeLevel> Levels()
        {
            return new List<BridgeLevel>
            {
                Level(50, 240f, 1, 5, 30, 20f, 0.6, SourceIds.TwigDam, Small(), 0.82f),
                Level(120, 480f, 2, 5, 50, 15f, 0.5, SourceIds.TwigDam, Small(), 0.82f),
                Level(200, 900f, 3, 8, 80, 15f, 0.44, SourceIds.LogDam, Big(), 0.58f),
                Level(500, 1800f, 5, 5, 120, 15f, 0.47, SourceIds.LogDam, Big(), 0.58f),
                Level(1200, 3600f, 7, 5, 200, 12f, 0.4, SourceIds.LogDam, Big(), 0.58f)
            };
        }

        static BridgeLevel Level(double wood, float seconds, int playerLevel, int builders, double xp, float interval,
                                 double toll, string source, List<BridgeGuest> guests, float walkLine)
        {
            return new BridgeLevel { woodCost = wood, buildSeconds = seconds, requiredPlayerLevel = playerLevel, maxBuilders = builders,
                                     xpReward = xp, tollIntervalSeconds = interval, tollPerCrossing = toll, sourceId = source, guests = guests, walkLine = walkLine };
        }

        static List<BridgeGuest> Small()
        {
            return new List<BridgeGuest>
            {
                new BridgeGuest("mouse", ResourceType.Acorns, 1),
                new BridgeGuest("squirrel", ResourceType.Nuts, 1)
            };
        }

        static List<BridgeGuest> Big()
        {
            List<BridgeGuest> list = Small();
            list.Add(new BridgeGuest("hedgehog", ResourceType.Apples, 1));
            list.Add(new BridgeGuest("hedgehog", ResourceType.Mushrooms, 1));
            list.Add(new BridgeGuest("hare", ResourceType.Carrots, 1));
            return list;
        }
    }

    /// <summary>The state of one bridge. Times are UTC seconds since 1970.</summary>
    [Serializable]
    public class BridgeData : BuildingData
    {
        /// <summary>The highest level whose xp was already given.</summary>
        public int xpLevel;
        /// <summary>The beavers that build (while building). They are busy until it is done.</summary>
        public List<int> builderIds = new List<int>();
        public long buildStartUtc;
        /// <summary>How long the construction takes in total (seconds, fixed at the start; a boost does not change it).</summary>
        public long buildTotalSeconds;
        public long buildEndUtc;
        /// <summary>True after the construction was boosted (one boost per construction).</summary>
        public bool boosted;
        /// <summary>When the last construction was finished.</summary>
        public long builtAtUtc;
        /// <summary>The moment of the last counted crossing (the next one comes one interval later).</summary>
        public long lastCrossingUtc;
        /// <summary>How many animals crossed in total (also decides who is next: they take turns).</summary>
        public long crossings;

        public BridgePhase Phase => targetLevel > level ? BridgePhase.Building : level > 0 ? BridgePhase.Built : BridgePhase.NotBuilt;

        public BridgeData Copy()
        {
            var copy = (BridgeData)MemberwiseClone();
            copy.builderIds = new List<int>(builderIds ?? new List<int>());
            copy.CopyTasks();
            return copy;
        }
    }

    /// <summary>The result of counting crossings between two moments.</summary>
    public struct CrossingResult
    {
        /// <summary>All crossings that happened (also the ones older than the cap).</summary>
        public long Total;
        /// <summary>Crossings that pay a toll (the newest ones, within the cap).</summary>
        public long Counted;
        /// <summary>How many of the paying crossings each animal made (same order as the animals).</summary>
        public long[] AnimalCounts;
        /// <summary>What was paid, indexed by ResourceType.</summary>
        public double[] Amounts;
        /// <summary>The animal of the first paying crossing (index into the animals).</summary>
        public int FirstAnimal;

        public double Amount(ResourceType type)
        {
            return Amounts == null ? 0.0 : Amounts[(int)type];
        }
    }

    /// <summary>What happened to a bridge since the last look.</summary>
    public struct BridgeAdvance
    {
        /// <summary>A construction was finished.</summary>
        public bool Finished;
        public long Total;
        /// <summary>What was paid, indexed by ResourceType.</summary>
        public double[] Amounts;
        /// <summary>The animal of the first paying crossing ("" if none).</summary>
        public string Animal;
    }

    /// <summary>
    /// What one upgrading bridge knows about the animals still on it. Not saved: after loading there are no
    /// animals on the bridge, so nothing waits.
    /// </summary>
    public class DeckWait
    {
        double since; // when the waiting began

        /// <summary>An animal is on the bridge or a ramp of the upgrading bridge.</summary>
        public bool Occupied { get; private set; }

        /// <summary>When the last one left (0 = none was there).</summary>
        public double ClearedUtc { get; private set; }

        public void Look(bool upgrading, bool animalsOnDeck, double nowUtc)
        {
            if (!upgrading)
            {
                Forget();
                return;
            }
            if (animalsOnDeck && !Occupied) since = nowUtc;
            if (!animalsOnDeck && Occupied) ClearedUtc = nowUtc;
            Occupied = animalsOnDeck;
        }

        /// <summary>They stayed too long: they have to go now, so an upgrade can never hang.</summary>
        public bool Expired(double nowUtc, double maxSeconds) => Occupied && nowUtc - since >= maxSeconds;

        public void Forget()
        {
            Occupied = false;
            ClearedUtc = 0.0;
        }
    }

    /// <summary>Rules of a bridge (no Unity code, testable outside Unity). Every bridge has the same rules.</summary>
    public static class BridgeLogic
    {
        /// <summary>The numbers of this level (1 = first). Null for level 0 or no list; above the list = the last one.</summary>
        public static BridgeLevel ForLevel(IList<BridgeLevel> levels, int level)
        {
            if (levels == null || levels.Count == 0 || level < 1) return null;
            return levels[Math.Min(level, levels.Count) - 1];
        }

        /// <summary>The level that can be built next, or null (highest level reached).</summary>
        public static BridgeLevel NextLevel(IList<BridgeLevel> levels, BridgeData bridge)
        {
            return levels == null || bridge.level >= levels.Count ? null : levels[Math.Max(0, bridge.level)];
        }

        public static TollAnimal[] Animals(BridgeLevel level)
        {
            var names = new List<string>();
            var pays = new List<List<TollPart>>();
            if (level != null && level.guests != null)
            {
                foreach (BridgeGuest g in level.guests)
                {
                    if (g == null || string.IsNullOrEmpty(g.animal) || (int)g.resource < 0 || (int)g.resource >= ResourceWallet.TypeCount) continue;
                    int i = names.IndexOf(g.animal);
                    if (i < 0)
                    {
                        i = names.Count;
                        names.Add(g.animal);
                        pays.Add(new List<TollPart>());
                    }
                    pays[i].Add(new TollPart(g.resource, g.amount * Math.Max(0.0, level.tollPerCrossing)));
                }
            }
            var animals = new TollAnimal[names.Count];
            for (int i = 0; i < animals.Length; i++) animals[i] = new TollAnimal(names[i], pays[i].ToArray());
            return animals;
        }

        static double Interval(BridgeLevel level)
        {
            return Math.Max(1.0, level.tollIntervalSeconds);
        }

        /// <summary>
        /// Time of the construction: baseSeconds (for ONE beaver of power 1.0) divided by the effective power
        /// = (total power of the builders) ^ exponent. Never below 1 second.
        /// </summary>
        public static double BuildSecondsFor(double baseSeconds, double totalPower, double exponent = 1.0)
        {
            if (double.IsNaN(baseSeconds) || double.IsNaN(totalPower) || baseSeconds <= 0.0 || totalPower <= 0.0) return baseSeconds > 0.0 ? baseSeconds : 1.0;
            if (double.IsNaN(exponent) || exponent <= 0.0) exponent = 1.0;
            double effective = Math.Pow(totalPower, exponent); // many beavers help less and less
            return Math.Max(1.0, baseSeconds / effective);
        }

        // Player levels looked through for a store that is big enough.
        const int MostPlayerLevels = 1000;

        /// <summary>
        /// The player level a bridge level asks for: the one from GameBalance, or higher if the store only then
        /// holds the whole cost. limit(resource, playerLevel) = the store limit; null = no limit. A cost no
        /// level can hold leaves the number from GameBalance (the window then says the storage is too small).
        /// </summary>
        public static int RequiredPlayerLevel(BridgeLevel level, Func<ResourceType, int, double> limit)
        {
            if (limit == null) return level.requiredPlayerLevel;
            for (int player = Math.Max(1, level.requiredPlayerLevel); player <= MostPlayerLevels; player++)
                if (limit(ResourceType.Wood, player) + 1e-6 >= level.woodCost) return player; // wood is the only cost
            return level.requiredPlayerLevel;
        }

        /// <summary>The cost cannot be saved up: it is over the limit and the player does not have it already.</summary>
        public static bool StorageTooSmall(double cost, double limit, double owned) => limit + 1e-6 < cost && owned + 1e-6 < cost;

        /// <summary>
        /// Sends count free beavers, pays the wood and starts building the next level (the first one or an upgrade).
        /// Errors (nothing changes): "already being built", "no higher level", "player level too low",
        /// "No free task slot", "all beavers are busy", "send at least 1 beaver", "max N beavers",
        /// "only N beavers are free", "not enough wood".
        /// </summary>
        public static bool TryStartBuild(BridgeData bridge, ResourceWallet wallet, TripLogic beavers, IList<BridgeLevel> levels,
                                         int count, int playerLevel, long nowUtc, out string error,
                                         double buildPowerExponent = 1.0, int freeSlots = int.MaxValue,
                                         Func<ResourceType, int, double> storageLimit = null)
        {
            error = null;
            if (bridge.Phase == BridgePhase.Building) { error = "already being built"; return false; }
            BridgeLevel next = NextLevel(levels, bridge);
            if (next == null) { error = "no higher level"; return false; }
            if (playerLevel < RequiredPlayerLevel(next, storageLimit)) { error = "player level too low"; return false; }
            if (freeSlots < 1) { error = "No free task slot"; return false; }
            if (next.buildSeconds <= 0f) { error = "the build time must be above 0"; return false; }
            int free = beavers.FreeCount;
            if (free < 1) { error = "all beavers are busy"; return false; }
            if (count < 1) { error = "send at least 1 beaver"; return false; }
            if (next.maxBuilders > 0 && count > next.maxBuilders) { error = "max " + next.maxBuilders + " beavers"; return false; }
            if (count > free) { error = "only " + free + " beavers are free"; return false; }
            if (!wallet.CanAfford(ResourceType.Wood, next.woodCost)) { error = "not enough wood"; return false; }

            double power = beavers.PreviewBuildPower(count);
            long total = (long)Math.Ceiling(BuildSecondsFor(next.buildSeconds, power, buildPowerExponent));

            wallet.TrySpend(ResourceType.Wood, next.woodCost);
            bridge.builderIds = beavers.TakeBuilders(count);
            bridge.targetLevel = bridge.level + 1;
            bridge.PauseTasks(nowUtc);
            bridge.buildStartUtc = nowUtc;
            bridge.buildTotalSeconds = total;
            bridge.buildEndUtc = nowUtc + total;
            bridge.boosted = false;
            return true;
        }

        /// <summary>Seconds left of the construction (0..total, so a clock set back cannot make it longer).</summary>
        public static double BuildRemaining(BridgeData bridge, double nowUtc)
        {
            if (bridge.Phase != BridgePhase.Building) return 0.0;
            double remaining = bridge.buildEndUtc - nowUtc;
            if (remaining < 0.0) remaining = 0.0;
            if (bridge.buildTotalSeconds > 0 && remaining > bridge.buildTotalSeconds) remaining = bridge.buildTotalSeconds;
            return remaining;
        }

        /// <summary>Progress of the construction 0..1 (1 when built and nothing is being built).</summary>
        public static double BuildProgress(BridgeData bridge, double nowUtc)
        {
            if (bridge.Phase == BridgePhase.Built) return 1.0;
            if (bridge.Phase != BridgePhase.Building) return 0.0;
            return ConstructionMath.Progress(BuildRemaining(bridge, nowUtc), bridge.buildTotalSeconds);
        }

        /// <summary>Fixes times that are too far in the future (clock set back). True if something changed.</summary>
        public static bool NormalizeClock(BridgeData bridge, double nowUtc)
        {
            bool changed = bridge.NormalizeTasks(nowUtc);
            if (bridge.Phase == BridgePhase.Building && bridge.buildTotalSeconds > 0 && bridge.buildEndUtc - nowUtc > bridge.buildTotalSeconds)
            {
                bridge.buildEndUtc = (long)Math.Ceiling(nowUtc + bridge.buildTotalSeconds);
                changed = true;
            }
            if (bridge.level > 0 && bridge.lastCrossingUtc > nowUtc)
            {
                bridge.lastCrossingUtc = (long)Math.Floor(nowUtc);
                changed = true;
            }
            return changed;
        }

        /// <summary>
        /// Repairs the builders after loading (one beaver, one task): beavers that do not exist or are already
        /// on a trip are dropped. An old construction (from a version 3 save) gets one free beaver if there is one,
        /// and its start and total time are worked out backwards from the end time.
        /// Call it once for every bridge, after the trips were loaded.
        /// </summary>
        public static void Reconcile(BridgeData bridge, TripLogic beavers, IList<BridgeLevel> levels)
        {
            if (bridge.Phase != BridgePhase.Building)
            {
                bridge.builderIds = new List<int>();
                bridge.ResumeTasks(bridge.builtAtUtc);
                return;
            }
            bridge.PauseTasks(bridge.buildStartUtc);

            if (bridge.buildTotalSeconds <= 0)
            {
                BridgeLevel target = ForLevel(levels, bridge.targetLevel);
                bridge.buildTotalSeconds = (long)Math.Ceiling(Math.Max(1.0, target == null ? 1.0 : target.buildSeconds));
                bridge.buildStartUtc = bridge.buildEndUtc - bridge.buildTotalSeconds;
                bridge.builderIds = beavers.TakeBuilders(1);
                return;
            }

            var kept = new List<int>();
            foreach (int id in bridge.builderIds ?? new List<int>())
            {
                Beaver b = beavers.FindBeaver(id);
                if (b == null || !b.IsFree) continue; // unknown beaver, or busy with a trip / listed twice
                b.onBuild = true;
                kept.Add(id);
            }
            bridge.builderIds = kept;
        }

        /// <summary>
        /// Finishes the construction if its time is over and frees the builders. The new level counts from the
        /// END time of the construction, so tolls also count for the time the game was closed.
        /// </summary>
        public static bool TryFinishBuild(BridgeData bridge, double nowUtc, TripLogic beavers, double clearedUtc = 0.0)
        {
            if (bridge.Phase != BridgePhase.Building || bridge.buildEndUtc > nowUtc) return false;
            beavers.ReleaseBuilders(bridge.builderIds);
            bridge.builderIds = new List<int>();
            if (bridge.level == 0) bridge.crossings = 0;
            bridge.level = bridge.targetLevel;
            bridge.targetLevel = 0;
            // Later than the end of the time only if animals were still on the bridge then (DeckWait).
            long done = Math.Max(bridge.buildEndUtc, (long)Math.Floor(clearedUtc));
            bridge.builtAtUtc = done;
            bridge.lastCrossingUtc = done;
            bridge.ResumeTasks(done);
            return true;
        }

        /// <summary>Whether an upgrade of a standing bridge runs (building a new one is not an upgrade).</summary>
        public static bool IsUpgrade(BridgeData bridge) => bridge.Phase == BridgePhase.Building && bridge.level >= 1;

        /// <summary>The builder of an upgrade does not use the axe while an animal is on the bridge or its ramps.</summary>
        public static bool BuilderMustWait(BridgeData bridge, int animalsOnDeck) => IsUpgrade(bridge) && animalsOnDeck > 0;

        /// <summary>One boost per construction: the remaining time is multiplied by factor (0..1).</summary>
        public static bool TryBoost(BridgeData bridge, double nowUtc, double factor, out string error)
        {
            error = null;
            if (bridge.Phase != BridgePhase.Building) { error = "the bridge is not being built"; return false; }
            if (bridge.boosted) { error = "already boosted"; return false; }
            double remaining = BuildRemaining(bridge, nowUtc);
            if (remaining <= 0.0) { error = "the construction is already finished"; return false; }

            if (double.IsNaN(factor)) factor = 1.0;
            factor = Math.Min(1.0, Math.Max(0.0, factor)); // a boost never makes it longer
            bridge.buildEndUtc = (long)Math.Ceiling(nowUtc + remaining * factor);
            bridge.boosted = true;
            return true;
        }

        /// <summary>
        /// Counts the crossings between bridge.lastCrossingUtc and now, without changing anything.
        /// One animal crosses every intervalSeconds, in turns (the order of the animals list).
        /// Only the newest capHours of them pay a toll (the older ones still count as crossings).
        /// A negative time counts as 0.
        /// room = how much of each resource still fits (null = no limit) and is used up here: an animal that pays
        /// a resource with no room does not come in its turn (nothing is made up for later), the others do.
        /// </summary>
        public static CrossingResult Calculate(BridgeData bridge, double nowUtc, double intervalSeconds, double capHours,
                                               IList<TollAnimal> animals, double[] room = null)
        {
            var result = new CrossingResult { Amounts = new double[ResourceWallet.TypeCount],
                                              AnimalCounts = new long[animals == null ? 0 : animals.Count] };
            if (bridge.level < 1 || intervalSeconds <= 0.0 || double.IsNaN(intervalSeconds)) return result;
            if (animals == null || animals.Count == 0) return result;

            double elapsed = nowUtc - bridge.lastCrossingUtc;
            if (double.IsNaN(elapsed) || elapsed < 0.0) elapsed = 0.0;

            double totalD = Math.Floor(elapsed / intervalSeconds);
            if (totalD > 1e12) totalD = 1e12; // protects against absurd times
            long total = (long)totalD;
            double capCount = Math.Floor(Math.Max(0.0, capHours) * 3600.0 / intervalSeconds);
            long counted = (long)Math.Min(total, capCount);
            long skipped = total - counted;

            // The number of the first counted crossing decides who comes first.
            long first = bridge.crossings + skipped;
            int kinds = animals.Count;
            int firstAnimal = (int)(first % kinds);
            if (Limited(room))
            {
                bool any = false;
                for (long n = 0; n < counted; n++) // ends early: the room runs out
                {
                    int a = (int)((first + n) % kinds);
                    if (!Fits(animals[a], room))
                    {
                        if (!animals.Any(x => Fits(x, room))) break;
                        continue;
                    }
                    if (!any) { any = true; firstAnimal = a; }
                    result.AnimalCounts[a]++;
                    foreach (TollPart part in animals[a].Pays)
                    {
                        int r = (int)part.Resource;
                        double paid = Math.Min(Math.Max(0.0, part.Amount), room[r]);
                        room[r] -= paid;
                        result.Amounts[r] = Math.Round(result.Amounts[r] + paid, 6);
                    }
                }
            }
            else for (int i = 0; i < kinds; i++)
            {
                int offset = (i - firstAnimal + kinds) % kinds; // how many turns after the first one
                long times = counted / kinds + (offset < counted % kinds ? 1 : 0);
                result.AnimalCounts[i] = times;
                foreach (TollPart part in animals[i].Pays)
                    result.Amounts[(int)part.Resource] += times * Math.Max(0.0, part.Amount);
            }

            result.Total = total;
            result.Counted = counted;
            result.FirstAnimal = firstAnimal;
            return result;
        }

        static bool Limited(double[] room)
        {
            if (room == null) return false;
            foreach (double r in room) if (!double.IsPositiveInfinity(r)) return true;
            return false;
        }

        /// <summary>The animal comes only if every resource it pays still has room.</summary>
        static bool Fits(TollAnimal animal, double[] room)
        {
            foreach (TollPart part in animal.Pays)
                if (part.Amount > 0.0 && !(room[(int)part.Resource] > 1e-6)) return false;
            return true;
        }

        /// <summary>Counts the crossings and moves the bridge forward (keeps the part of an interval that is not over yet).</summary>
        public static CrossingResult Apply(BridgeData bridge, double nowUtc, double intervalSeconds, double capHours,
                                           IList<TollAnimal> animals, double[] room = null)
        {
            CrossingResult result = Calculate(bridge, nowUtc, intervalSeconds, capHours, animals, room);
            if (result.Total > 0)
            {
                bridge.crossings += result.Total;
                bridge.lastCrossingUtc += (long)Math.Round(result.Total * intervalSeconds);
            }
            return result;
        }

        /// <summary>
        /// Brings the bridge up to now. Nothing is paid while it is built or upgraded: the tolls of the old level
        /// count until the start of the upgrade, the tolls of the new level from its end. Only the newest capHours pay.
        /// tollEnabled = false: animals cross, but nothing is paid.
        /// canFinish = false: a construction whose time is over still waits (a long one without a confirmed time).
        /// deck = an upgrade also waits until the last animal has left the bridge; null = only the time counts.
        /// </summary>
        public static BridgeAdvance Advance(BridgeData bridge, double nowUtc, IList<BridgeLevel> levels, double capHours, TripLogic beavers,
                                            double[] room = null, DeckWait deck = null, bool tollEnabled = true, bool canFinish = true)
        {
            if (!tollEnabled) room = null; // nothing is stored, so a full store does not stop the animals
            var advance = new BridgeAdvance { Amounts = new double[ResourceWallet.TypeCount], Animal = "" };
            if (bridge.Phase == BridgePhase.Building)
            {
                // What was earned before the upgrade started.
                double start = Math.Min(bridge.buildStartUtc, nowUtc);
                Collect(ref advance, bridge, start, levels, capHours - (nowUtc - start) / 3600.0, room, tollEnabled);
                if (bridge.buildEndUtc > nowUtc || !canFinish || (deck != null && deck.Occupied)) return advance;
                advance.Finished = TryFinishBuild(bridge, nowUtc, beavers, deck != null ? deck.ClearedUtc : 0.0);
            }
            Collect(ref advance, bridge, nowUtc, levels, capHours, room, tollEnabled);
            return advance;
        }

        static void Collect(ref BridgeAdvance advance, BridgeData bridge, double untilUtc, IList<BridgeLevel> levels, double capHours,
                            double[] room, bool tollEnabled)
        {
            BridgeLevel level = ForLevel(levels, bridge.level);
            if (level == null) return;
            TollAnimal[] animals = Animals(level);
            CrossingResult result = Apply(bridge, untilUtc, Interval(level), capHours, animals, room);
            if (result.Total == 0) return;
            advance.Total += result.Total;
            // Without tolls the crossings are still counted (they say who walks next), only nothing is paid.
            if (tollEnabled)
                for (int i = 0; i < result.Amounts.Length; i++) advance.Amounts[i] += result.Amounts[i];
            if (result.AnimalCounts[result.FirstAnimal] > 0 && advance.Animal.Length == 0) advance.Animal = animals[result.FirstAnimal].Name;
        }

        /// <summary>The xp of the levels reached and not yet rewarded. Gives it only once.</summary>
        public static double ClaimXp(BridgeData bridge, IList<BridgeLevel> levels)
        {
            double sum = 0.0;
            while (bridge.xpLevel < bridge.level)
            {
                bridge.xpLevel++;
                BridgeLevel level = ForLevel(levels, bridge.xpLevel);
                if (level != null && level.xpReward > 0.0) sum += level.xpReward;
            }
            return sum;
        }

        /// <summary>The sources a finished bridge gives: the ones of all its levels up to the current one.</summary>
        public static List<string> Sources(BridgeData bridge, IList<BridgeLevel> levels)
        {
            var ids = new List<string>();
            for (int i = 1; i <= bridge.level; i++)
            {
                BridgeLevel level = ForLevel(levels, i);
                if (level != null && !string.IsNullOrEmpty(level.sourceId) && !ids.Contains(level.sourceId)) ids.Add(level.sourceId);
            }
            return ids;
        }
    }
}

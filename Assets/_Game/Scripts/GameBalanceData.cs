using System;
using System.Collections.Generic;
using UnityEngine;

namespace BeaverTown
{
    /// <summary>All balance numbers in one place. Edit the asset, not the code.</summary>
    [CreateAssetMenu(fileName = "GameBalance", menuName = "BeaverTown/Game Balance")]
    public class GameBalanceData : ScriptableObject
    {
        [Header("Beavers and trips")]
        [Tooltip("How many beavers a new game starts with.")]
        [Min(0)] public int startBeavers = 5;

        [Tooltip("The most beavers the village can have. Later this will depend on the food from farms.")]
        [Min(0)] public int populationCap = 5;

        [Tooltip("How many beavers live in one house: the village shows ceil(beavers / this) houses (at most 12).")]
        [Min(1)] public int beaversPerHouse = 5;

        [Header("Great Lodge screen")]
        [Tooltip("The four buildings on the picture of the Great Lodge (academy, workshop, laboratory, factory, in this order). x from the left and y from the TOP of the background picture (y = where the building stands), width = a part of the width of the background; aspect = height / width of the visible picture.")]
        public LodgePlace[] lodgeBuildings2 = LodgeLayout.Buildings();

        // A new default gets a new name (the editor keeps old values of a loaded asset): lodgeBuildings2 = 8 percent bigger buildings.
        [Tooltip("The paths of the builder beavers on the Great Lodge screen: nodes and pieces of the sandy path (fractions of the picture, x from the left, y from the top), the corrections of doors and work points, the fade and the gap of the work point. A new building: its box, an edge from work:ID to the path.")]
        public LodgePaths lodgePaths = new LodgePaths();
        [Tooltip("The paths of the beavers on the main map: nodes and pieces (world units), the doors of the Great Lodge in its four stages, the gap of the work point of a plot, how the door closes.")]
        public MapPaths mapPaths = new MapPaths();
        [Tooltip("The dust over a chamber of the Great Lodge while it is built: the puffs rise inside the building box made this many times bigger (around its middle).")]
        [Range(1f, 1.5f)] public float lodgeDustAreaScale = 1.12f;
        [Tooltip("The most dust puffs on the screen of the Great Lodge at once (a pool: they are reused).")]
        [Range(1, 200)] public int lodgeDustMaxPuffs = 60;
        [Tooltip("Canvas units of the Great Lodge screen (1920 wide) for one world unit of the dust of the map (puff size, rise and drift).")]
        [Min(10f)] public float lodgeDustUnit = 120f;
        [Tooltip("After the building is finished all dust is gone in this many seconds.")]
        [Range(0.2f, 1.4f)] public float lodgeDustSettleSeconds = 1f;
        [Tooltip("The Great Lodge: seconds a beaver works on a new burrow (dust, the picture grows), real time. Only a picture: the burrows and the population do not change. (A new default has a new name: ...2.)")]
        [Range(0f, 30f)] public float lodgeBurrowBuildSeconds2 = 10f;
        [Tooltip("The puffs of the cloud at the moment the building appears.")]
        [Range(1, 60)] public int lodgeDustBurst = 20;

        [Tooltip("The ONE walking speed of every beaver, on the map (trips, bridges, plots) and on the Great Lodge screen: world units a second. It is the speed of the animals of the land (AnimalSettings.walkSpeed 1.5 x WorldConfig.walkSpeedMultiplier 0.6 = 0.9). The Great Lodge screen is converted to canvas units by what the map shows at the start zoom (WalkSpeeds.LodgeCanvasSpeed), so a beaver crosses the same part of the screen in the same time. The seconds of a trip or of a build are not touched.")]
        [Min(0.1f)] public float beaverWalkSpeed = 0.9f;

        [Tooltip("The five places of the burrows, in the order they are built (place 1 first). Same units as the buildings.")]
        // A new default gets a new name (the editor keeps old values of a loaded asset): lodgeBurrows2 holds the first widths, lodgeBurrowScale makes them bigger.
        public LodgePlace[] lodgeBurrows2 = LodgeLayout.BaseBurrows();
        [Tooltip("The burrows are drawn this many times as wide as lodgeBurrows2 says (bottom centre stays).")]
        [Range(0.5f, 2f)] public float lodgeBurrowScale = LodgeLayout.BurrowScale;

        [Tooltip("The change between the map and the Great Lodge: seconds of going dark, and of coming back (real time: it does not touch the game time). 0 for both = no effect.")]
        [Min(0f)] public float lodgeFadeSeconds = 0.22f;
        [Tooltip("The change between the map and the Great Lodge: seconds of full dark in the middle (the screen is changed then).")]
        [Min(0f)] public float lodgeDarkSeconds = 0.15f;

        [Tooltip("The Great Lodge: seconds a beaver works on a chamber that has just opened (real time; it is kept in the save, and runs on out of the screen and offline).")]
        [Min(0f)] public float lodgeBuildSeconds = 10f;

        [Tooltip("Where the post of the sign of each building stands (the same order as the buildings): x from the left, y from the TOP of the background picture. Width and aspect are not used. The same place whatever the level.")]
        // The name has a number: the editor keeps the values of a field of a loaded asset across a recompile, so an old list would hide a new default. A new default gets a new name (lodgeSigns2, ...).
        public LodgePlace[] lodgeSigns2 = LodgeLayout.Signs();

        [Tooltip("How much wood one basic beaver carries on one trip.")]
        [Min(0f)] public double basicBeaverCapacity = 10;

        [Tooltip("How long one trip to the forest takes (real seconds).")]
        [Min(1f)] public float tripDurationSeconds = 300f;

        [Tooltip("A boost multiplies the remaining time by this number (0.5 = half of the time is left). One boost per trip.")]
        [Range(0f, 1f)] public float boostRemainingFactor = 0.5f;

        [Tooltip("What a trip to the forest can fetch, and how much of its capacity a beaver carries of it (wood 1). A resource also needs a source (resourceUnlockRules). A resource not listed cannot be fetched.")]
        public List<ExpeditionGood> expeditionGoods = ExpeditionGood.Defaults();

        public double ExpeditionShare(ResourceType type)
        {
            foreach (ExpeditionGood g in expeditionGoods != null && expeditionGoods.Count > 0 ? expeditionGoods : ExpeditionGood.Defaults())
                if (g != null && g.resource == type) return Math.Max(0.0, g.share);
            return 0.0;
        }

        /// <summary>
        /// The ONE place that tells how many beavers the village may have.
        /// Right now it is a fixed number. Later it will be worked out from the food of the farms.
        /// </summary>
        public int GetPopulationCap()
        {
            return Mathf.Max(0, populationCap);
        }

        [Header("Time")]
        [Tooltip("Without a server and after a restart of the phone, the time of the device may be at most this far past the latest time seen.")]
        [Min(0f)] public double trustedForwardJumpMaxSeconds = 3600;

        [Tooltip("A task of this many seconds or more is only collected with a confirmed time.")]
        [Min(1f)] public double longTimerThresholdSeconds = 3600;

        [Tooltip("No building, bridge level or research may take longer.")]
        [Min(1f)] public double maxBuildSeconds = 86400;

        [Tooltip("No expedition may take longer (for the expeditions to come).")]
        [Min(1f)] public double maxExpeditionSeconds = 432000;

        [Tooltip("Things that fill up again (new orders) make up for at most this much of one absence.")]
        [Min(0f)] public double offlineRefillCapSeconds = 28800;

        [Tooltip("Web sites whose answer tells the time (https only, no accounts, nothing about the player is sent).")]
        public List<string> timeServers = new List<string> { "https://www.google.com", "https://www.cloudflare.com", "https://www.microsoft.com" };

        [Min(1)] public int timeSyncTimeoutSeconds = 5;
        [Min(0f)] public double timeSyncMinIntervalSeconds = 60;

        [Header("Connection")]
        [Tooltip("While the game runs it asks for the time this often.")]
        [Min(10f)] public double syncIntervalSeconds = 300;

        [Tooltip("Attempts that fail for this long stop the game until a server answers.")]
        [Min(0f)] public double connectionGraceSeconds = 300;

        [Tooltip("At the start: after this long without an answer the \"Connection required\" screen shows.")]
        [Min(1f)] public double connectionTimeoutSeconds = 10;

        [Tooltip("While the game is stopped it asks again this often.")]
        [Min(1f)] public double connectionRetrySeconds = 10;

        /// <summary>What breaks the limits of the times (empty = all is well).</summary>
        public List<string> TimeLimitProblems()
        {
            var problems = new List<string>();
            IList<BridgeLevel> all = GetBridgeLevels();
            for (int i = 0; i < all.Count; i++)
                if (all[i].buildSeconds > maxBuildSeconds) problems.Add("bridge level " + (i + 1) + " takes " + all[i].buildSeconds + " s");
            problems.AddRange(ForesterLogic.Problems(GetForesterRules(), StorageCapacity));
            if (tripDurationSeconds > maxExpeditionSeconds) problems.Add("a trip takes " + tripDurationSeconds + " s");
            if (longTimerThresholdSeconds <= 0 || maxBuildSeconds <= 0 || maxExpeditionSeconds <= 0) problems.Add("a limit is not above 0");
            if (orderCooldownMaxSeconds > offlineRefillCapSeconds) problems.Add("an order waits longer than one absence can make up for");
            return problems;
        }

        [Header("Storage")]
        [Tooltip("The limit of each resource at player level 1.")]
        [Min(0f)] public double storageBase = 200;

        [Tooltip("The limit grows by this much with every player level.")]
        [Min(0f)] public double storagePerLevel = 100;

        [Tooltip("Resources with their own numbers. A resource not listed here uses the two numbers above.")]
        public List<StorageOverride> storageOverrides = new List<StorageOverride>();

        [Tooltip("For the storage building that will come later: the limit is multiplied by this. 1 = no building.")]
        [Min(0f)] public double storageBuildingMultiplier = 1;

        /// <summary>How much of a resource fits at this player level.</summary>
        public double StorageCapacity(ResourceType type, int level) =>
            StorageRules.Capacity(type, level, storageBase, storagePerLevel, storageOverrides, storageBuildingMultiplier);

        [Header("Bridges")]
        [Tooltip("How many bridges there are. All of them are there from the start.")]
        [Min(1)] public int bridgeCount = 2;

        [Tooltip("The levels of a bridge, in order. Add more here (no upper limit). Empty = the built-in list. An animal with two goods has two guest lines.")]
        public List<BridgeLevel> bridgeLevels = BridgeDefaults.Levels();

        [Tooltip("Tolls of each bridge count for at most this many hours of the game being closed.")]
        [Min(0f)] public float bridgeOfflineCapHours = 8f;

        [Tooltip("Build power of a basic beaver. Better beavers can have more later.")]
        [Min(0f)] public double basicBeaverBuildPower = 1.0;

        // Tolls are switched off (orders of the animals replaced them). The handling stays in the code.
        [Tooltip("Off: the animals only walk over the bridges, nothing is paid (not for the time away either).")]
        public bool tollEnabled;

        [Tooltip("An upgrade waits for the animals to leave the bridge; after this many seconds they vanish.")]
        [Min(0f)] public float waitForClearMaxSeconds = 60f;

        [Tooltip("Into how many stages a construction is divided for its look (one new part appears per stage).")]
        [Min(1)] public int constructionStages = 6;

        /// <summary>The bridge levels (the built-in ones if the list is empty).</summary>
        public IList<BridgeLevel> GetBridgeLevels()
        {
            return bridgeLevels != null && bridgeLevels.Count > 0 ? bridgeLevels : BridgeDefaults.Levels();
        }

        [Header("Willow Bend: plots and quests")]
        [Tooltip("The building plots on their fixed places (x and row in map pixels: the foot of the sign).")]
        public List<PlotDef> plots = VillageDefaults.Plots();

        [Tooltip("The quests of the land, in order.")]
        public List<QuestDef> quests = VillageDefaults.Quests();

        public IList<PlotDef> GetPlots() => VillageDefaults.Current(plots);
        public IList<QuestDef> GetQuests() => VillageDefaults.Current(quests);

        [Header("Forester's Nursery (place 0 = level 1)")]
        [Tooltip("How many beavers in the forest work with the nursery: these carry the extra wood. More beavers may still go, with their usual load. Never more than the beavers there are.")]
        public int[] foresterWorkplaces = { 2, 3, 4, 5, 6 };
        [Tooltip("The wood a beaver at a workplace brings, as a multiple of its usual load.")]
        public double[] foresterWoodFactors2 = { 1.10, 1.25, 1.40, 1.60, 1.85 };
        [Tooltip("The time of a trip to the forest, as a part of tripDurationSeconds (below 1 = shorter).")]
        public double[] foresterTimeFactors2 = { 0.95, 0.85, 0.75, 0.65, 0.55 };
        [Tooltip("The player level that opens each level. Every cost must fit the store at this player level.")]
        public int[] foresterPlayerLevels = { 1, 2, 3, 4, 5 };
        public double[] foresterWoodCosts = { 80, 160, 240, 340, 460 };
        public double[] foresterClayCosts = { 0, 0, 60, 120, 200 };
        [Tooltip("Seconds of building level 1 and of each upgrade (at most maxBuildSeconds).")]
        public double[] foresterBuildSeconds = { 120, 600, 1800, 3600, 7200 };
        [Tooltip("The height of the biggest picture (level 5) as a part of the height of the old house. All levels have the same pixel size, so the smaller pictures are smaller on the map.")]
        [Range(0.3f, 1.5f)] public float foresterPictureScale = 0.7f;
        [Tooltip("How far right of the post of its sign the middle of the building stands (world units): the crown of the tree in front of it reaches to 0.6 left of the post.")]
        public float foresterPictureShift = 0.85f;

        public ForesterRules GetForesterRules() => new ForesterRules
        {
            Workplaces = foresterWorkplaces, WoodFactors = foresterWoodFactors2, TimeFactors = foresterTimeFactors2, PlayerLevels = foresterPlayerLevels,
            WoodCosts = foresterWoodCosts, ClayCosts = foresterClayCosts, BuildSeconds = foresterBuildSeconds, MaxBuildSeconds = maxBuildSeconds
        };

        [Header("Experience and levels")]
        [Tooltip("TOTAL xp for the levels: the first number is the xp for level 2, the next for level 3 and so on.")]
        public List<double> xpThresholds = new List<double> { 100, 300, 700, 1400 };

        [Tooltip("After the table every next level needs this many times the xp of the one before. There is no top level.")]
        [Min(1.01f)] public float xpGrowthAfterTable = 1.8f;

        [Header("Orders")]
        [Tooltip("The order slots; each draws one of the animals that can come.")]
        [Min(1)] public int orderSlots = 3;

        [Tooltip("The animals that place orders: from which bridge level on, and which resource they give.")]
        public List<OrderSpecies> orderSpecies = AnimalOrderRules.DefaultSpecies();

        [Tooltip("What the animals ask for and how much at player level 1.")]
        public List<OrderPayment> orderPayments = AnimalOrderRules.DefaultPayments();

        [Tooltip("An animal that already asks in another slot is drawn with this weight (the others with 1).")]
        [Range(0f, 1f)] public double orderRepeatWeight = 0.25;

        [Tooltip("The animal gives back this part of the value (tradeValues) of what it gets.")]
        public double orderRewardFactor = 0.85;

        [Tooltip("The asked amount grows by this part of the base amount with every player level.")]
        public double orderAmountPerLevel = 0.08;

        [Tooltip("XP of an order at player level 1, and by which part it grows with every level.")]
        public double orderXpBase = 10;
        public double orderXpPerLevel = 0.05;

        [Tooltip("Seconds an order slot waits for a new order: at player level 1, more for every level, and the most.")]
        public double orderCooldownBaseSeconds = 1200;
        public double orderCooldownPerLevelSeconds = 1200;
        public double orderCooldownMaxSeconds = 14400;

        [Tooltip("The daily order of two or more animals: wood at player level 1 and its xp as a multiple of a usual order.")]
        public double dailyOrderWood = 120;
        public double dailyOrderXpFactor = 3;

        /// <summary>The numbers of the animal orders.</summary>
        public AnimalOrderRules GetOrderRules() => new AnimalOrderRules
        {
            Species = orderSpecies != null && orderSpecies.Count > 0 ? orderSpecies : AnimalOrderRules.DefaultSpecies(),
            Payments = orderPayments != null && orderPayments.Count > 0 ? orderPayments : AnimalOrderRules.DefaultPayments(),
            Rates = new MarketRates(tradeValues, marketFee),
            RepeatWeight = orderRepeatWeight, RewardFactor = orderRewardFactor, AmountPerLevel = orderAmountPerLevel, XpBase = orderXpBase, XpPerLevel = orderXpPerLevel,
            CooldownSeconds = orderCooldownBaseSeconds, CooldownPerLevel = orderCooldownPerLevelSeconds, CooldownMax = orderCooldownMaxSeconds,
            DailyAmount = dailyOrderWood, DailyXpFactor = dailyOrderXpFactor
        };

        /// <summary>The xp table (the built-in one if the list is empty).</summary>
        public IList<double> GetXpThresholds()
        {
            return xpThresholds != null && xpThresholds.Count > 0 ? xpThresholds : (IList<double>)XpLogic.DefaultThresholds();
        }

        [Header("Task slots and beaver limits")]
        [Tooltip("The player level at which the next task slot unlocks. The first number is the first slot.")]
        public List<int> taskSlotUnlockLevels = new List<int> { 1, 2, 4, 6, 8 };

        [Tooltip("The most beavers in one forest trip. 0 = no limit.")]
        [Min(0)] public int forestMaxBeavers = 0;

        [Tooltip("Build speed = (sum of the builders' power) ^ this number. 1 = linear, 0.5 = square root.")]
        [Min(0.1f)] public float buildPowerExponent = 0.5f;

        [Header("Riverside Market")]
        [Tooltip("The value of one piece of each resource: for one X the player gets value(X) / value(Y) * (1 - fee) of Y. A new resource needs one entry with one number; without it, it cannot be traded.")]
        public List<ResourceTradeValue> tradeValues = MarketRates.DefaultValues();

        // Later the fee should depend on how hard a resource is to get; for now it is one value for all.
        [Tooltip("The part of the value the market keeps (0.3 = 30 %). Above 0, so trading in a circle always loses. Later it should depend on how hard a resource is to get; for now it is the same for all.")]
        public double marketFee = MarketRates.DefaultFee;

        [Tooltip("Which sources unlock which resource (one of them is enough). A resource not listed here uses the built-in rule. Wood is always available. Source ids: home_bank (the bank of the Great Lodge, open from the start: for everything dug on that side of the river), dam_twig (a bridge of level 1), dam_log (level 3).")]
        public List<ResourceUnlockRule> resourceUnlockRules = ResourceSources.DefaultRules();

        [Header("Beaver animation")]
        [Tooltip("How far the beaver rocks left and right (degrees).")]
        public float swayAngleDegrees = 10f;

        [Tooltip("How many full rocks per second.")]
        public float swaysPerSecond = 2f;
    }
}

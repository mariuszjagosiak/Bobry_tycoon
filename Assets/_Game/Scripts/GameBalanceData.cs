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

        [Tooltip("How much wood one basic beaver carries on one trip.")]
        [Min(0f)] public double basicBeaverCapacity = 10;

        [Tooltip("How long one trip to the forest takes (real seconds).")]
        [Min(1f)] public float tripDurationSeconds = 300f;

        [Tooltip("A boost multiplies the remaining time by this number (0.5 = half of the time is left). One boost per trip.")]
        [Range(0f, 1f)] public float boostRemainingFactor = 0.5f;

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

        [Header("Experience and levels")]
        [Tooltip("TOTAL xp for the levels: the first number is the xp for level 2, the next for level 3 and so on.")]
        public List<double> xpThresholds = new List<double> { 100, 300, 700, 1400 };

        [Tooltip("After the table every next level needs this many times the xp of the one before. There is no top level.")]
        [Min(1.01f)] public float xpGrowthAfterTable = 1.8f;

        [Header("Orders")]
        [Tooltip("The order slots; each draws one of the animals that can come.")]
        [Min(1)] public int orderSlots = 3;

        [Tooltip("NOT USED any more (the animal orders use orderCooldownBaseSeconds).")]
        [Min(0f)] public float orderRefillSeconds = 30f;

        [Tooltip("NOT USED any more (the animal orders use orderCooldownBaseSeconds).")]
        [Min(0f)] public float orderSkipCooldownSeconds = 300f;

        [Tooltip("NOT USED any more: the old orders without animals.")]
        public List<OrderTemplate> orderTemplates = new List<OrderTemplate>();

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
            return xpThresholds != null && xpThresholds.Count > 0 ? xpThresholds : (IList<double>)OrderDefaults.Thresholds();
        }

        /// <summary>The order templates (the built-in ones if the list is empty).</summary>
        public IList<OrderTemplate> GetOrderTemplates()
        {
            return orderTemplates != null && orderTemplates.Count > 0 ? orderTemplates : OrderDefaults.Templates();
        }

        [Header("Task slots and beaver limits")]
        [Tooltip("The player level at which the next task slot unlocks. The first number is the first slot.")]
        public List<int> taskSlotUnlockLevels = new List<int> { 1, 2, 4, 6, 8 };

        [Tooltip("The most beavers in one forest trip. 0 = no limit.")]
        [Min(0)] public int forestMaxBeavers = 0;

        [Tooltip("Build speed = (sum of the builders' power) ^ this number. 1 = linear, 0.5 = square root.")]
        [Min(0.1f)] public float buildPowerExponent = 0.5f;

        [Header("Riverside Market")]
        [Tooltip("NOT USED any more: the old table of offers. The market works with the values below.")]
        public List<MarketOffer> marketOffers = new List<MarketOffer>();

        [Tooltip("The value of one piece of each resource: for one X the player gets value(X) / value(Y) * (1 - fee) of Y. A new resource needs one entry with one number; without it, it cannot be traded.")]
        public List<ResourceTradeValue> tradeValues = MarketRates.DefaultValues();

        // Later the fee should depend on how hard a resource is to get; for now it is one value for all.
        [Tooltip("The part of the value the market keeps (0.3 = 30 %). Above 0, so trading in a circle always loses. Later it should depend on how hard a resource is to get; for now it is the same for all.")]
        public double marketFee = MarketRates.DefaultFee;

        [Tooltip("Which sources unlock which resource (one of them is enough). A resource not listed here uses the built-in rule. Wood is always available. Source ids: dam_twig, dam_log.")]
        public List<ResourceUnlockRule> resourceUnlockRules = ResourceSources.DefaultRules();

        [Header("Beaver animation")]
        [Tooltip("How far the beaver rocks left and right (degrees).")]
        public float swayAngleDegrees = 10f;

        [Tooltip("How many full rocks per second.")]
        public float swaysPerSecond = 2f;

        // ---- NOT USED ANY MORE (the old continuous chopping and offline progress). ----
        // The fields stay here so the GameBalance.asset file stays valid. Nothing reads them.
        [Header("NOT USED any more (old chopping, kept so the asset stays valid)")]
        [Tooltip("NOT USED. Old: seconds of one chop.")]
        [Min(0.1f)] public float chopDurationSeconds = 3f;

        [Tooltip("NOT USED. Old: wood of one chop.")]
        public double woodPerChop = 1;

        [Tooltip("NOT USED. Old: seconds a tap took off the chop.")]
        [Min(0f)] public float tapReductionSeconds = 0.5f;

        [Tooltip("NOT USED. Old: the most hours of offline wood.")]
        [Min(0f)] public float offlineCapHours = 8f;

        [Tooltip("NOT USED. Old: offline speed (1 = full).")]
        [Min(0f)] public float offlineEfficiency = 1f;
    }
}

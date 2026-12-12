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

        [Header("Twig Dam")]
        [Tooltip("How much wood the Twig Dam costs.")]
        [Min(0f)] public double twigDamWoodCost = 50;

        [Tooltip("Build time for ONE beaver of build power 1.0 (real seconds). With more beavers: this / total build power (at least 1 s). A boost uses Boost Remaining Factor above.")]
        [Min(1f)] public float twigDamBuildSeconds = 240f;

        [Tooltip("Build power of a basic beaver. Better beavers can have more later.")]
        [Min(0f)] public double basicBeaverBuildPower = 1.0;

        [Tooltip("Into how many stages a construction is divided for its look (one new part appears per stage).")]
        [Min(1)] public int constructionStages = 6;

        [Tooltip("Every this many seconds one animal crosses the dam (mouse, squirrel, mouse...).")]
        [Min(1f)] public float crossingIntervalSeconds = 20f;

        [Tooltip("Acorns the mouse pays.")]
        [Min(0f)] public double mouseTollAcorns = 1;

        [Tooltip("Nuts the squirrel pays.")]
        [Min(0f)] public double squirrelTollNuts = 1;

        [Tooltip("Tolls count for at most this many hours of the game being closed.")]
        [Min(0f)] public float damOfflineCapHours = 8f;

        [Header("Log Dam")]
        [Tooltip("The Log Dam building site shows up from this player level on.")]
        [Min(1)] public int logDamUnlockLevel = 3;

        [Tooltip("How much wood the Log Dam costs.")]
        [Min(0f)] public double logDamWoodCost = 200;

        [Tooltip("Build time for ONE beaver of build power 1.0 (real seconds). Same formula as the Twig Dam.")]
        [Min(1f)] public float logDamBuildSeconds = 900f;

        [Tooltip("The most builders at the Log Dam.")]
        [Min(1)] public int logDamMaxBuilders = 8;

        [Tooltip("The one-time xp for building the Log Dam.")]
        [Min(0f)] public double logDamBuiltXp = 80;

        [Tooltip("Every this many seconds one animal crosses the Log Dam (hedgehog, hare, hedgehog...).")]
        [Min(1f)] public float logDamCrossingIntervalSeconds = 30f;

        [Tooltip("Apples the hedgehog pays.")]
        [Min(0f)] public double hedgehogTollApples = 1;

        [Tooltip("Mushrooms the hedgehog pays.")]
        [Min(0f)] public double hedgehogTollMushrooms = 1;

        [Tooltip("Carrots the hare pays.")]
        [Min(0f)] public double hareTollCarrots = 1;

        [Tooltip("Tolls of the Log Dam count for at most this many hours of the game being closed.")]
        [Min(0f)] public float logDamOfflineCapHours = 8f;

        /// <summary>The numbers of the dam with this id (DamIds).</summary>
        public DamSpec GetDamSpec(string id)
        {
            if (id == DamIds.Log)
            {
                return new DamSpec
                {
                    Id = DamIds.Log, Name = "Log Dam", UnlockLevel = logDamUnlockLevel, WoodCost = logDamWoodCost,
                    BuildSeconds = logDamBuildSeconds, MaxBuilders = logDamMaxBuilders, BuiltXp = logDamBuiltXp,
                    CrossingInterval = logDamCrossingIntervalSeconds, CapHours = logDamOfflineCapHours,
                    Animals = new[]
                    {
                        new TollAnimal("hedgehog", new TollPart(ResourceType.Apples, hedgehogTollApples),
                                                   new TollPart(ResourceType.Mushrooms, hedgehogTollMushrooms)),
                        new TollAnimal("hare", new TollPart(ResourceType.Carrots, hareTollCarrots))
                    }
                };
            }
            if (id != DamIds.Twig) throw new System.ArgumentException("unknown dam id: " + id);
            return new DamSpec
            {
                Id = DamIds.Twig, Name = "Twig Dam", UnlockLevel = 1, WoodCost = twigDamWoodCost,
                BuildSeconds = twigDamBuildSeconds, MaxBuilders = twigDamMaxBuilders, BuiltXp = twigDamBuiltXp,
                CrossingInterval = crossingIntervalSeconds, CapHours = damOfflineCapHours,
                Animals = new[]
                {
                    new TollAnimal("mouse", new TollPart(ResourceType.Acorns, mouseTollAcorns)),
                    new TollAnimal("squirrel", new TollPart(ResourceType.Nuts, squirrelTollNuts))
                }
            };
        }

        [Header("Experience and levels")]
        [Tooltip("TOTAL xp for the levels: the first number is the xp for level 2, the next for level 3 and so on.")]
        public List<double> xpThresholds = new List<double> { 100, 300, 700, 1400 };

        [Tooltip("After the table every next level needs this many times the xp of the one before. There is no top level.")]
        [Min(1.01f)] public float xpGrowthAfterTable = 1.8f;

        [Tooltip("The one-time xp for building the Twig Dam.")]
        [Min(0f)] public double twigDamBuiltXp = 30;

        [Header("Orders")]
        [Tooltip("How many orders are on the board at once.")]
        [Min(1)] public int orderSlots = 3;

        [Tooltip("After an order is delivered, a new one comes after this many seconds.")]
        [Min(0f)] public float orderRefillSeconds = 30f;

        [Tooltip("After an order is skipped, a new one comes after this many seconds.")]
        [Min(0f)] public float orderSkipCooldownSeconds = 300f;

        [Tooltip("The orders the game can draw. Empty = the built-in list is used.")]
        public List<OrderTemplate> orderTemplates = new List<OrderTemplate>();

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

        [Tooltip("The most builders at the Twig Dam.")]
        [Min(1)] public int twigDamMaxBuilders = 5;

        [Tooltip("Build speed = (sum of the builders' power) ^ this number. 1 = linear, 0.5 = square root.")]
        [Min(0.1f)] public float buildPowerExponent = 0.5f;

        [Header("Riverside Market")]
        [Tooltip("Barter offers. Empty = the built-in list. Wood offers for Acorns and Nuts are always there.")]
        public List<MarketOffer> marketOffers = new List<MarketOffer>();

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

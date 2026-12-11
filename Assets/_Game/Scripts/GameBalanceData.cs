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

using UnityEngine;

namespace BeaverTown
{
    /// <summary>All balance numbers in one place. Edit the asset, not the code.</summary>
    [CreateAssetMenu(fileName = "GameBalance", menuName = "BeaverTown/Game Balance")]
    public class GameBalanceData : ScriptableObject
    {
        [Header("Chopping")]
        [Tooltip("How many seconds one tree chop takes.")]
        [Min(0.1f)] public float chopDurationSeconds = 3f;

        [Tooltip("How much wood one finished chop gives.")]
        public double woodPerChop = 1;

        [Header("Beaver animation")]
        [Tooltip("How far the beaver rocks left and right while chopping (degrees).")]
        public float swayAngleDegrees = 10f;

        [Tooltip("How many full rocks per second while chopping.")]
        public float swaysPerSecond = 2f;
    }
}

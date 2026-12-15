using System;
using System.Collections.Generic;

namespace BeaverTown
{
    public enum ResourceType { Wood = 0, Clay = 1, Flint = 2, Nuts = 3, Apples = 4, Mushrooms = 5, Carrots = 6 }

    /// <summary>Words for the resources ("1 apple", "2 apples").</summary>
    public static class ResourceNames
    {
        // Wood, clay and flint have no plural.
        static bool IsMass(ResourceType type) => type == ResourceType.Wood || type == ResourceType.Clay || type == ResourceType.Flint;

        public static string One(ResourceType type)
        {
            switch (type)
            {
                case ResourceType.Nuts: return "Nut";
                case ResourceType.Apples: return "Apple";
                case ResourceType.Mushrooms: return "Mushroom";
                case ResourceType.Carrots: return "Carrot";
                default: return type.ToString();
            }
        }

        public static string Word(ResourceType type, double amount)
        {
            return amount == 1.0 || IsMass(type) ? One(type) : type.ToString();
        }
    }

    /// <summary>A resource whose storage grows differently from the others (GameBalance.storageOverrides).</summary>
    [Serializable]
    public class StorageOverride
    {
        public ResourceType resource;
        public double storageBase;
        public double storagePerLevel;
    }

    /// <summary>How much of a resource fits in the store (no Unity code).</summary>
    public static class StorageRules
    {
        /// <summary>(base + perLevel * (level - 1)) * multiplier of the storage building; an override has its own numbers.</summary>
        public static double Capacity(ResourceType type, int level, double storageBase, double storagePerLevel,
                                      IList<StorageOverride> overrides = null, double buildingMultiplier = 1.0)
        {
            if (overrides != null)
            {
                foreach (StorageOverride o in overrides)
                {
                    if (o == null || o.resource != type) continue;
                    storageBase = o.storageBase;
                    storagePerLevel = o.storagePerLevel;
                }
            }
            double capacity = (storageBase + storagePerLevel * (Math.Max(1, level) - 1)) * buildingMultiplier;
            return Math.Max(0.0, Math.Floor(capacity));
        }

        /// <summary>A trip brings wood, so none starts while the wood store is full.</summary>
        public static bool CanStartTrip(ResourceWallet wallet) => !wallet.IsFull(ResourceType.Wood);
    }

    /// <summary>
    /// One store for all resources (no Unity code, testable outside Unity).
    /// Amounts are double. The store knows the limit of each resource, but it never cuts an amount down (a save may
    /// hold more): the sources of resources ask Free / IsFull and give no more than fits.
    /// </summary>
    public class ResourceWallet
    {
        /// <summary>A new resource is a new entry in ResourceType.</summary>
        public static readonly int TypeCount = Enum.GetValues(typeof(ResourceType)).Length;

        readonly double[] amounts = new double[TypeCount];

        /// <summary>Called when an amount changes.</summary>
        public event Action<ResourceType, double> Changed;

        /// <summary>Gives the limit of a resource (set by the session). Null = no limit.</summary>
        public Func<ResourceType, double> CapacityProvider;

        public double Capacity(ResourceType type) => CapacityProvider == null ? double.PositiveInfinity : CapacityProvider(type);

        /// <summary>How much still fits (0 when full or over the limit).</summary>
        public double Free(ResourceType type)
        {
            double free = Capacity(type) - amounts[(int)type];
            return free > Epsilon ? free : 0.0;
        }

        public bool IsFull(ResourceType type) => Free(type) <= 0.0;

        /// <summary>Adds only what fits and returns it.</summary>
        public double AddUpToLimit(ResourceType type, double amount)
        {
            if (double.IsNaN(amount) || amount <= 0.0) return 0.0;
            double added = Math.Min(amount, Free(type));
            if (added > 0.0) Add(type, added);
            return added;
        }

        const double Epsilon = 1e-6;

        public double Get(ResourceType type)
        {
            return amounts[(int)type];
        }

        public void Set(ResourceType type, double amount)
        {
            if (double.IsNaN(amount) || amount < 0.0) amount = 0.0;
            if (double.IsPositiveInfinity(amount)) amount = double.MaxValue;
            amounts[(int)type] = amount;
            Changed?.Invoke(type, amount);
        }

        public void Add(ResourceType type, double amount)
        {
            if (double.IsNaN(amount) || amount <= 0.0) return;
            double sum = amounts[(int)type] + amount;
            if (double.IsInfinity(sum)) sum = double.MaxValue;
            sum = Math.Round(sum, 6); // tolls are parts of one piece: no 199.99999999
            amounts[(int)type] = sum;
            Changed?.Invoke(type, sum);
        }

#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
        /// <summary>Adds the amount to every resource there is, up to its limit (debug tools).</summary>
        public void AddToAll(double amount)
        {
            for (int i = 0; i < TypeCount; i++) AddUpToLimit((ResourceType)i, amount);
        }
#endif

        public bool CanAfford(ResourceType type, double amount)
        {
            return !double.IsNaN(amount) && amount >= 0.0 && amounts[(int)type] >= amount;
        }

        /// <summary>Takes the amount away if there is enough. Returns false (and changes nothing) if not.</summary>
        public bool TrySpend(ResourceType type, double amount)
        {
            if (!CanAfford(type, amount)) return false;
            if (amount == 0.0) return true;
            amounts[(int)type] = Math.Round(amounts[(int)type] - amount, 6);
            Changed?.Invoke(type, amounts[(int)type]);
            return true;
        }
    }
}

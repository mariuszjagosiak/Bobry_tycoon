using System;

namespace BeaverTown
{
    public enum ResourceType { Wood = 0, Acorns = 1, Nuts = 2 }

    /// <summary>
    /// One store for all resources (no Unity code, testable outside Unity).
    /// Amounts are double, with no upper limit (only NaN and negative amounts are refused).
    /// </summary>
    public class ResourceWallet
    {
        public const int TypeCount = 3;

        readonly double[] amounts = new double[TypeCount];

        /// <summary>Called when an amount changes.</summary>
        public event Action<ResourceType, double> Changed;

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
            amounts[(int)type] = sum;
            Changed?.Invoke(type, sum);
        }

        public bool CanAfford(ResourceType type, double amount)
        {
            return !double.IsNaN(amount) && amount >= 0.0 && amounts[(int)type] >= amount;
        }

        /// <summary>Takes the amount away if there is enough. Returns false (and changes nothing) if not.</summary>
        public bool TrySpend(ResourceType type, double amount)
        {
            if (!CanAfford(type, amount)) return false;
            if (amount == 0.0) return true;
            amounts[(int)type] -= amount;
            Changed?.Invoke(type, amounts[(int)type]);
            return true;
        }
    }
}

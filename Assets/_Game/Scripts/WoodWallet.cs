using System;

namespace BeaverTown
{
    /// <summary>Holds the amount of wood. Uses double, so it practically never overflows.</summary>
    public class WoodWallet
    {
        public double Wood { get; private set; }

        /// <summary>Called every time the amount changes.</summary>
        public event Action<double> Changed;

        public void Add(double amount)
        {
            if (double.IsNaN(amount) || amount <= 0.0) return;
            Wood += amount;
            Changed?.Invoke(Wood);
        }
    }
}

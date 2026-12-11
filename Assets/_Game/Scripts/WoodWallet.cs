using System;
using UnityEngine;

namespace BeaverTown
{
    /// <summary>Holds the amount of wood. Uses double, so it practically never overflows.</summary>
    public class WoodWallet : MonoBehaviour
    {
        /// <summary>Current amount of wood.</summary>
        public double Wood { get; private set; }

        /// <summary>Called every time the amount changes.</summary>
        public event Action<double> Changed;

        /// <summary>Sets the amount directly (used when loading a save).</summary>
        public void SetWood(double amount)
        {
            if (double.IsNaN(amount) || amount < 0.0) amount = 0.0;
            Wood = amount;
            Changed?.Invoke(Wood);
        }

        public void Add(double amount)
        {
            if (double.IsNaN(amount) || amount <= 0.0) return;
            Wood += amount;
            Changed?.Invoke(Wood);
        }
    }
}

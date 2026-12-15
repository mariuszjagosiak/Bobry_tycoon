using System;
using UnityEngine;

namespace BeaverTown
{
    /// <summary>
    /// The resource store of the game (wood, clay, nuts, ...) as a component. It is built on ResourceWallet.
    /// The old wood members (Wood, Changed, SetWood, Add) still work as before.
    /// </summary>
    public class WoodWallet : MonoBehaviour
    {
        ResourceWallet store;

        /// <summary>The shared store of all resources.</summary>
        public ResourceWallet Store
        {
            get
            {
                if (store == null)
                {
                    store = new ResourceWallet();
                    store.Changed += OnStoreChanged;
                }
                return store;
            }
        }

        /// <summary>Current amount of wood.</summary>
        public double Wood => Store.Get(ResourceType.Wood);

        /// <summary>Called every time the amount of WOOD changes.</summary>
        public event Action<double> Changed;

        /// <summary>Called every time any resource changes.</summary>
        public event Action<ResourceType, double> ResourceChanged;

        void OnStoreChanged(ResourceType type, double amount)
        {
            ResourceChanged?.Invoke(type, amount);
            if (type == ResourceType.Wood) Changed?.Invoke(amount);
        }

        /// <summary>Sets the amount of wood directly (used when loading a save).</summary>
        public void SetWood(double amount)
        {
            Store.Set(ResourceType.Wood, amount);
        }

        public void Add(double amount)
        {
            Store.Add(ResourceType.Wood, amount);
        }
    }
}

using System;
using System.Collections.Generic;

namespace BeaverTown
{
    /// <summary>
    /// The order board: a few slots, each with an order or waiting for a new one (no Unity code, testable
    /// outside Unity). Times are UTC seconds. The random numbers come from the Random you give, so tests can use a seed.
    /// </summary>
    public class OrderBoard
    {
        public readonly List<OrderSlot> Slots = new List<OrderSlot>();

        /// <summary>Builds the board from saved slots. Missing slots are empty (they get an order at once).</summary>
        public static OrderBoard FromSave(IList<OrderSlot> saved, int slotCount)
        {
            var board = new OrderBoard();
            for (int i = 0; i < Math.Max(0, slotCount); i++)
            {
                OrderSlot source = saved != null && i < saved.Count ? saved[i] : null;
                var slot = new OrderSlot { slot = i };
                if (source != null)
                {
                    slot.templateId = source.templateId ?? "";
                    slot.animal = source.animal ?? "";
                    slot.boosted = source.boosted;
                    slot.requirements = new List<OrderRequirement>();
                    foreach (OrderRequirement r in source.requirements ?? new List<OrderRequirement>())
                        slot.requirements.Add(new OrderRequirement { resource = r.resource, amount = r.amount });
                    slot.xpReward = source.xpReward;
                    foreach (OrderRequirement r in source.rewards ?? new List<OrderRequirement>())
                        slot.rewards.Add(new OrderRequirement { resource = r.resource, amount = r.amount });
                    slot.state = source.state;
                    slot.waitEndUtc = source.waitEndUtc;
                    slot.waitTotalSeconds = source.waitTotalSeconds;
                    // An "Active" slot without requirements is broken: make it empty.
                    if (slot.state == OrderState.Active && slot.requirements.Count == 0) Empty(slot, 0, 0);
                }
                board.Slots.Add(slot);
            }
            return board;
        }

        /// <summary>The first save version with animal orders.</summary>
        public const int AnimalOrdersVersion = 9;

        /// <summary>The board of a save. Orders from before the animal orders are replaced by new ones at once.</summary>
        public static OrderBoard FromData(SaveData data, int slotCount) =>
            FromSave(data != null && data.version >= AnimalOrdersVersion ? data.orders : null, slotCount);

        /// <summary>
        /// Animal orders: slot i belongs to species i, so at most one order of each animal. A slot whose waiting
        /// is over gets one order (never more, however long the game was closed) if a bridge of the needed level
        /// stands; an order stays until it is delivered or skipped. Returns true if anything changed.
        /// </summary>
        public bool RefillAnimals(long nowUtc, AnimalOrderRules rules, int playerLevel, int bridgeLevel,
                                  Func<ResourceType, double> limit, Random rng)
        {
            bool changed = false;
            for (int i = 0; i < Slots.Count && i < rules.Species.Count; i++)
            {
                OrderSlot slot = Slots[i];
                OrderSpecies species = rules.Species[i];
                if (slot.state == OrderState.Active && slot.animal != species.animal)
                {
                    Empty(slot, 0, 0); // not an order of this animal
                    changed = true;
                }
                if (slot.state != OrderState.Waiting || slot.waitEndUtc > nowUtc || bridgeLevel < species.bridgeLevel) continue;
                if (rules.Payments.Count == 0 || species.gives.Count == 0) continue;

                OrderPayment payment = rules.Payments[rng.Next(rules.Payments.Count)];
                ResourceType get = species.gives[rng.Next(species.gives.Count)];
                double amount = rules.Amount(payment, playerLevel, limit(payment.resource));
                double reward = rules.Reward(payment.resource, amount, get, limit(get));
                if (amount < 1.0 || reward < 1.0) continue;

                Empty(slot, 0, 0);
                slot.state = OrderState.Active;
                slot.animal = species.animal;
                slot.requirements.Add(new OrderRequirement { resource = payment.resource, amount = amount });
                slot.rewards.Add(new OrderRequirement { resource = get, amount = reward });
                slot.xpReward = rules.Xp(playerLevel);
                changed = true;
            }
            return changed;
        }

        /// <summary>An ad: the remaining waiting is multiplied by factor (0..1), once per waiting.</summary>
        public bool TryBoost(int index, double nowUtc, double factor)
        {
            if (index < 0 || index >= Slots.Count) return false;
            OrderSlot slot = Slots[index];
            double remaining = WaitRemaining(slot, nowUtc);
            if (slot.boosted || remaining <= 0.0) return false;
            slot.waitEndUtc = (long)Math.Ceiling(nowUtc + remaining * Math.Min(1.0, Math.Max(0.0, factor)));
            slot.boosted = true;
            return true;
        }

        public List<OrderSlot> ToSave()
        {
            return OrderBoard.FromSave(Slots, Slots.Count).Slots;
        }

        static void Empty(OrderSlot slot, long waitEndUtc, long waitTotal)
        {
            slot.state = OrderState.Waiting;
            slot.templateId = "";
            slot.animal = "";
            slot.boosted = false;
            slot.requirements = new List<OrderRequirement>();
            slot.xpReward = 0.0;
            slot.rewards = new List<OrderRequirement>();
            slot.waitEndUtc = waitEndUtc;
            slot.waitTotalSeconds = waitTotal;
        }

        static bool Eligible(OrderTemplate t, OrderContext ctx)
        {
            return t != null && !string.IsNullOrEmpty(t.id) && t.requirements != null && t.requirements.Count > 0
                   && t.minLevel <= ctx.Level && (!t.requiresDam || ctx.DamBuilt)
                   && (!t.requiresLogDam || ctx.LogDamBuilt);
        }

        /// <summary>
        /// Gives an order to every slot whose waiting is over (an empty new slot has no waiting).
        /// Never gives the same template as another active slot, if there is anything else to choose from.
        /// Returns true if anything changed.
        /// </summary>
        public bool Refill(long nowUtc, IList<OrderTemplate> templates, OrderContext ctx, Random rng, double refillSeconds)
        {
            bool changed = false;
            foreach (OrderSlot slot in Slots)
            {
                if (slot.state != OrderState.Waiting || slot.waitEndUtc > nowUtc) continue;

                OrderTemplate chosen = Draw(slot, templates, ctx, rng);
                if (chosen != null)
                {
                    slot.state = OrderState.Active;
                    slot.templateId = chosen.id;
                    slot.xpReward = chosen.xpReward;
                    slot.rewards = new List<OrderRequirement>();
                    foreach (OrderRequirement r in chosen.rewards ?? new List<OrderRequirement>())
                        slot.rewards.Add(new OrderRequirement { resource = r.resource, amount = r.amount });
                    slot.requirements = new List<OrderRequirement>();
                    foreach (OrderRequirement r in chosen.requirements)
                        slot.requirements.Add(new OrderRequirement { resource = r.resource, amount = r.amount });
                    slot.waitEndUtc = 0;
                    slot.waitTotalSeconds = 0;
                }
                else
                {
                    // Nothing can be drawn now (for example no templates): try again later.
                    long wait = (long)Math.Ceiling(Math.Max(1.0, refillSeconds));
                    slot.waitEndUtc = nowUtc + wait;
                    slot.waitTotalSeconds = wait;
                }
                changed = true;
            }
            return changed;
        }

        OrderTemplate Draw(OrderSlot forSlot, IList<OrderTemplate> templates, OrderContext ctx, Random rng)
        {
            var all = new List<OrderTemplate>();
            foreach (OrderTemplate t in templates ?? new List<OrderTemplate>())
            {
                if (Eligible(t, ctx)) all.Add(t);
            }
            if (all.Count == 0) return null;

            var free = new List<OrderTemplate>();
            foreach (OrderTemplate t in all)
            {
                bool used = false;
                foreach (OrderSlot other in Slots)
                {
                    if (other != forSlot && other.state == OrderState.Active && other.templateId == t.id) used = true;
                }
                if (!used) free.Add(t);
            }

            List<OrderTemplate> pool = free.Count > 0 ? free : all; // duplicates only if nothing else is left
            return pool[rng.Next(pool.Count)];
        }

        /// <summary>Enough of everything, and the resources given back fit.</summary>
        public bool CanDeliver(int index, ResourceWallet wallet) => HasEnough(index, wallet) && RewardFits(index, wallet);

        /// <summary>The resources of the reward fit after the cost is taken (xp has no limit).</summary>
        public bool RewardFits(int index, ResourceWallet wallet)
        {
            if (index < 0 || index >= Slots.Count) return false;
            var cost = new double[ResourceWallet.TypeCount];
            var reward = new double[ResourceWallet.TypeCount];
            foreach (OrderRequirement r in Slots[index].requirements) cost[(int)r.resource] += r.amount;
            foreach (OrderRequirement r in Slots[index].rewards) reward[(int)r.resource] += r.amount;
            for (int i = 0; i < reward.Length; i++)
            {
                var type = (ResourceType)i;
                if (reward[i] > 0.0 && wallet.Get(type) - cost[i] + reward[i] > wallet.Capacity(type) + 1e-6) return false;
            }
            return true;
        }

        public bool HasEnough(int index, ResourceWallet wallet)
        {
            if (index < 0 || index >= Slots.Count) return false;
            OrderSlot slot = Slots[index];
            if (slot.state != OrderState.Active || slot.requirements.Count == 0) return false;

            // The same resource may be listed twice: add up what is needed.
            var needed = new double[ResourceWallet.TypeCount];
            foreach (OrderRequirement r in slot.requirements) needed[(int)r.resource] += r.amount;
            for (int i = 0; i < needed.Length; i++)
            {
                if (needed[i] > 0.0 && !wallet.CanAfford((ResourceType)i, needed[i])) return false;
            }
            return true;
        }

        /// <summary>How many orders can be delivered right now.</summary>
        public int ReadyCount(ResourceWallet wallet)
        {
            int ready = 0;
            for (int i = 0; i < Slots.Count; i++)
            {
                if (CanDeliver(i, wallet)) ready++;
            }
            return ready;
        }

        /// <summary>
        /// Delivers an order: takes the resources, gives back its xp reward (the caller adds it to the player),
        /// and the slot waits refillSeconds for a new order. Nothing changes if it fails.
        /// </summary>
        public bool TryDeliver(int index, ResourceWallet wallet, long nowUtc, double refillSeconds,
                               out double xpReward, out string error)
        {
            xpReward = 0.0;
            error = null;
            if (index < 0 || index >= Slots.Count) { error = "no such order"; return false; }
            OrderSlot slot = Slots[index];
            if (slot.state != OrderState.Active) { error = "there is no order in this slot"; return false; }
            if (!HasEnough(index, wallet)) { error = "not enough resources"; return false; }
            if (!RewardFits(index, wallet)) { error = "storage full"; return false; }

            foreach (OrderRequirement r in slot.requirements) wallet.TrySpend(r.resource, r.amount);
            foreach (OrderRequirement r in slot.rewards) wallet.Add(r.resource, r.amount);
            xpReward = slot.xpReward;
            long wait = (long)Math.Ceiling(Math.Max(0.0, refillSeconds));
            Empty(slot, nowUtc + wait, wait);
            return true;
        }

        /// <summary>Throws an order away. The slot waits cooldownSeconds for a new one.</summary>
        public bool TrySkip(int index, long nowUtc, double cooldownSeconds, out string error)
        {
            error = null;
            if (index < 0 || index >= Slots.Count) { error = "no such order"; return false; }
            if (Slots[index].state != OrderState.Active) { error = "there is no order in this slot"; return false; }

            long wait = (long)Math.Ceiling(Math.Max(0.0, cooldownSeconds));
            Empty(Slots[index], nowUtc + wait, wait);
            return true;
        }

        /// <summary>Seconds until a waiting slot gets a new order (never more than the wait it was given).</summary>
        public static double WaitRemaining(OrderSlot slot, double nowUtc)
        {
            if (slot.state != OrderState.Waiting) return 0.0;
            double remaining = slot.waitEndUtc - nowUtc;
            if (remaining < 0.0) remaining = 0.0;
            if (remaining > slot.waitTotalSeconds) remaining = Math.Max(0, slot.waitTotalSeconds);
            return remaining;
        }

        /// <summary>Moves the end of every waiting later (a long absence counts only partly).</summary>
        public void Delay(long seconds)
        {
            if (seconds <= 0) return;
            foreach (OrderSlot slot in Slots)
                if (slot.state == OrderState.Waiting && slot.waitEndUtc > 0) slot.waitEndUtc += seconds;
        }

        /// <summary>A clock set back must not make a wait longer than it was meant to be. True if something changed.</summary>
        public bool NormalizeClock(double nowUtc)
        {
            bool changed = false;
            foreach (OrderSlot slot in Slots)
            {
                if (slot.state == OrderState.Waiting && slot.waitEndUtc - nowUtc > slot.waitTotalSeconds)
                {
                    slot.waitEndUtc = (long)Math.Ceiling(nowUtc + Math.Max(0, slot.waitTotalSeconds));
                    changed = true;
                }
            }
            return changed;
        }
    }
}

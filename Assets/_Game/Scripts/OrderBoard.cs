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

        /// <summary>The UTC day (days since 1970) of the last daily order.</summary>
        public long DailyDay { get; private set; }

        public static long DayOf(double utcSeconds) => (long)Math.Floor(utcSeconds / 86400.0);

        /// <summary>The order of a slot, or null.</summary>
        public OrderSlot At(int index) => index >= 0 && index < Slots.Count ? Slots[index] : null;

        /// <summary>The orders the window shows: all slots (none before there is a bridge).</summary>
        public List<int> Shown(int bridgeLevel)
        {
            var shown = new List<int>();
            if (bridgeLevel < 1) return shown;
            for (int i = 0; i < Slots.Count; i++) shown.Add(i);
            return shown;
        }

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
                    slot.daily = source.daily;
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

        /// <summary>The first save version whose orders are kept.</summary>
        public const int OrdersVersion = 11;
        /// <summary>The first save version with the daily order in one of the slots (before: a fourth one).</summary>
        public const int DailyInSlotVersion = 12;

        /// <summary>The board of a save. Orders of an older version are replaced by new ones at once.</summary>
        public static OrderBoard FromData(SaveData data, int slotCount)
        {
            bool current = data != null && data.version >= OrdersVersion;
            OrderBoard board = FromSave(current ? data.orders : null, slotCount);
            if (!current) return board;
            board.DailyDay = data.dailyDay;

            // An unfinished daily order of the fourth slot moves into a waiting one. Without such a slot a new
            // daily order is drawn today.
            OrderSlot old = data.daily;
            if (data.version < DailyInSlotVersion && old != null && old.state == OrderState.Active && old.requirements.Count > 0)
            {
                int free = board.Slots.FindIndex(s => s.state == OrderState.Waiting);
                if (free < 0) board.DailyDay = 0;
                else
                {
                    OrderSlot moved = FromSave(new[] { old }, 1).Slots[0];
                    moved.slot = free;
                    moved.daily = true;
                    board.Slots[free] = moved;
                }
            }
            return board;
        }

        /// <summary>Puts the orders into the save.</summary>
        public void WriteTo(SaveData data)
        {
            data.orders = ToSave();
            data.dailyDay = DailyDay;
            data.daily = null; // only old saves have it
        }

        static List<OrderSpecies> Unlocked(AnimalOrderRules rules, int bridgeLevel)
        {
            var unlocked = new List<OrderSpecies>();
            foreach (OrderSpecies s in rules.Species)
                if (bridgeLevel >= s.bridgeLevel && s.gives.Count > 0) unlocked.Add(s);
            return unlocked;
        }

        /// <summary>
        /// Animal orders: a slot whose waiting is over gets one order (never more, however long the game was
        /// closed) of any animal that a bridge of the needed level lets in (the same animal may be in several
        /// slots); an order stays until it is delivered or skipped. Returns true if anything changed.
        /// </summary>
        public bool RefillAnimals(long nowUtc, AnimalOrderRules rules, int playerLevel, int bridgeLevel,
                                  Func<ResourceType, double> limit, Random rng)
        {
            bool changed = false;
            List<OrderSpecies> unlocked = Unlocked(rules, bridgeLevel);
            foreach (OrderSlot slot in Slots)
            {
                if (slot.state == OrderState.Active && !slot.daily && !Known(rules, slot.animal))
                {
                    Empty(slot, 0, 0); // not an order of an animal
                    changed = true;
                }
                if (slot.state != OrderState.Waiting || slot.waitEndUtc > nowUtc) continue;
                if (rules.Payments.Count == 0 || unlocked.Count == 0) continue;

                OrderSpecies species = Draw(slot, unlocked, rules.RepeatWeight, rng);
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

        // An animal that asks in another slot already is less likely (with one kind only it does not matter).
        OrderSpecies Draw(OrderSlot forSlot, List<OrderSpecies> unlocked, double repeatWeight, Random rng)
        {
            var weights = new double[unlocked.Count];
            double total = 0.0;
            for (int i = 0; i < unlocked.Count; i++)
            {
                weights[i] = 1.0;
                foreach (OrderSlot other in Slots)
                    if (other != forSlot && other.state == OrderState.Active && ("+" + other.animal + "+").Contains("+" + unlocked[i].animal + "+"))
                        weights[i] = Math.Max(0.0, repeatWeight);
                total += weights[i];
            }
            if (total <= 0.0) return unlocked[rng.Next(unlocked.Count)];
            double pick = rng.NextDouble() * total;
            for (int i = 0; i < unlocked.Count; i++)
            {
                pick -= weights[i];
                if (pick < 0.0) return unlocked[i];
            }
            return unlocked[unlocked.Count - 1];
        }

        static bool Known(AnimalOrderRules rules, string animal)
        {
            foreach (OrderSpecies s in rules.Species)
                if (s.animal == animal) return true;
            return false;
        }

        /// <summary>
        /// Once per UTC day, as soon as two kinds of animals can come: one slot gets an order of two or more of
        /// them together. An unfinished one of an earlier day is replaced; else a waiting slot is taken, else
        /// any of the orders. After it is delivered or skipped the slot is a usual one again. True = changed.
        /// </summary>
        public bool RefillDaily(double nowUtc, AnimalOrderRules rules, int playerLevel, int bridgeLevel,
                                Func<ResourceType, double> limit, Random rng)
        {
            long day = DayOf(nowUtc);
            List<OrderSpecies> pool = Unlocked(rules, bridgeLevel);
            if (day <= DailyDay || pool.Count < 2) return false;
            double wood = rules.DailyWood(playerLevel, limit(ResourceType.Wood));
            if (wood < 1.0) return false;

            // Which animals come: two or more, kept in the order of the list.
            int count = 2 + rng.Next(pool.Count - 1);
            while (pool.Count > count) pool.RemoveAt(rng.Next(pool.Count));

            var order = new OrderSlot { daily = true, state = OrderState.Active, xpReward = rules.DailyXp(playerLevel) };
            order.requirements.Add(new OrderRequirement { resource = ResourceType.Wood, amount = wood });
            var names = new List<string>();
            foreach (OrderSpecies species in pool)
            {
                ResourceType get = species.gives[rng.Next(species.gives.Count)];
                double reward = rules.DailyReward(wood, pool.Count, get, limit(get));
                if (reward < 1.0) return false;
                names.Add(species.animal);
                order.rewards.Add(new OrderRequirement { resource = get, amount = reward });
            }
            order.animal = string.Join("+", names.ToArray());
            int place = DailyPlace(rng);
            if (place < 0) return false;
            order.slot = place;
            Slots[place] = order;
            DailyDay = day;
            return true;
        }

        int DailyPlace(Random rng)
        {
            int old = Slots.FindIndex(s => s.daily);
            if (old >= 0) return old;
            // Of the waiting slots the one that would wait longest.
            int waiting = -1;
            for (int i = 0; i < Slots.Count; i++)
                if (Slots[i].state == OrderState.Waiting && (waiting < 0 || Slots[i].waitEndUtc > Slots[waiting].waitEndUtc)) waiting = i;
            if (waiting >= 0) return waiting;
            return Slots.Count > 0 ? rng.Next(Slots.Count) : -1;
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
            slot.daily = false;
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
            if (At(index) == null) return false;
            var cost = new double[ResourceWallet.TypeCount];
            var reward = new double[ResourceWallet.TypeCount];
            foreach (OrderRequirement r in At(index).requirements) cost[(int)r.resource] += r.amount;
            foreach (OrderRequirement r in At(index).rewards) reward[(int)r.resource] += r.amount;
            for (int i = 0; i < reward.Length; i++)
            {
                var type = (ResourceType)i;
                if (reward[i] > 0.0 && wallet.Get(type) - cost[i] + reward[i] > wallet.Capacity(type) + 1e-6) return false;
            }
            return true;
        }

        public bool HasEnough(int index, ResourceWallet wallet)
        {
            OrderSlot slot = At(index);
            if (slot == null || slot.state != OrderState.Active || slot.requirements.Count == 0) return false;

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
            OrderSlot slot = At(index);
            if (slot == null) { error = "no such order"; return false; }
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
            OrderSlot slot = At(index);
            if (slot == null) { error = "no such order"; return false; }
            if (slot.state != OrderState.Active) { error = "there is no order in this slot"; return false; }

            long wait = (long)Math.Ceiling(Math.Max(0.0, cooldownSeconds));
            Empty(slot, nowUtc + wait, wait);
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

using System;
using System.Collections.Generic;

namespace BeaverTown
{
    public enum OrderState { Active = 0, Waiting = 1 }

    /// <summary>One thing an order wants: an amount of one resource.</summary>
    [Serializable]
    public class OrderRequirement
    {
        public ResourceType resource;
        public double amount;
    }

    /// <summary>A kind of order the game can draw. Lives in GameBalance, so it can be changed without code.</summary>
    [Serializable]
    public class OrderTemplate
    {
        public string id = "";
        public List<OrderRequirement> requirements = new List<OrderRequirement>();
        public double xpReward;
        /// <summary>Resources given for the order (none in the built-in list). They must fit in the store.</summary>
        public List<OrderRequirement> rewards = new List<OrderRequirement>();
        /// <summary>The player needs at least this level to get this order.</summary>
        public int minLevel = 1;
        /// <summary>True: only after the Twig Dam is built (orders with acorns and nuts).</summary>
        public bool requiresDam;
        /// <summary>True: only after the Log Dam is built (orders with apples, mushrooms and carrots).</summary>
        public bool requiresLogDam;
    }

    /// <summary>One place on the order board. An empty slot is a Waiting slot.</summary>
    [Serializable]
    public class OrderSlot
    {
        public int slot;
        public string templateId = "";
        /// <summary>The animal that asks (empty for an order from before the animal orders).</summary>
        public string animal = "";
        /// <summary>The order in this slot is the daily one of several animals (joined with "+").</summary>
        public bool daily;
        /// <summary>The waiting was already shortened with an ad.</summary>
        public bool boosted;
        public List<OrderRequirement> requirements = new List<OrderRequirement>();
        public double xpReward;
        public List<OrderRequirement> rewards = new List<OrderRequirement>();
        public OrderState state = OrderState.Waiting;
        /// <summary>UTC seconds when the waiting is over (while Waiting).</summary>
        public long waitEndUtc;
        /// <summary>How long this waiting was meant to be (a clock set back cannot make it longer).</summary>
        public long waitTotalSeconds;
    }

    /// <summary>An animal that places orders: from which bridge level on, and what it gives.</summary>
    [Serializable]
    public class OrderSpecies
    {
        public string animal = "";
        public int bridgeLevel = 1;
        public List<ResourceType> gives = new List<ResourceType>();

        public OrderSpecies() { }

        public OrderSpecies(string animal, int bridgeLevel, params ResourceType[] gives)
        {
            this.animal = animal;
            this.bridgeLevel = bridgeLevel;
            this.gives = new List<ResourceType>(gives);
        }
    }

    /// <summary>A resource the animals ask for. A future one is one more entry.</summary>
    [Serializable]
    public class OrderPayment
    {
        public ResourceType resource;
        /// <summary>How much at player level 1.</summary>
        public double baseAmount = 20;
    }

    /// <summary>The numbers of the animal orders (from GameBalance; no Unity code).</summary>
    public class AnimalOrderRules
    {
        public IList<OrderSpecies> Species = DefaultSpecies();
        public IList<OrderPayment> Payments = DefaultPayments();
        public MarketRates Rates = new MarketRates();
        public double RewardFactor = 0.85, AmountPerLevel = 0.08, XpBase = 10, XpPerLevel = 0.05;
        public double CooldownSeconds = 1200, CooldownPerLevel = 1200, CooldownMax = 14400;
        /// <summary>The daily order of two or more animals: wood at level 1, and its xp as a multiple of a usual order.</summary>
        public double DailyAmount = 120, DailyXpFactor = 3;
        /// <summary>How likely an animal that already asks in another slot is, against 1 for the others.</summary>
        public double RepeatWeight = 0.25;

        public static List<OrderSpecies> DefaultSpecies() => new List<OrderSpecies>
        {
            new OrderSpecies("mouse", 1, ResourceType.Acorns),
            new OrderSpecies("squirrel", 1, ResourceType.Nuts),
            new OrderSpecies("hedgehog", 3, ResourceType.Apples, ResourceType.Mushrooms, ResourceType.Carrots)
        };

        public static List<OrderPayment> DefaultPayments() =>
            new List<OrderPayment> { new OrderPayment { resource = ResourceType.Wood, baseAmount = 20 } };

        static double Grown(double baseValue, double perLevel, int level) => baseValue * (1.0 + perLevel * (Math.Max(1, level) - 1));

        static double Rounded(double value) => Math.Round(value + 1e-9, MidpointRounding.AwayFromZero);

        static double AtMost(double value, double limit) => Math.Max(0.0, Math.Min(value, Math.Floor(limit)));

        /// <summary>How much the animal asks for, never more than the store holds.</summary>
        public double Amount(OrderPayment payment, int level, double limit) =>
            AtMost(Rounded(Grown(payment.baseAmount, AmountPerLevel, level)), limit);

        /// <summary>What it gives back: RewardFactor of the value of what it got, rounded down, at least 1, at most the limit.</summary>
        public double Reward(ResourceType give, double amount, ResourceType get, double limit)
        {
            double value = Rates.Value(get);
            if (value <= 0.0 || Rates.Value(give) <= 0.0) return 0.0;
            return AtMost(Math.Max(1.0, Math.Floor(RewardFactor * amount * Rates.Value(give) / value + 1e-9)), limit);
        }

        /// <summary>The wood of the daily order, never more than the store holds.</summary>
        public double DailyWood(int level, double limit) => AtMost(Rounded(Grown(DailyAmount, AmountPerLevel, level)), limit);

        /// <summary>One of the rewards of the daily order: RewardFactor of the value of the wood, shared equally between the animals.</summary>
        public double DailyReward(double wood, int animals, ResourceType get, double limit)
        {
            double value = Rates.Value(get);
            if (value <= 0.0 || animals < 1) return 0.0;
            return AtMost(Math.Max(1.0, Math.Floor(RewardFactor * wood * Rates.Value(ResourceType.Wood) / animals / value + 1e-9)), limit);
        }

        public double DailyXp(int level) => DailyXpFactor * Xp(level);

        public double Xp(int level) => Rounded(Grown(XpBase, XpPerLevel, level));

        /// <summary>Seconds until the next order of an animal, after a delivery or a skip.</summary>
        public double Cooldown(int level) => Math.Min(CooldownMax, CooldownSeconds + CooldownPerLevel * (Math.Max(1, level) - 1));
    }

    /// <summary>What decides which orders can be drawn.</summary>
    public struct OrderContext
    {
        public int Level;
        public bool DamBuilt;
        public bool LogDamBuilt;
    }

    /// <summary>The starting order templates (used when GameBalance has none).</summary>
    public static class OrderDefaults
    {
        static OrderTemplate T(string id, double xp, int minLevel, bool dam, params object[] req)
        {
            var t = new OrderTemplate { id = id, xpReward = xp, minLevel = minLevel, requiresDam = dam };
            for (int i = 0; i < req.Length; i += 2)
                t.requirements.Add(new OrderRequirement { resource = (ResourceType)req[i], amount = Convert.ToDouble(req[i + 1]) });
            return t;
        }

        public static List<OrderTemplate> Templates()
        {
            return new List<OrderTemplate>
            {
                T("wood_20", 10, 1, false, ResourceType.Wood, 20),
                T("wood_40", 22, 1, false, ResourceType.Wood, 40),
                T("wood_80", 50, 2, false, ResourceType.Wood, 80),
                T("acorns_5", 15, 1, true, ResourceType.Acorns, 5),
                T("nuts_5", 15, 1, true, ResourceType.Nuts, 5),
                T("wood_30_acorns_5", 35, 2, true, ResourceType.Wood, 30, ResourceType.Acorns, 5),
                T("acorns_10_nuts_10", 45, 3, true, ResourceType.Acorns, 10, ResourceType.Nuts, 10),
                L("apples_10", 40, ResourceType.Apples, 10),
                L("mushrooms_10", 40, ResourceType.Mushrooms, 10),
                L("carrots_10", 40, ResourceType.Carrots, 10),
                L("apples_5_carrots_5", 60, ResourceType.Apples, 5, ResourceType.Carrots, 5),
                T("wood_150", 90, 3, false, ResourceType.Wood, 150),
            };
        }

        static OrderTemplate L(string id, double xp, params object[] req)
        {
            OrderTemplate t = T(id, xp, 3, false, req);
            t.requiresLogDam = true;
            return t;
        }

        public static double[] Thresholds()
        {
            return new double[] { 100, 300, 700, 1400 };
        }
    }
}

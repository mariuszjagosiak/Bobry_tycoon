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
        public List<OrderRequirement> requirements = new List<OrderRequirement>();
        public double xpReward;
        public List<OrderRequirement> rewards = new List<OrderRequirement>();
        public OrderState state = OrderState.Waiting;
        /// <summary>UTC seconds when the waiting is over (while Waiting).</summary>
        public long waitEndUtc;
        /// <summary>How long this waiting was meant to be (a clock set back cannot make it longer).</summary>
        public long waitTotalSeconds;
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

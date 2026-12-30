using System;
using System.Collections.Generic;

namespace BeaverTown
{
    // The Forester's Nursery: a building with levels at the edge of the forest. No Unity code, so it can be tested outside Unity.

    /// <summary>The saved state of the Forester's Nursery (version 15). Level 0 = not built: the trips to the forest are as without it.</summary>
    [Serializable]
    public class ForesterData : BuildingData
    {
        /// <summary>UTC seconds; 0 = nothing is being built.</summary>
        public long buildEndUtc;
        public long buildTotalSeconds;

        public bool Working => targetLevel > level;

        public ForesterData CopyData()
        {
            var copy = (ForesterData)MemberwiseClone();
            copy.CopyTasks();
            return copy;
        }
    }

    /// <summary>The numbers of the levels (from GameBalance): place 0 is level 1. The shortest list says how many levels there are.</summary>
    public class ForesterRules
    {
        public IList<int> Workplaces;
        public IList<double> WoodFactors;
        public IList<double> TimeFactors;
        public IList<int> PlayerLevels;
        public IList<double> WoodCosts;
        public IList<double> ClayCosts;
        public IList<double> BuildSeconds;
        public double MaxBuildSeconds = double.MaxValue;

        public int MaxLevel => Math.Min(Math.Min(Math.Min(Workplaces.Count, WoodFactors.Count), Math.Min(TimeFactors.Count, PlayerLevels.Count)),
                                        Math.Min(Math.Min(WoodCosts.Count, ClayCosts.Count), BuildSeconds.Count));

        public bool Has(int level) => level >= 1 && level <= MaxLevel;

        /// <summary>What the level costs (building it, or the upgrade to it). A cost of 0 is left out.</summary>
        public List<OrderRequirement> Cost(int level)
        {
            var cost = new List<OrderRequirement>();
            if (!Has(level)) return cost;
            if (WoodCosts[level - 1] > 0) cost.Add(new OrderRequirement { resource = ResourceType.Wood, amount = WoodCosts[level - 1] });
            if (ClayCosts[level - 1] > 0) cost.Add(new OrderRequirement { resource = ResourceType.Clay, amount = ClayCosts[level - 1] });
            return cost;
        }

        public long Seconds(int level) => Has(level) ? Math.Max(1L, (long)Math.Round(Math.Min(BuildSeconds[level - 1], MaxBuildSeconds))) : 0L;
    }

    public static class ForesterLogic
    {
        /// <summary>The picture (1 to 3) of a level: levels 1-2, 3-4 and 5.</summary>
        public const int Pictures = 3;
        public static int Picture(int level) => level >= 5 ? 3 : level >= 3 ? 2 : 1;

        /// <summary>The file of a picture in Resources/Art/Smooth (the same names as in ArtSource).</summary>
        public static string PictureFile(int picture) => picture == 1 ? "forester_hut" : "forester_hut_" + picture;

        /// <summary>A saved level above the highest one stays in the file, but counts as the highest.</summary>
        static int Counted(ForesterData data, ForesterRules rules) => Math.Min(data.level, rules.MaxLevel);

        // ---- building ----

        /// <summary>The level that can be built next (0 = there is none).</summary>
        public static int Next(ForesterData data, ForesterRules rules) => rules.Has(data.level + 1) ? data.level + 1 : 0;

        /// <summary>Why the next level cannot be started now (null = it can).</summary>
        public static string WhyNot(ForesterData data, ForesterRules rules, ResourceWallet wallet, int playerLevel)
        {
            if (data.Working) return "building";
            int next = Next(data, rules);
            if (next == 0) return "highest level";
            if (playerLevel < rules.PlayerLevels[next - 1]) return "player level";
            foreach (OrderRequirement c in rules.Cost(next))
                if (!wallet.CanAfford(c.resource, c.amount)) return "resources";
            return null;
        }

        public static bool TryStart(ForesterData data, ForesterRules rules, ResourceWallet wallet, int playerLevel, long nowUtc, out string error)
        {
            error = WhyNot(data, rules, wallet, playerLevel);
            if (error != null) return false;
            int next = Next(data, rules);
            foreach (OrderRequirement c in rules.Cost(next)) wallet.TrySpend(c.resource, c.amount);
            data.PauseTasks(nowUtc);
            data.targetLevel = next;
            data.buildTotalSeconds = rules.Seconds(next);
            data.buildEndUtc = nowUtc + data.buildTotalSeconds;
            return true;
        }

        public static double Remaining(ForesterData data, double nowUtc) =>
            data.Working ? Math.Max(0.0, Math.Min(data.buildTotalSeconds, data.buildEndUtc - nowUtc)) : 0.0;

        /// <summary>Finishes the level when it is due. mayCollect: asked with the length of the work (long timers need the network).</summary>
        public static bool Finish(ForesterData data, double nowUtc, Predicate<long> mayCollect = null)
        {
            if (!data.Working) return false;
            // A clock that went back never makes the work longer than its whole time.
            if (data.buildEndUtc - nowUtc > data.buildTotalSeconds) data.buildEndUtc = (long)nowUtc + data.buildTotalSeconds;
            if (nowUtc < data.buildEndUtc || (mayCollect != null && !mayCollect(data.buildTotalSeconds))) return false;
            data.level = data.targetLevel;
            data.targetLevel = 0;
            data.ResumeTasks(data.buildEndUtc);
            data.buildEndUtc = 0;
            data.buildTotalSeconds = 0;
            return true;
        }

        // ---- what a trip to the forest gets (nothing before it is built and while it is being upgraded) ----

        /// <summary>How many beavers in the forest work with the nursery (and carry more).</summary>
        public static int Workplaces(ForesterData data, ForesterRules rules) => data.IsUsable && rules.MaxLevel > 0 ? Math.Max(0, rules.Workplaces[Counted(data, rules) - 1]) : 0;

        /// <summary>The wood of a beaver at a workplace (1 = as without the nursery).</summary>
        public static double WoodFactor(ForesterData data, ForesterRules rules) => data.IsUsable && rules.MaxLevel > 0 ? Math.Max(1.0, rules.WoodFactors[Counted(data, rules) - 1]) : 1.0;

        /// <summary>The time of a trip to the forest (1 = as without the nursery; never longer).</summary>
        public static double TimeFactor(ForesterData data, ForesterRules rules) => data.IsUsable && rules.MaxLevel > 0 ? Math.Min(1.0, Math.Max(0.01, rules.TimeFactors[Counted(data, rules) - 1])) : 1.0;

        /// <summary>The workplaces of the next group: those not taken by the beavers already in the forest, never more than the beavers of the group.</summary>
        public static int PlacesFor(ForesterData data, ForesterRules rules, int beaversInForest, int group) =>
            Math.Max(0, Math.Min(group, Workplaces(data, rules) - Math.Max(0, beaversInForest)));

        /// <summary>
        /// The load of a group that goes to the forest, as a multiple of its usual load. The beavers at a workplace carry WoodFactor times their load, the others the usual one.
        /// placedLoad = the usual load of the beavers at a workplace, load = of the whole group.
        /// </summary>
        public static double LoadFactor(ForesterData data, ForesterRules rules, double placedLoad, double load) =>
            load > 0.0 ? 1.0 + (WoodFactor(data, rules) - 1.0) * Math.Min(1.0, Math.Max(0.0, placedLoad / load)) : 1.0;

        /// <summary>What is wrong with the numbers (empty = all is well). capacity = the storage limit of a resource at a player level.</summary>
        public static List<string> Problems(ForesterRules rules, Func<ResourceType, int, double> capacity)
        {
            var problems = new List<string>();
            for (int level = 1; level <= rules.MaxLevel; level++)
            {
                int player = rules.PlayerLevels[level - 1];
                foreach (OrderRequirement c in rules.Cost(level))
                    if (c.amount > capacity(c.resource, player)) problems.Add("nursery level " + level + " costs " + c.amount + " " + c.resource + ", the store holds " + capacity(c.resource, player) + " at player level " + player);
                if (rules.BuildSeconds[level - 1] > rules.MaxBuildSeconds) problems.Add("nursery level " + level + " takes " + rules.BuildSeconds[level - 1] + " s");
                if (rules.TimeFactors[level - 1] <= 0.0 || rules.TimeFactors[level - 1] > 1.0) problems.Add("nursery level " + level + ": the time factor is not between 0 and 1");
                if (rules.WoodFactors[level - 1] < 1.0) problems.Add("nursery level " + level + ": less wood than without it");
            }
            return problems;
        }
    }
}

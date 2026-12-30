using System;
using System.Collections.Generic;

namespace BeaverTown
{
    /// <summary>The ids of the resource sources that exist now. A new source is just a new text.</summary>
    public static class SourceIds
    {
        /// <summary>The bank of the Great Lodge: the player has it from the start, so what is dug there never waits for a bridge. It is not saved.</summary>
        public const string HomeBank = "home_bank";
        public const string TwigDam = "dam_twig";
        public const string LogDam = "dam_log";
    }

    /// <summary>The places the beavers go to: each gives one resource and has its own window.</summary>
    public static class ExpeditionPlaces
    {
        public static string TitleKey(ResourceType type) => "trip.title." + type;
    }

    /// <summary>One resource and the sources that unlock it (ONE of them is enough).</summary>
    [Serializable]
    public class ResourceUnlockRule
    {
        public ResourceType resource;
        public List<string> sources = new List<string>();

        public ResourceUnlockRule() { }

        public ResourceUnlockRule(ResourceType resource, params string[] sources)
        {
            this.resource = resource;
            this.sources = new List<string>(sources);
        }
    }

    /// <summary>
    /// Which resource sources (dams, later beehives, burrows, workers...) the player has, and so which
    /// resources are available. No Unity code, testable outside Unity. A source can never be locked again.
    /// </summary>
    public class ResourceSources
    {
        readonly List<string> unlocked = new List<string>(); // in the order of unlocking
        readonly Dictionary<ResourceType, List<string>> rules = new Dictionary<ResourceType, List<string>>();

        /// <summary>A source was unlocked for the first time.</summary>
        public event Action<string> Unlocked;

        /// <param name="custom">Rules from the balance. A resource without one uses the built-in rule.</param>
        public ResourceSources(IList<ResourceUnlockRule> custom = null)
        {
            AddRules(custom);
            var own = new HashSet<ResourceType>(rules.Keys);
            foreach (ResourceUnlockRule rule in DefaultRules())
            {
                if (!own.Contains(rule.resource)) rules[rule.resource] = rule.sources;
            }
        }

        public static List<ResourceUnlockRule> DefaultRules()
        {
            return new List<ResourceUnlockRule>
            {
                new ResourceUnlockRule(ResourceType.Clay, SourceIds.HomeBank),
                new ResourceUnlockRule(ResourceType.Flint, SourceIds.HomeBank),
                new ResourceUnlockRule(ResourceType.Nuts, SourceIds.TwigDam),
                new ResourceUnlockRule(ResourceType.Apples, SourceIds.LogDam),
                new ResourceUnlockRule(ResourceType.Mushrooms, SourceIds.LogDam),
                new ResourceUnlockRule(ResourceType.Carrots, SourceIds.LogDam)
            };
        }

        void AddRules(IList<ResourceUnlockRule> list)
        {
            if (list == null) return;
            foreach (ResourceUnlockRule rule in list)
            {
                if (rule == null || rule.sources == null) continue;
                if (!rules.TryGetValue(rule.resource, out List<string> ids)) rules[rule.resource] = ids = new List<string>();
                ids.AddRange(rule.sources);
            }
        }

        /// <summary>The one call for everything that gives the player a source. True if it is new.</summary>
        public bool Unlock(string id)
        {
            if (string.IsNullOrEmpty(id) || IsUnlocked(id)) return false;
            unlocked.Add(id);
            Unlocked?.Invoke(id);
            return true;
        }

        public bool IsUnlocked(string id)
        {
            return id == SourceIds.HomeBank || unlocked.Contains(id);
        }

        /// <summary>Wood is always available. Any other resource needs one of the sources of its rule.</summary>
        public bool IsResourceAvailable(ResourceType type)
        {
            if (type == ResourceType.Wood) return true;
            return rules.TryGetValue(type, out List<string> ids) && ids.Exists(IsUnlocked);
        }

        /// <summary>Adds the sources of a save: the stored ones and the ones of the bridges that are built in it.</summary>
        public void Load(SaveData data, IList<BridgeLevel> levels)
        {
            if (data == null) return;
            if (data.sources != null)
            {
                foreach (string id in data.sources) Unlock(id);
            }
            foreach (BridgeData bridge in data.bridges ?? new List<BridgeData>())
            {
                foreach (string id in BridgeLogic.Sources(bridge, levels)) Unlock(id);
            }
        }

        /// <summary>A copy of the unlocked ids for the save file.</summary>
        public List<string> Snapshot()
        {
            return new List<string>(unlocked);
        }
    }
}

using System;
using System.Collections.Generic;

namespace BeaverTown
{
    // The building plots and the quests of a land. No Unity code, so it can be tested outside Unity.

    public enum RequirementKind { BridgeLevel = 0, Building = 1, Profession = 2, Invention = 3, Event = 4 }

    /// <summary>
    /// One condition of a building or of a quest. name: the plot id of a building, else the id of the
    /// profession, invention or event (its text is in Texts). level: of the bridge or of the building.
    /// </summary>
    [Serializable]
    public class Requirement
    {
        public RequirementKind kind;
        public string name = "";
        public int level = 1;

        public Requirement() { }

        public Requirement(RequirementKind kind, string name, int level = 1)
        {
            this.kind = kind;
            this.name = name;
            this.level = level;
        }
    }

    /// <summary>A building plot on its fixed place.</summary>
    [Serializable]
    public class PlotDef
    {
        /// <summary>Also the id of the building that stands on it (texts "building.id").</summary>
        public string id = "";
        /// <summary>The foot of the sign, in map pixels (row from the top).</summary>
        public float x, row;
        /// <summary>0 = on the start bank; else on the far bank, open from this bridge level.</summary>
        public int bridgeLevel;
        public List<OrderRequirement> cost = new List<OrderRequirement>();
        public List<Requirement> requirements = new List<Requirement>();
        public float buildSeconds = 60f;
        /// <summary>Shown with its requirements, but it cannot be built yet.</summary>
        public bool comingSoon;
    }

    /// <summary>The saved state of a plot.</summary>
    [Serializable]
    public class PlotData
    {
        public string id = "";
        public bool unlocked;
        /// <summary>0 = nothing is built.</summary>
        public int level;
        /// <summary>UTC seconds; 0 = nothing is being built.</summary>
        public long buildEndUtc;
        public long buildTotalSeconds;

        public bool Building => buildEndUtc > 0;
    }

    /// <summary>When the building of a chamber of the Great Lodge started (version 14). 0 = it stood before there was a building time: no animation.</summary>
    [Serializable]
    public class LodgeBuildData
    {
        public string id = "";
        /// <summary>Real (trusted) time, UTC milliseconds.</summary>
        public long startUtcMs;
    }

    public enum LodgeBuildStage { Unknown, Building, Appearing, Built }

    /// <summary>Where the Great Lodge may stand (no Unity code): clear of the water (it may stand on the sand: beavers build by the water), of the signs, the house and the map edge. Used by the game's checks and by the tests.</summary>
    public static class GreatLodgeFit
    {
        /// <summary>The name over the picture: how far it reaches to each side of the foot and how high it is (world units).</summary>
        public const float LabelHalfWidth = 1f, LabelHeight = 0.6f;

        /// <summary>The least gap (world units) between the lodge, or its name, and a sign, a plot, a source or the Beaver Home.</summary>
        public const float ObjectGap = 0.2f;

        /// <summary>
        /// The outline of a picture on its right side: for rows of the picture every step pixels, how high over the foot (up) it is and how far
        /// right of the middle of the picture (right), in world units. alpha is read from the bottom up; box is the cut that is drawn.
        /// </summary>
        public static void Profile(byte[] alpha, int width, PixelBox box, int threshold, float pixelsPerUnit, int step, out float[] up, out float[] right)
        {
            var ups = new System.Collections.Generic.List<float>();
            var rights = new System.Collections.Generic.List<float>();
            for (int y = box.Y; y < box.Y + box.Height; y += Math.Max(1, step))
            {
                int last = -1;
                for (int x = box.X; x < box.X + box.Width; x++) if (alpha[y * width + x] > threshold) last = x;
                if (last < 0) continue;
                ups.Add((y - box.Y) / pixelsPerUnit);
                rights.Add((last + 1 - width * 0.5f) / pixelsPerUnit);
            }
            up = ups.ToArray();
            right = rights.ToArray();
        }

        /// <summary>
        /// How far the picture (foot at footX, footY) stays from the shore: the least over its rows of (the water edge at that height - the right side of the picture).
        /// Positive: it is clear, by this much, of the water (the sand does not count: the lodge may stand on it). waterEdgeX(y) = the world x of the water edge of the left bank at world height y.
        /// </summary>
        public static float ShoreClearance(float footX, float footY, float[] up, float[] right, Func<float, float> waterEdgeX)
        {
            float least = float.MaxValue;
            for (int i = 0; i < up.Length; i++)
                least = Math.Min(least, waterEdgeX(footY + up[i]) - (footX + right[i]));
            return least;
        }

        /// <summary>The boxes of the picture and of its name, as the game puts them (name just over the top).</summary>
        public static ScreenBox Picture(float footX, float footY, float left, float right, float height) => new ScreenBox(footX - left, footY, left + right, height);

        public static ScreenBox Label(float footX, float footY, float height) => new ScreenBox(footX - LabelHalfWidth, footY + height, 2f * LabelHalfWidth, LabelHeight);

        /// <summary>True if the two boxes come closer than gap (they cover each other at gap 0).</summary>
        public static bool Near(ScreenBox a, ScreenBox b, float gap) => a.X < b.XMax + gap && b.X < a.XMax + gap && a.Y < b.YMax + gap && b.Y < a.YMax + gap;
    }

    /// <summary>The picture of the Great Lodge on the map (1 to 4) follows how many of its four chambers are built (not only open).</summary>
    public static class GreatLodgeStage
    {
        public const int Count = 4;

        /// <summary>0 built = stage 1, 1 = 2, 2 or 3 = 3, all 4 = 4.</summary>
        public static int For(int built)
        {
            if (built <= 0) return 1;
            if (built == 1) return 2;
            return built >= 4 ? 4 : 3;
        }
    }

    /// <summary>
    /// The building time of the chambers of the Great Lodge (no Unity code). A chamber that opens is built when the player first comes to the screen:
    /// a beaver walks to its place (walkSeconds), works there (buildSeconds), the building appears (appearSeconds) and the beaver goes back (walkSeconds).
    /// The time is real time, kept in the save: out of the screen or offline it runs on, and what is finished stands.
    /// </summary>
    public class LodgeBuildLog
    {
        public const float AppearSeconds = 0.3f;
        readonly List<LodgeBuildData> data = new List<LodgeBuildData>();

        public LodgeBuildLog() { }

        public LodgeBuildLog(IEnumerable<LodgeBuildData> saved)
        {
            if (saved == null) return;
            foreach (LodgeBuildData d in saved)
                if (d != null && !string.IsNullOrEmpty(d.id) && !Known(d.id)) data.Add(new LodgeBuildData { id = d.id, startUtcMs = Math.Max(0L, d.startUtcMs) });
        }

        public bool Known(string id) => Find(id) != null;
        LodgeBuildData Find(string id) => data.Find(d => d.id == id);

        /// <summary>The building starts now (a chamber that is known keeps its time).</summary>
        public void Start(string id, long nowMs)
        {
            if (Known(id)) return;
            data.Add(new LodgeBuildData { id = id, startUtcMs = Math.Max(1L, nowMs) });
        }

        /// <summary>The chamber stood before: built, no animation (also: every chamber that is open in a save of an older version).</summary>
        public void MarkBuilt(string id)
        {
            if (!Known(id)) data.Add(new LodgeBuildData { id = id, startUtcMs = 0 });
        }

        public void Remove(string id) => data.RemoveAll(d => d.id == id);

        /// <summary>The chamber counts as built (no animation); a debug command of the scenarios.</summary>
        public void ForceBuilt(string id)
        {
            Remove(id);
            data.Add(new LodgeBuildData { id = id, startUtcMs = 0 });
        }

        public List<LodgeBuildData> Export() => data.ConvertAll(d => new LodgeBuildData { id = d.id, startUtcMs = d.startUtcMs });

        /// <summary>Where the chamber is in its building; elapsed = seconds since it started (a clock put back counts as the start).</summary>
        public LodgeBuildStage Stage(string id, long nowMs, float walkSeconds, float buildSeconds, out float elapsed)
        {
            elapsed = 0f;
            LodgeBuildData d = Find(id);
            if (d == null) return LodgeBuildStage.Unknown;
            if (d.startUtcMs == 0) { elapsed = float.MaxValue; return LodgeBuildStage.Built; }
            if (nowMs < d.startUtcMs) d.startUtcMs = Math.Max(1L, nowMs); // the clock went back: it starts again from now
            elapsed = (float)((nowMs - d.startUtcMs) / 1000.0);
            float total = Total(walkSeconds, buildSeconds);
            if (total <= 0f || elapsed >= total + AppearSeconds) return LodgeBuildStage.Built;
            return elapsed < total ? LodgeBuildStage.Building : LodgeBuildStage.Appearing;
        }

        /// <summary>The time from the start of the walk to the finished building.</summary>
        public static float Total(float walkSeconds, float buildSeconds) => Math.Max(0f, walkSeconds) + Math.Max(0f, buildSeconds);
    }

    [Serializable]
    public class QuestDef
    {
        /// <summary>Texts "quest.id.title" and "quest.id.text".</summary>
        public string id = "";
        /// <summary>All of them complete the quest.</summary>
        public List<Requirement> goals = new List<Requirement>();
        public double xpReward;
        public List<OrderRequirement> rewards = new List<OrderRequirement>();
        /// <summary>Only listed: it cannot be completed yet.</summary>
        public bool comingSoon;
    }

    /// <summary>How much of its capacity a beaver carries of a resource on a trip.</summary>
    [Serializable]
    public class ExpeditionGood
    {
        public ResourceType resource;
        public double share = 1.0;

        public ExpeditionGood() { }

        public ExpeditionGood(ResourceType resource, double share)
        {
            this.resource = resource;
            this.share = share;
        }

        public static List<ExpeditionGood> Defaults() => new List<ExpeditionGood>
        {
            new ExpeditionGood(ResourceType.Wood, 1.0),
            new ExpeditionGood(ResourceType.Clay, 0.5),
            new ExpeditionGood(ResourceType.Flint, 0.4)
        };
    }

    /// <summary>A sign of a source of resources on its fixed place.</summary>
    public class SourceDef
    {
        /// <summary>Texts "source.id".</summary>
        public readonly string id;
        /// <summary>The foot of the sign, in map pixels.</summary>
        public readonly float x, row;
        /// <summary>The one resource of this place.</summary>
        public readonly ResourceType goods;

        public SourceDef(string id, float x, float row, ResourceType goods)
        {
            this.id = id;
            this.x = x;
            this.row = row;
            this.goods = goods;
        }
    }

    /// <summary>A chamber of the Great Lodge and what opens it.</summary>
    public class ChamberDef
    {
        /// <summary>Texts "chamber.id" and "chamber.id.about".</summary>
        public readonly string id;
        /// <summary>The player level that opens it (0 = none is asked).</summary>
        public readonly int playerLevel;
        /// <summary>The part of the land (percent) that must be restored (0 = none is asked).</summary>
        public readonly int landPercent;

        public ChamberDef(string id, int playerLevel, int landPercent)
        {
            this.id = id;
            this.playerLevel = playerLevel;
            this.landPercent = landPercent;
        }

        public bool Open(int level, int land) => level >= playerLevel && land >= landPercent;
    }

    public enum QuestStatus { Done, Active, Locked }

    /// <summary>The built-in plots and quests of Willow Bend (GameBalance holds the same lists).</summary>
    public static class VillageDefaults
    {
        // Every sign stands in the middle of a square of the dev grid (2 x 2 world units), at its bottom.
        public static List<PlotDef> Plots() => new List<PlotDef>
        {
            // Buildings stand only on the right bank, two by two.
            Plot("squirrel_house", 1268, 292, 1, 120, false, Cost(60, 0, 0)),
            Plot("burrow", 1268, 892, 1, 180, false, Cost(40, 20, 0), Building("squirrel_house")),
            Plot("mouse_house", 1668, 292, 3, 900, true, Cost(120, 180, 0), Invention("brick_mould"), Profession("mason")),
            Plot("hedgehog_house", 1668, 892, 3, 900, true, Cost(120, 180, 0), Invention("brick_mould"), Profession("mason")),
            Plot("hare_house", 2068, 292, 4, 1800, true, Cost(200, 60, 60), Invention("wheelbarrow")),
            Plot("willow_dam", 2068, 892, 4, 1800, true, Cost(200, 0, 120), Invention("flint_axe"))
        };

        /// <summary>The signs of the sources of resources, on the left bank. They are not building plots.</summary>
        public static List<SourceDef> Sources() => new List<SourceDef>
        {
            new SourceDef("foresters_lodge", -732, 892, ResourceType.Wood), // by the forest; its levels come later
            new SourceDef("clay_pit", -332, 892, ResourceType.Clay),
            new SourceDef("flint_field", -332, 292, ResourceType.Flint)
        };

        /// <summary>The Great Lodge and its chambers never stand on a plot.</summary>
        public static bool InLodge(string id) =>
            id == "lodge" || id == "academy" || id == "workshop" || id == "laboratory" || id == "factory";

        /// <summary>The new id of a plot of an older save or list (the first home was the Beaver House).</summary>
        public static string Renamed(string id) => id == "house" || id == "beaver_house" ? "squirrel_house" : id;

        /// <summary>Plots that are gone: their saved state is dropped.</summary>
        public static bool Retired(string id)
        {
            switch (id)
            {
                case "market": case "storage": case "empty": case "spare_start": case "spare_far":
                case "brickworks": case "sawmill": case "watchtower": return true;
                default: return InLodge(id);
            }
        }

        /// <summary>
        /// The plots of the asset, or the built-in ones: when it has none, or when its list is an older one (the
        /// editor keeps such a list in memory after the code changes).
        /// </summary>
        public static IList<PlotDef> Current(List<PlotDef> saved) =>
            saved == null || saved.Count == 0 || saved.Exists(p => p == null || Retired(p.id) || Renamed(p.id) != p.id) ? Plots() : saved;

        /// <summary>The same for the quests: an older list asks for the Beaver House or for the dam as an event.</summary>
        public static IList<QuestDef> Current(List<QuestDef> saved) =>
            saved == null || saved.Count == 0 || saved.Exists(q => q == null || q.goals.Exists(g => Renamed(g.name) != g.name
                || (g.kind == RequirementKind.Event && g.name == "willow_dam"))) ? Quests() : saved;

        /// <summary>The chambers of the Great Lodge. None can be used yet.</summary>
        public static List<ChamberDef> Chambers() => new List<ChamberDef>
        {
            new ChamberDef("academy", 3, 0),
            new ChamberDef("workshop", 5, 0),
            new ChamberDef("laboratory", 7, 0),
            new ChamberDef("factory", 0, 100)
        };

        public static List<QuestDef> Quests() => new List<QuestDef>
        {
            Quest("first_crossing", false, 30, Cost(30, 20, 0), Bridge(1)),
            Quest("new_shore", false, 60, Cost(50, 0, 20), Building("squirrel_house"), Building("burrow")),
            Quest("great_lodge", true, 100, Cost(100, 50, 0), Building("lodge"), Building("academy"), Profession("second_lumberjack")),
            Quest("tools", true, 150, Cost(100, 0, 50), Building("workshop"), Invention("flint_axe"), Invention("hand_saw"),
                  Invention("wheelbarrow")),
            Quest("planks_bricks", true, 200, Cost(100, 100, 0), Building("laboratory"), Invention("planks"), Invention("bricks"),
                  Invention("brick_mould"), Profession("mason")),
            Quest("brick_bridge", true, 300, Cost(150, 100, 50), Invention("nutcracker"), Bridge(4)),
            Quest("hornets", true, 250, Cost(100, 0, 100), Event("hornets")),
            Quest("willow_dam", true, 500, Cost(200, 100, 100), Building("willow_dam"))
        };

        static Requirement Bridge(int level) => new Requirement(RequirementKind.BridgeLevel, "", level);
        static Requirement Building(string id, int level = 1) => new Requirement(RequirementKind.Building, id, level);
        static Requirement Profession(string id) => new Requirement(RequirementKind.Profession, id);
        static Requirement Invention(string id) => new Requirement(RequirementKind.Invention, id);
        static Requirement Event(string id) => new Requirement(RequirementKind.Event, id);

        static List<OrderRequirement> Cost(double wood, double clay, double flint)
        {
            var list = new List<OrderRequirement>();
            if (wood > 0) list.Add(new OrderRequirement { resource = ResourceType.Wood, amount = wood });
            if (clay > 0) list.Add(new OrderRequirement { resource = ResourceType.Clay, amount = clay });
            if (flint > 0) list.Add(new OrderRequirement { resource = ResourceType.Flint, amount = flint });
            return list;
        }

        static PlotDef Plot(string id, float x, float row, int bridgeLevel, float seconds, bool comingSoon,
                            List<OrderRequirement> cost, params Requirement[] requirements)
        {
            return new PlotDef
            {
                id = id, x = x, row = row, bridgeLevel = bridgeLevel, buildSeconds = seconds, comingSoon = comingSoon,
                cost = cost, requirements = new List<Requirement>(requirements)
            };
        }

        static QuestDef Quest(string id, bool comingSoon, double xp, List<OrderRequirement> rewards, params Requirement[] goals)
        {
            return new QuestDef { id = id, comingSoon = comingSoon, xpReward = xp, rewards = rewards, goals = new List<Requirement>(goals) };
        }
    }

    /// <summary>The state of the plots and quests and the rules over it.</summary>
    public class VillageState
    {
        public readonly IList<PlotDef> Plots;
        public readonly IList<QuestDef> Quests;
        readonly List<PlotData> data = new List<PlotData>(); // also unknown plots (of a newer game): kept as they are
        readonly List<string> done = new List<string>();
        /// <summary>The building of the chambers of the Great Lodge (version 14).</summary>
        public LodgeBuildLog Lodge = new LodgeBuildLog();

        public VillageState(IList<PlotDef> plots, IList<QuestDef> quests, SaveData save = null)
        {
            Plots = plots;
            Quests = quests;
            if (save == null) return;
            List<PlotData> saved = save.plots ?? new List<PlotData>();
            foreach (bool old in new[] { false, true }) // a plot under its own id comes before one under an old id
                foreach (PlotData p in saved)
                {
                    if (p == null || Retired(p.id) || (VillageDefaults.Renamed(p.id) != p.id) != old) continue;
                    PlotData copy = Copy(p);
                    copy.id = VillageDefaults.Renamed(p.id);
                    if (Find(copy.id) == null) data.Add(copy);
                }
            foreach (string id in save.questsDone ?? new List<string>())
                if (!done.Contains(id)) done.Add(id);
            Lodge = new LodgeBuildLog(save.lodgeBuilds);
        }

        static bool Retired(string id) => VillageDefaults.Retired(id);

        static PlotData Copy(PlotData p) => new PlotData
        {
            id = p.id, unlocked = p.unlocked, level = p.level, buildEndUtc = p.buildEndUtc, buildTotalSeconds = p.buildTotalSeconds
        };

        PlotData Find(string id) => data.Find(p => p.id == id);

        public PlotDef Def(string id)
        {
            foreach (PlotDef p in Plots)
                if (p.id == id) return p;
            return null;
        }

        public PlotData Plot(string id)
        {
            PlotData p = Find(id);
            if (p == null)
            {
                p = new PlotData { id = id };
                data.Add(p);
            }
            return p;
        }

        public void WriteTo(SaveData save)
        {
            save.plots = data.ConvertAll(Copy);
            save.questsDone = new List<string>(done);
            save.lodgeBuilds = Lodge.Export();
        }

        /// <summary>The far bank is seen once a bridge stands (or a plot there was open already).</summary>
        public bool FarBankOpen(int bridgeLevel)
        {
            if (bridgeLevel >= 1) return true;
            foreach (PlotDef def in Plots)
                if (def.bridgeLevel > 0 && Plot(def.id).unlocked) return true;
            return false;
        }

        /// <summary>Opens the plots this bridge level allows; an open plot stays open. Gives the new ones.</summary>
        public List<PlotDef> Unlock(int bridgeLevel)
        {
            var opened = new List<PlotDef>();
            foreach (PlotDef def in Plots)
            {
                PlotData p = Plot(def.id);
                if (p.unlocked || bridgeLevel < def.bridgeLevel) continue;
                p.unlocked = true;
                opened.Add(def);
            }
            return opened;
        }

        public bool Met(Requirement r, int bridgeLevel)
        {
            switch (r.kind)
            {
                case RequirementKind.BridgeLevel: return bridgeLevel >= r.level;
                case RequirementKind.Building: return (Find(r.name)?.level ?? 0) >= r.level; // no plot is made for it
                default: return false; // professions, inventions and events come with the next step
            }
        }

        /// <summary>Why the building cannot be started now (null = it can).</summary>
        public string WhyNotBuild(PlotDef def, ResourceWallet wallet, int bridgeLevel)
        {
            PlotData p = Plot(def.id);
            if (!p.unlocked) return "locked";
            if (p.Building) return "building";
            if (p.level > 0) return "built";
            if (def.comingSoon) return "coming soon";
            foreach (Requirement r in def.requirements)
                if (!Met(r, bridgeLevel)) return "requirement";
            foreach (OrderRequirement c in def.cost)
                if (!wallet.CanAfford(c.resource, c.amount)) return "resources";
            return null;
        }

        public bool TryBuild(string id, ResourceWallet wallet, int bridgeLevel, long nowUtc, out string error)
        {
            PlotDef def = Def(id);
            error = def == null ? "no such plot" : WhyNotBuild(def, wallet, bridgeLevel);
            if (error != null) return false;
            foreach (OrderRequirement c in def.cost) wallet.TrySpend(c.resource, c.amount);
            PlotData p = Plot(id);
            p.buildTotalSeconds = Math.Max(1L, (long)Math.Round(def.buildSeconds));
            p.buildEndUtc = nowUtc + p.buildTotalSeconds;
            return true;
        }

        public static double Remaining(PlotData p, double nowUtc) =>
            p.Building ? Math.Max(0.0, Math.Min(p.buildTotalSeconds, p.buildEndUtc - nowUtc)) : 0.0;

        /// <summary>Finishes what is due. mayCollect: asked with the length of the building (long timers need the network).</summary>
        public List<PlotDef> Finish(double nowUtc, Predicate<long> mayCollect = null)
        {
            var finished = new List<PlotDef>();
            foreach (PlotDef def in Plots)
            {
                PlotData p = Plot(def.id);
                if (!p.Building) continue;
                // A clock that went back never makes a building longer than its whole time.
                if (p.buildEndUtc - nowUtc > p.buildTotalSeconds) p.buildEndUtc = (long)nowUtc + p.buildTotalSeconds;
                if (nowUtc < p.buildEndUtc || (mayCollect != null && !mayCollect(p.buildTotalSeconds))) continue;
                p.level++;
                p.buildEndUtc = 0;
                p.buildTotalSeconds = 0;
                finished.Add(def);
            }
            return finished;
        }

        public bool IsDone(string questId) => done.Contains(questId);

        /// <summary>The first quest that is not done (null = all are). The quests go strictly one after another.</summary>
        public QuestDef ActiveQuest
        {
            get
            {
                foreach (QuestDef q in Quests)
                    if (!done.Contains(q.id)) return q;
                return null;
            }
        }

        public QuestStatus Status(QuestDef quest)
        {
            if (IsDone(quest.id)) return QuestStatus.Done;
            return ActiveQuest != null && ActiveQuest.id == quest.id && !quest.comingSoon ? QuestStatus.Active : QuestStatus.Locked;
        }

        /// <summary>Marks the quests that are complete now, in order; gives them so the rewards can be paid.</summary>
        public List<QuestDef> CompleteQuests(int bridgeLevel)
        {
            var completed = new List<QuestDef>();
            for (QuestDef q = ActiveQuest; q != null && !q.comingSoon; q = ActiveQuest)
            {
                if (!q.goals.TrueForAll(g => Met(g, bridgeLevel))) break;
                done.Add(q.id);
                completed.Add(q);
            }
            return completed;
        }
    }

    /// <summary>How many houses of the beavers there are, and the rectangles of signs on the map.</summary>
    public static class BaseLayout
    {
        public const int MaxHouses = 12;

        /// <summary>Houses of the beavers: ceil(beavers / perHouse), at least the first one, at most MaxHouses.</summary>
        public static int Houses(int beavers, int perHouse)
        {
            int per = Math.Max(1, perHouse);
            int houses = (Math.Max(0, beavers) + per - 1) / per;
            return Math.Min(MaxHouses, Math.Max(1, houses));
        }

        /// <summary>A sign stands in the middle of its square at the bottom (VillageDefaults): its rectangle.</summary>
        public static MapRect SignRect(float x, float row, float width, float height) => new MapRect(x - width * 0.5f, row - height, x + width * 0.5f, row);

        /// <summary>True if the two cover each other (touching edges is not covering).</summary>
        public static bool Covers(MapRect a, MapRect b) => a.Near(b, 0f);

        /// <summary>How many pairs of rectangles cover each other.</summary>
        public static int Overlaps(IList<MapRect> rects)
        {
            int count = 0;
            for (int i = 0; i < rects.Count; i++)
                for (int j = i + 1; j < rects.Count; j++)
                    if (Covers(rects[i], rects[j])) count++;
            return count;
        }
    }

    /// <summary>
    /// One thing on the picture of the Great Lodge: a building or a burrow. x is from the left and y from the TOP of the picture of the
    /// background (parts of it), y is the bottom edge of the thing (where it stands), width is a part of the width of the background.
    /// aspect is height / width of the visible part of the picture. All of it lives in GameBalance (lodgeBuildings, lodgeBurrows): move things there.
    /// </summary>
    [Serializable]
    public class LodgePlace
    {
        public string id;
        public string picture;
        public float x, y, width, aspect;

        public LodgePlace(string id, string picture, float x, float y, float width, float aspect)
        {
            this.id = id; this.picture = picture; this.x = x; this.y = y; this.width = width; this.aspect = aspect;
        }
    }

    /// <summary>The way of the builder beaver to one building (points as in LodgePlace: x, y of the picture).</summary>
    [Serializable]
    public class LodgeRoute
    {
        public string id;
        public LodgePlace[] points;
    }

    public struct LodgePoint
    {
        public float X, Y;
        public LodgePoint(float x, float y) { X = x; Y = y; }
    }

    /// <summary>The places of the buildings and the burrows (the defaults of GameBalance), in the order they are used.</summary>
    public static class LodgeLayout
    {
        public const string Background = "great_lodge_bg";
        /// <summary>The picture of the background is 1672 x 941.</summary>
        public const float BackgroundAspect = 1672f / 941f;

        /// <summary>Academy, Workshop, Laboratory, Factory: the same order as VillageDefaults.Chambers.</summary>
        public static LodgePlace[] Buildings() => new[]
        {
            new LodgePlace("academy", "academy", 0.141f, 0.523f, 0.166f, 0.864f),
            new LodgePlace("workshop", "workshop", 0.359f, 0.491f, 0.156f, 0.822f),
            new LodgePlace("laboratory", "laboratory", 0.610f, 0.519f, 0.167f, 0.930f),
            new LodgePlace("factory", "factory", 0.849f, 0.495f, 0.178f, 0.660f)
        };

        /// <summary>
        /// The places of the signs of the buildings (the same order): where the foot of the post stands, in the units of the buildings (x from the left, y from the top
        /// of the background picture; width and aspect are not used). They do not depend on the level: a closed building has its sign where the open one will.
        /// Only a closed building has its sign: it stands at the foot of the building that will stand there (the middle of its base), over no other building, burrow or plate, 20 from the other signs.
        /// </summary>
        public static LodgePlace[] Signs() => new[]
        {
            new LodgePlace("academy_sign", "", 0.141f, 0.523f, 0f, 0f),
            new LodgePlace("workshop_sign", "", 0.359f, 0.491f, 0f, 0f),
            new LodgePlace("laboratory_sign", "", 0.610f, 0.519f, 0f, 0f),
            new LodgePlace("factory_sign", "", 0.849f, 0.495f, 0f, 0f)
        };

        /// <summary>
        /// The way of the builder beaver to each building (the same order), along the sandy path of the background: points as fractions of the picture (x from the left, y from the top),
        /// from the lower edge of the path to the middle of the base of the building (the last point = the foot of its sign). Only x and y are used.
        /// </summary>
        public static LodgeRoute[] Routes() => new[]
        {
            Route("academy", 0.500f, 1.000f, 0.514f, 0.846f, 0.495f, 0.711f, 0.500f, 0.609f, 0.424f, 0.575f, 0.272f, 0.570f, 0.200f, 0.541f, 0.141f, 0.541f, 0.141f, 0.523f),
            Route("workshop", 0.500f, 1.000f, 0.514f, 0.846f, 0.495f, 0.711f, 0.500f, 0.609f, 0.424f, 0.575f, 0.370f, 0.568f, 0.359f, 0.491f),
            Route("laboratory", 0.500f, 1.000f, 0.514f, 0.846f, 0.495f, 0.711f, 0.500f, 0.609f, 0.557f, 0.584f, 0.610f, 0.575f, 0.610f, 0.519f),
            Route("factory", 0.500f, 1.000f, 0.514f, 0.846f, 0.495f, 0.711f, 0.500f, 0.609f, 0.557f, 0.584f, 0.700f, 0.567f, 0.842f, 0.558f, 0.849f, 0.495f)
        };

        /// <summary>The way of the builder to each of the five burrow places (the order of Burrows()): from the lower edge of the path round the other burrows to the base of the burrow.</summary>
        public static LodgeRoute[] BurrowRoutes() => new[]
        {
            Route("burrow1", 0.500f, 1.000f, 0.514f, 0.846f, 0.335f, 0.819f, 0.335f, 0.797f),
            Route("burrow2", 0.500f, 1.000f, 0.514f, 0.846f, 0.628f, 0.801f, 0.628f, 0.776f),
            Route("burrow3", 0.500f, 1.000f, 0.514f, 0.846f, 0.495f, 0.711f, 0.500f, 0.609f, 0.344f, 0.593f, 0.224f, 0.620f, 0.224f, 0.764f, 0.153f, 0.744f),
            Route("burrow4", 0.500f, 1.000f, 0.514f, 0.846f, 0.819f, 0.866f, 0.819f, 0.834f),
            Route("burrow5", 0.500f, 1.000f, 0.344f, 0.986f, 0.230f, 0.983f, 0.230f, 0.966f)
        };

        static LodgeRoute Route(string id, params float[] xy)
        {
            var points = new LodgePlace[xy.Length / 2];
            for (int i = 0; i < points.Length; i++) points[i] = new LodgePlace(id + "_" + i, "", xy[2 * i], xy[2 * i + 1], 0f, 0f);
            return new LodgeRoute { id = id, points = points };
        }

        /// <summary>The five places of the burrows, in the order they are built: the first burrow is place 1.</summary>
        public static LodgePlace[] Burrows() => Scaled(BaseBurrows(), BurrowScale);

        /// <summary>The burrows are this many times wider than their first widths (BaseBurrows); GameBalance.lodgeBurrowScale starts from it.</summary>
        public const float BurrowScale = 1.15f;

        /// <summary>The same places with the widths times scale (the feet stay where they are).</summary>
        public static LodgePlace[] Scaled(LodgePlace[] places, float scale)
        {
            var result = new LodgePlace[places.Length];
            for (int i = 0; i < places.Length; i++)
                result[i] = new LodgePlace(places[i].id, places[i].picture, places[i].x, places[i].y, places[i].width * scale, places[i].aspect);
            return result;
        }

        public static LodgePlace[] BaseBurrows() => new[]
        {
            new LodgePlace("burrow1", "burrow_1", 0.335f, 0.797f, 0.143f, 0.561f),
            new LodgePlace("burrow2", "burrow_3", 0.628f, 0.776f, 0.122f, 0.722f),
            new LodgePlace("burrow3", "burrow_2", 0.153f, 0.744f, 0.071f, 1.345f),
            new LodgePlace("burrow4", "burrow_1", 0.819f, 0.834f, 0.143f, 0.561f),
            new LodgePlace("burrow5", "burrow_3", 0.230f, 0.966f, 0.122f, 0.722f)
        };
    }

    /// <summary>
    /// The inside of the Great Lodge (no Unity code): a screen of the reference canvas 1920 x 1080, from its middle, y upwards, drawn over the
    /// background picture (the whole picture, with its proportions; a screen of another shape gets bars). Buildings, burrows and their
    /// labels stand where LodgePlace says; Back, the title and the numbers are on plates over the wall.
    /// </summary>
    public static class LodgeScreen
    {
        public const float Width = 1920f, Margin = 40f;

        /// <summary>The way of the builder in canvas units: from the burrow (if there is one; it joins the route at the point nearest to it) or the lower edge of the path, to the base of the building.</summary>
        public static List<LodgePoint> BuilderPath(LodgePlace[] route, bool fromBurrow, float burrowX, float burrowY)
        {
            var points = new List<LodgePoint>();
            if (route == null || route.Length == 0) return points;
            int first = 0;
            if (fromBurrow && route.Length > 1)
            {
                float best = float.MaxValue;
                for (int i = 0; i < route.Length - 1; i++)
                {
                    float dx = FeetX(route[i]) - burrowX, dy = FeetY(route[i]) - burrowY, d = dx * dx + dy * dy;
                    if (d < best) { best = d; first = i; }
                }
                points.Add(new LodgePoint(burrowX, burrowY));
            }
            for (int i = first; i < route.Length; i++) points.Add(new LodgePoint(FeetX(route[i]), FeetY(route[i])));
            return points;
        }

        public static float PathLength(IList<LodgePoint> path)
        {
            float length = 0f;
            for (int i = 1; i < path.Count; i++) length += (float)Math.Sqrt((path[i].X - path[i - 1].X) * (path[i].X - path[i - 1].X) + (path[i].Y - path[i - 1].Y) * (path[i].Y - path[i - 1].Y));
            return length;
        }

        /// <summary>The point at this distance along the path (clamped) and the direction of the part it is on.</summary>
        public static LodgePoint PointAt(IList<LodgePoint> path, float distance, out float dirX, out float dirY)
        {
            dirX = 0f; dirY = 0f;
            if (path.Count == 0) return new LodgePoint();
            if (path.Count == 1) return path[0];
            distance = Math.Max(0f, distance);
            for (int i = 1; i < path.Count; i++)
            {
                float dx = path[i].X - path[i - 1].X, dy = path[i].Y - path[i - 1].Y, part = (float)Math.Sqrt(dx * dx + dy * dy);
                if (part <= 0.0001f) continue;
                dirX = dx / part; dirY = dy / part;
                if (distance <= part || i == path.Count - 1)
                {
                    float k = Math.Min(1f, distance / part);
                    return new LodgePoint(path[i - 1].X + dx * k, path[i - 1].Y + dy * k);
                }
                distance -= part;
            }
            return path[path.Count - 1];
        }

        /// <summary>How far a point is from the path (the nearest point of any part).</summary>
        public static float DistanceToPath(IList<LodgePoint> path, float x, float y)
        {
            float best = float.MaxValue;
            for (int i = 0; i < path.Count; i++)
            {
                LodgePoint a = path[i], b = i + 1 < path.Count ? path[i + 1] : path[i];
                float dx = b.X - a.X, dy = b.Y - a.Y, len2 = dx * dx + dy * dy;
                float t = len2 <= 0.0001f ? 0f : Math.Max(0f, Math.Min(1f, ((x - a.X) * dx + (y - a.Y) * dy) / len2));
                float px = a.X + dx * t - x, py = a.Y + dy * t - y;
                best = Math.Min(best, (float)Math.Sqrt(px * px + py * py));
            }
            return best;
        }
        public static float Height => Width / LodgeLayout.BackgroundAspect;
        /// <summary>The window checks know the screen as 1920 x 1080.</summary>
        public const float FrameHeight = 1080f;

        public const float TitleY = 470f, TitleWidth = 640f, TitleHeight = 100f, TitleFont = 64f;
        /// <summary>Back: at least 125 canvas units each way (48 dp on a phone), this far from the corner.</summary>
        public const float BackWidth = 240f, BackHeight = 130f, BackMargin = 50f, MinTouch = 125f;
        /// <summary>One plate in the top right corner holds both numbers, one line each; it keeps its distance from the edge of the screen and from the plate of the Factory.</summary>
        public const float NumbersWidth = 400f, NumbersHeight = 140f, NumbersFont = 40f, NumbersEdge = 40f, NumbersLine = 56f, NumbersLineGap = 6f;
        /// <summary>Two things count as covering each other only if they cover by more than this in both directions (the corners of a picture are empty).</summary>
        public const float Allowed = 12f;
        /// <summary>The shadow under a thing: ellipse 90 percent of its width, 8 percent as high, black at 35 percent.</summary>
        public const float ShadowWidth = 0.9f, ShadowHeight = 0.08f, ShadowAlpha = 0.35f;

        public static float FeetX(LodgePlace p) => (p.x - 0.5f) * Width;
        public static float FeetY(LodgePlace p) => (0.5f - p.y) * Height;
        public static ScreenBox Box(LodgePlace p, float aspect) => new ScreenBox(FeetX(p) - p.width * Width * 0.5f, FeetY(p), p.width * Width, p.width * Width * aspect);
        public static ScreenBox Box(LodgePlace p) => Box(p, p.aspect);

        /// <summary>
        /// The sign of a building: the wooden sign of the map (a board on a post), standing on the ground in front of the building, beside its door.
        /// The picture is SignWidth x SignHeight, its post stands on the ground at the middle of its bottom edge.
        /// </summary>
        public const float SignWidth = 230f, SignHeight = SignWidth * 1100f / 1230f, SignMargin = 20f, SignGap = 20f;
        public const int SignNameFont = 26, SignNeedFont = 24;
        /// <summary>The smallest letters on a sign, in pixels of the screen (the minimum of the game).</summary>
        public const float SignMinPixels = 22f;
        /// <summary>The buttons of the dev panel (Dev, Hide UI, Scenarios) take the top right corner, 66 canvas pixels high; the numbers stand below them.</summary>
        public const float ToolBarHeight = 66f, NumbersTop = 100f;

        public static ScreenBox SignPicture(float footX, float footY) => new ScreenBox(footX - SignWidth * 0.5f, footY, SignWidth, SignHeight);
        /// <summary>The board of a sign (what is seen of it above the post and where its writing is).</summary>
        public static ScreenBox SignBoard(ScreenBox picture) => SignLock.Board(picture);
        /// <summary>The writing field on the board, from the middle of the bottom edge of the picture (the foot).</summary>
        public static ScreenBox SignField() => SignLock.Field(SignWidth, SignHeight);

        static ScreenBox Frame() => new ScreenBox(-Width * 0.5f + SignMargin, -FrameHeight * 0.5f + SignMargin, Width - 2f * SignMargin, FrameHeight - 2f * SignMargin);

        /// <summary>The post of a sign is this part of its width.</summary>
        public const float SignPostWidth = 0.14f;

        /// <summary>What is seen of a sign: its board and its post (the picture has empty corners).</summary>
        public static ScreenBox[] SignParts(ScreenBox picture)
        {
            ScreenBox board = SignBoard(picture);
            float post = picture.Width * SignPostWidth;
            return new[] { board, new ScreenBox(picture.X + (picture.Width - post) * 0.5f, picture.Y, post, board.Y - picture.Y) };
        }

        /// <summary>The pictures of the signs: their feet stand where the data say, whatever the level.</summary>
        public static ScreenBox[] Signs(IList<LodgePlace> places)
        {
            var result = new ScreenBox[places.Count];
            for (int i = 0; i < result.Length; i++) result[i] = SignPicture(FeetX(places[i]), FeetY(places[i]));
            return result;
        }

        static bool Touches(ScreenBox[] parts, ScreenBox other, float margin)
        {
            var wide = new ScreenBox(other.X - margin, other.Y - margin, other.Width + 2f * margin, other.Height + 2f * margin);
            foreach (ScreenBox p in parts) if (p.Overlaps(wide)) return true;
            return false;
        }

        /// <summary>
        /// Whether a sign (board and post) is whole on the screen, 4 clear of every building that is drawn and of the five places of the burrows, clear of the title,
        /// the Back button and the numbers, and SignGap from every other sign.
        /// </summary>
        public static bool SignFits(int index, IList<ScreenBox> signs, IList<LodgePlace> buildings, IList<LodgePlace> burrows, IList<bool> open)
        {
            ScreenBox[] parts = SignParts(signs[index]);
            foreach (ScreenBox part in parts) if (!part.Inside(Frame())) return false;
            if (open[index]) return true; // an open building has no sign
            for (int i = 0; i < buildings.Count; i++) if (i != index && open[i] && Touches(parts, Box(buildings[i]), 4f)) return false;
            foreach (LodgePlace burrow in burrows) if (Touches(parts, Box(burrow), 4f)) return false;
            if (Touches(parts, Title(), 0f) || Touches(parts, Back(), 0f) || Touches(parts, Numbers(), 0f)) return false;
            for (int j = 0; j < signs.Count; j++)
                if (j != index && !open[j]) foreach (ScreenBox other in SignParts(signs[j])) if (Touches(parts, other, SignGap)) return false;
            return true;
        }

        /// <summary>How many signs do not fit where they stand (it must be 0).</summary>
        public static int SignProblems(IList<LodgePlace> signPlaces, IList<LodgePlace> buildings, IList<LodgePlace> burrows, IList<bool> open)
        {
            ScreenBox[] signs = Signs(signPlaces);
            int count = 0;
            for (int i = 0; i < signs.Length; i++) if (!SignFits(i, signs, buildings, burrows, open)) count++;
            return count;
        }

        public static ScreenBox Title() => new ScreenBox(-TitleWidth * 0.5f, TitleY - TitleHeight * 0.5f, TitleWidth, TitleHeight);
        public static ScreenBox Back() => new ScreenBox(-Width * 0.5f + BackMargin, FrameHeight * 0.5f - BackMargin - BackHeight, BackWidth, BackHeight);
        public static ScreenBox Numbers() => new ScreenBox(Width * 0.5f - NumbersEdge - NumbersWidth, FrameHeight * 0.5f - NumbersTop - NumbersHeight, NumbersWidth, NumbersHeight);
        /// <summary>The line of "Beavers: N" (top) and of "Houses: M" (under it), inside the plate.</summary>
        public static ScreenBox BeaversLine() { ScreenBox n = Numbers(); return new ScreenBox(n.X + 15f, n.YMax - NumbersLineGap - NumbersLine - 6f, n.Width - 30f, NumbersLine); }
        public static ScreenBox HousesLine() { ScreenBox n = Numbers(); return new ScreenBox(n.X + 15f, n.Y + 6f + NumbersLineGap, n.Width - 30f, NumbersLine); }

        /// <summary>Everything on the screen with a name, for this many burrows.</summary>
        public static List<KeyValuePair<string, ScreenBox>> Boxes(IList<LodgePlace> buildings, IList<LodgePlace> burrows, int shown)
        {
            var list = new List<KeyValuePair<string, ScreenBox>>();
            foreach (LodgePlace b in buildings)
            {
                list.Add(new KeyValuePair<string, ScreenBox>("building " + b.id, Box(b)));
            }
            list.Add(new KeyValuePair<string, ScreenBox>("title", Title()));
            list.Add(new KeyValuePair<string, ScreenBox>("back", Back()));
            list.Add(new KeyValuePair<string, ScreenBox>("numbers", Numbers()));
            for (int i = 0; i < burrows.Count && i < shown; i++) list.Add(new KeyValuePair<string, ScreenBox>("burrow " + burrows[i].id, Box(burrows[i])));
            return list;
        }

        public static bool Covers(ScreenBox a, ScreenBox b) =>
            Math.Min(a.XMax, b.XMax) - Math.Max(a.X, b.X) > Allowed && Math.Min(a.YMax, b.YMax) - Math.Max(a.Y, b.Y) > Allowed;

        public static int Overlaps(IList<KeyValuePair<string, ScreenBox>> boxes)
        {
            int count = 0;
            for (int i = 0; i < boxes.Count; i++)
                for (int j = i + 1; j < boxes.Count; j++)
                    if (Covers(boxes[i].Value, boxes[j].Value)) count++;
            return count;
        }

        /// <summary>The things are drawn from the top of the picture down: a thing lower on the screen (bigger y from the top) is nearer to us.</summary>
        public static List<LodgePlace> DrawOrder(IEnumerable<LodgePlace> things)
        {
            var list = new List<LodgePlace>(things);
            list.Sort((a, b) => a.y.CompareTo(b.y));
            return list;
        }

        public enum Lock { Open, Level, Locked }

        /// <summary>A building is open at its level; the Factory also needs the whole land restored, which no game has yet, so it stays locked.</summary>
        public static Lock StateOf(ChamberDef chamber, int level, int land)
        {
            if (chamber.Open(level, land)) return Lock.Open;
            return level < chamber.playerLevel ? Lock.Level : Lock.Locked;
        }
    }

    /// <summary>Where the camera of the map was when a screen opened over it, so that Back puts it there again (no Unity code).</summary>
    public class CameraBookmark
    {
        float x, y, size;
        bool saved;

        public void Save(float cameraX, float cameraY, float cameraSize)
        {
            x = cameraX; y = cameraY; size = cameraSize; saved = true;
        }

        /// <summary>False when nothing was saved.</summary>
        public bool Restore(out float cameraX, out float cameraY, out float cameraSize)
        {
            cameraX = x; cameraY = y; cameraSize = size;
            bool was = saved;
            saved = false;
            return was;
        }
    }
}

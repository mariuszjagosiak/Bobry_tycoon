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

    /// <summary>
    /// Where the base stands, and the houses of the beavers (no Unity code). Map pixels, rows counted downwards. The plots and the sources
    /// are in VillageDefaults (one list with their squares of the grid); the houses of the beavers follow the number of beavers.
    /// </summary>
    public static class BaseLayout
    {
        public const int MaxHouses = 12, Columns = 4;
        /// <summary>The distance of the places of the houses (map pixels): a house is 237 wide and 215 high, with room for the variation.</summary>
        public const float ColumnPitch = 300f, RowPitch = 260f;
        /// <summary>A house is up to this much bigger or smaller, and up to this many pixels away from its place.</summary>
        public const float ScaleSpread = 0.05f, JitterPixels = 10f;

        /// <summary>Houses of the beavers: ceil(beavers / perHouse), at least the first one, at most MaxHouses.</summary>
        public static int Houses(int beavers, int perHouse)
        {
            int per = Math.Max(1, perHouse);
            int houses = (Math.Max(0, beavers) + per - 1) / per;
            return Math.Min(MaxHouses, Math.Max(1, houses));
        }

        /// <summary>One place of a house: the shift from the first house (feet), and its scale.</summary>
        public struct HouseSlot { public float Dx, Dy, Scale; }

        static float Noise(int index, int salt)
        {
            double v = Math.Sin(index * 12.9898 + salt * 78.233) * 43758.5453;
            return (float)(v - Math.Floor(v));
        }

        /// <summary>
        /// The fixed list of places, always in this order: the first is the first house itself, the others fill a block of four columns
        /// to the left of it (away from the water) and then the rows below.
        /// </summary>
        public static HouseSlot Slot(int index)
        {
            if (index <= 0) return new HouseSlot { Scale = 1f };
            return new HouseSlot
            {
                Dx = -(index % Columns) * ColumnPitch + (Noise(index, 1) * 2f - 1f) * JitterPixels,
                Dy = (index / Columns) * RowPitch + (Noise(index, 2) * 2f - 1f) * JitterPixels,
                Scale = 1f + (Noise(index, 3) * 2f - 1f) * ScaleSpread
            };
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
    /// The inside of the Great Lodge (no Unity code): one full screen, laid out for the reference canvas 1920 x 1080 from its middle, y upwards.
    /// Four buildings in a row at the top, the houses of the beavers below, "Beavers" and "Houses" beside them, Back in the top left corner.
    /// </summary>
    public static class LodgeScreen
    {
        public const float Width = 1920f, Height = 1080f, Margin = 40f;
        public const float TileWidth = 440f, TileHeight = 330f, TilePitch = 460f, TileY = 170f;
        /// <summary>The letters on a building: at least 18 percent of its height.</summary>
        public const int NameFont = 60, StateFont = 60;
        public const float TitleY = 465f, TitleWidth = 700f, TitleHeight = 90f, TitleFont = 64f;
        /// <summary>Back: at least 125 canvas units each way (48 dp on a phone), this far from the corner of the safe area.</summary>
        public const float BackWidth = 240f, BackHeight = 130f, BackMargin = 50f, MinTouch = 125f;
        public const float HouseWidth = 143f, HouseHeight = 130f, HousePitchX = 190f, HousePitchY = 160f, ClusterX = -250f, ClusterFeetY = -170f;
        public const float LabelX = 520f, BeaversY = -200f, HousesY = -290f, LabelWidth = 620f, LabelHeight = 80f, LabelFont = 50f;

        public static float TileX(int index) => (index - 1.5f) * TilePitch;
        public static ScreenBox Tile(int index) => new ScreenBox(TileX(index) - TileWidth * 0.5f, TileY - TileHeight * 0.5f, TileWidth, TileHeight);
        public static ScreenBox Title() => new ScreenBox(-TitleWidth * 0.5f, TitleY - TitleHeight * 0.5f, TitleWidth, TitleHeight);
        public static ScreenBox Back() => new ScreenBox(-Width * 0.5f + BackMargin, Height * 0.5f - BackMargin - BackHeight, BackWidth, BackHeight);
        public static ScreenBox Beavers() => new ScreenBox(LabelX - LabelWidth * 0.5f, BeaversY - LabelHeight * 0.5f, LabelWidth, LabelHeight);
        public static ScreenBox Houses() => new ScreenBox(LabelX - LabelWidth * 0.5f, HousesY - LabelHeight * 0.5f, LabelWidth, LabelHeight);

        /// <summary>The place of a house on the screen: the 12 places of BaseLayout in four columns and three rows, with their small variation.</summary>
        public static ScreenBox House(int index)
        {
            BaseLayout.HouseSlot s = BaseLayout.Slot(index);
            int column = index % BaseLayout.Columns, row = index / BaseLayout.Columns;
            float jitterX = s.Dx + column * BaseLayout.ColumnPitch, jitterY = s.Dy - row * BaseLayout.RowPitch;
            float w = HouseWidth * s.Scale, h = HouseHeight * s.Scale;
            float centre = ClusterX + (column - (BaseLayout.Columns - 1) * 0.5f) * HousePitchX + jitterX;
            return new ScreenBox(centre - w * 0.5f, ClusterFeetY - row * HousePitchY - jitterY, w, h);
        }

        /// <summary>Everything on the screen with a name, for this many houses.</summary>
        public static List<KeyValuePair<string, ScreenBox>> Boxes(int houses)
        {
            var list = new List<KeyValuePair<string, ScreenBox>>();
            for (int i = 0; i < 4; i++) list.Add(new KeyValuePair<string, ScreenBox>("building " + i, Tile(i)));
            list.Add(new KeyValuePair<string, ScreenBox>("title", Title()));
            list.Add(new KeyValuePair<string, ScreenBox>("back", Back()));
            list.Add(new KeyValuePair<string, ScreenBox>("beavers", Beavers()));
            list.Add(new KeyValuePair<string, ScreenBox>("houses", Houses()));
            for (int i = 0; i < houses; i++) list.Add(new KeyValuePair<string, ScreenBox>("house " + i, House(i)));
            return list;
        }

        public static int Overlaps(IList<KeyValuePair<string, ScreenBox>> boxes)
        {
            int count = 0;
            for (int i = 0; i < boxes.Count; i++)
                for (int j = i + 1; j < boxes.Count; j++)
                    if (boxes[i].Value.Overlaps(boxes[j].Value)) count++;
            return count;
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

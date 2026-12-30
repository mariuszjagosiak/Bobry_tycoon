using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BeaverTown
{
    /// <summary>
    /// Turns SaveData into JSON text and back (no Unity code, testable outside Unity).
    /// Reads version 1 (wood and time only), 2 (also beavers and trips) 3 (also acorns, nuts and the dam) 4 (also the builders), 5 (also xp and orders) and 6 (also apples, mushrooms, carrots and the Log Dam) and 7 (two upgradable bridges instead of the dams) and 8 (also the tasks of the buildings, paused or running). 9 has the animal of an order. 10 adds the game clock and the start of a task (SaveFile adds the check sum). 11 has orders of any animal in every slot and the daily order. 12 has the daily order in one of the slots. 13 has one resource "nuts" for the acorns and nuts, clay, flint, the plots, the quests and the resource of a trip. 14 has the building of the Great Lodge chambers. 15 has the Forester's Nursery. Writes version 15.
    /// TryParse never throws: a bad text just returns false.
    /// </summary>
    public static class SaveCodec
    {
        // What the two old dams are as bridges.
        const int TwigBridgeLevel = 1;
        const int LogBridgeLevel = 3;
        const int MaxBridgeLevel = 100000;

        static string Num(double value)
        {
            if (double.IsNaN(value) || value < 0.0) value = 0.0;
            if (double.IsInfinity(value)) value = double.MaxValue;
            return value.ToString("R", CultureInfo.InvariantCulture);
        }

        // A JSON text value with quotes and escapes.
        static string Str(string text)
        {
            var sb = new StringBuilder("\"");
            foreach (char c in text ?? "")
            {
                if (c == '"') sb.Append("\\\"");
                else if (c == '\\') sb.Append("\\\\");
                else if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4"));
                else sb.Append(c);
            }
            return sb.Append('"').ToString();
        }

        static string Int(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        public static string ToJson(SaveData data)
        {
            var sb = new StringBuilder();
            sb.Append("{\n");
            sb.Append("  \"version\": ").Append(Int(SaveData.CurrentVersion)).Append(",\n");
            sb.Append("  \"wood\": ").Append(Num(data.wood)).Append(",\n");
            sb.Append("  \"lastSavedUtc\": ").Append(Int(data.lastSavedUtc)).Append(",\n");
            sb.Append("  \"nuts\": ").Append(Num(data.nuts)).Append(",\n");
            sb.Append("  \"clay\": ").Append(Num(data.clay)).Append(",\n");
            sb.Append("  \"flint\": ").Append(Num(data.flint)).Append(",\n");
            AppendVillage(sb, data);
            sb.Append("  \"bridges\": [");
            bool firstBridge = true;
            foreach (BridgeData bridge in data.bridges ?? new List<BridgeData>())
            {
                sb.Append(firstBridge ? "\n" : ",\n");
                firstBridge = false;
                AppendBridge(sb, bridge);
            }
            sb.Append(firstBridge ? "],\n" : "\n  ],\n");
            sb.Append("  \"apples\": ").Append(Num(data.apples)).Append(",\n");
            sb.Append("  \"mushrooms\": ").Append(Num(data.mushrooms)).Append(",\n");
            sb.Append("  \"carrots\": ").Append(Num(data.carrots)).Append(",\n");
            sb.Append("  \"sources\": [").Append(string.Join(", ", (data.sources ?? new List<string>()).ConvertAll(Str))).Append("],\n");
            if (data.clock != null)
            {
                ClockState c = data.clock;
                sb.Append("  \"clock\": { \"maxSeenUtc\": ").Append(Num(c.MaxSeenUtc)).Append(", \"anchorUtc\": ").Append(Num(c.AnchorUtc));
                sb.Append(", \"anchorMono\": ").Append(Num(c.AnchorMono)).Append(", \"bootId\": ").Append(Str(c.BootId));
                sb.Append(", \"fromServer\": ").Append(c.FromServer ? "true" : "false").Append(", \"everFromServer\": ").Append(c.EverFromServer ? "true" : "false");
                sb.Append(", \"devOffset\": ").Append(Num(c.DevOffset)).Append(" },\n");
            }
            sb.Append("  \"xp\": ").Append(Num(data.xp)).Append(",\n");
            sb.Append("  \"orders\": [");
            bool firstOrder = true;
            foreach (OrderSlot o in data.orders ?? new List<OrderSlot>())
            {
                sb.Append(firstOrder ? "\n" : ",\n");
                firstOrder = false;
                AppendOrder(sb, o);
            }
            sb.Append(firstOrder ? "],\n" : "\n  ],\n");
            sb.Append("  \"dailyDay\": ").Append(Int(data.dailyDay)).Append(",\n");
            sb.Append("  \"nextTripId\": ").Append(Int(data.nextTripId)).Append(",\n");

            sb.Append("  \"beavers\": [");
            bool first = true;
            foreach (Beaver b in data.beavers ?? new List<Beaver>())
            {
                sb.Append(first ? "\n" : ",\n");
                first = false;
                sb.Append("    { \"id\": ").Append(Int(b.id)).Append(", \"capacity\": ").Append(Num(b.capacity)).Append(", \"buildPower\": ").Append(Num(b.buildPower)).Append(" }");
            }
            sb.Append(first ? "],\n" : "\n  ],\n");

            sb.Append("  \"trips\": [");
            first = true;
            foreach (Trip t in data.trips ?? new List<Trip>())
            {
                sb.Append(first ? "\n" : ",\n");
                first = false;
                sb.Append("    { \"id\": ").Append(Int(t.id));
                sb.Append(", \"beaverIds\": [");
                for (int i = 0; i < t.beaverIds.Count; i++)
                {
                    if (i > 0) sb.Append(", ");
                    sb.Append(Int(t.beaverIds[i]));
                }
                sb.Append("], \"startUtc\": ").Append(Int(t.startUtc));
                sb.Append(", \"endUtc\": ").Append(Int(t.endUtc));
                sb.Append(", \"load\": ").Append(Num(t.load));
                if (t.resource != ResourceType.Wood) sb.Append(", \"resource\": \"").Append(t.resource.ToString()).Append('"');
                if (t.share != 1.0) sb.Append(", \"share\": ").Append(Num(t.share));
                sb.Append(", \"boosted\": ").Append(t.boosted ? "true" : "false").Append(" }");
            }
            sb.Append(first ? "]\n" : "\n  ]\n");
            sb.Append("}\n");
            return sb.ToString();
        }

        static void AppendVillage(StringBuilder sb, SaveData data)
        {
            sb.Append("  \"plots\": [");
            bool first = true;
            foreach (PlotData p in data.plots ?? new List<PlotData>())
            {
                sb.Append(first ? "\n" : ",\n");
                first = false;
                sb.Append("    { \"id\": ").Append(Str(p.id)).Append(", \"unlocked\": ").Append(p.unlocked ? "true" : "false");
                sb.Append(", \"level\": ").Append(Int(p.level));
                sb.Append(", \"buildTotalSeconds\": ").Append(Int(p.buildTotalSeconds)).Append(", \"buildEndUtc\": ").Append(Int(p.buildEndUtc)).Append(" }");
            }
            sb.Append(first ? "],\n" : "\n  ],\n");
            sb.Append("  \"questsDone\": [").Append(string.Join(", ", (data.questsDone ?? new List<string>()).ConvertAll(x => Str(x)))).Append("],\n");
            sb.Append("  \"lodgeBuilds\": [").Append(string.Join(", ", (data.lodgeBuilds ?? new List<LodgeBuildData>()).ConvertAll(b => "{ \"id\": " + Str(b.id) + ", \"startUtcMs\": " + Int(b.startUtcMs) + " }"))).Append("],\n");
            ForesterData f = data.forester ?? new ForesterData();
            sb.Append("  \"forester\": { \"level\": ").Append(Int(f.level)).Append(", \"targetLevel\": ").Append(Int(f.targetLevel));
            sb.Append(", \"buildTotalSeconds\": ").Append(Int(f.buildTotalSeconds)).Append(", \"buildEndUtc\": ").Append(Int(f.buildEndUtc)).Append(" },\n");
        }

        // Version 13: the plots and the finished quests.
        static bool ReadVillage(Dictionary<string, object> root, SaveData result, out string error)
        {
            error = null;
            if (!(Get(root, "plots") is List<object> plots)) { error = "missing plots list"; return false; }
            if (!(Get(root, "questsDone") is List<object> done)) { error = "missing quest list"; return false; }
            foreach (object item in plots)
            {
                var d = item as Dictionary<string, object>;
                if (d == null || !(Get(d, "id") is string id) || id.Length == 0
                    || !(Get(d, "unlocked") is bool unlocked)
                    || !GetLong(d, "level", out long level) || level < 0 || level > MaxBridgeLevel
                    || !GetLong(d, "buildTotalSeconds", out long total) || total < 0
                    || !GetLong(d, "buildEndUtc", out long end) || end < 0)
                { error = "bad plot"; return false; }
                var plot = new PlotData { id = id, unlocked = unlocked, level = (int)level, buildTotalSeconds = total, buildEndUtc = end };
                result.plots.Add(plot);
            }
            foreach (object item in done)
            {
                if (!(item is string id) || id.Length == 0) { error = "bad quest id"; return false; }
                result.questsDone.Add(id);
            }
            return true;
        }

        // Version 14: when the chambers of the Great Lodge were started.
        static bool ReadLodge(Dictionary<string, object> root, SaveData result, out string error)
        {
            error = null;
            if (!(Get(root, "lodgeBuilds") is List<object> list)) { error = "missing lodge builds list"; return false; }
            foreach (object item in list)
            {
                var d = item as Dictionary<string, object>;
                if (d == null || !(Get(d, "id") is string id) || id.Length == 0 || !GetLong(d, "startUtcMs", out long start) || start < 0) { error = "bad lodge build"; return false; }
                result.lodgeBuilds.Add(new LodgeBuildData { id = id, startUtcMs = start });
            }
            return true;
        }

        // Version 15: the Forester's Nursery. An older save has none: not built.
        static bool ReadForester(Dictionary<string, object> root, SaveData result, out string error)
        {
            error = null;
            var d = Get(root, "forester") as Dictionary<string, object>;
            if (d == null || !GetLong(d, "level", out long level) || level < 0 || level > MaxBridgeLevel
                || !GetLong(d, "targetLevel", out long target) || (target != 0 && target != level + 1)
                || !GetLong(d, "buildTotalSeconds", out long total) || total < 0
                || !GetLong(d, "buildEndUtc", out long end) || end < 0)
            { error = "bad forester"; return false; }
            result.forester = new ForesterData { level = (int)level, targetLevel = (int)target, buildTotalSeconds = total, buildEndUtc = end };
            return true;
        }

        static void AppendBridge(StringBuilder sb, BridgeData d)
        {
            if (d == null) d = new BridgeData();
            sb.Append("    { \"level\": ").Append(Int(d.level)).Append(", \"targetLevel\": ").Append(Int(d.targetLevel));
            sb.Append(", \"xpLevel\": ").Append(Int(d.xpLevel));
            sb.Append(", \"builderIds\": [").Append(string.Join(", ", (d.builderIds ?? new List<int>()).ConvertAll(x => Int(x))));
            sb.Append("], \"buildStartUtc\": ").Append(Int(d.buildStartUtc)).Append(", \"buildTotalSeconds\": ").Append(Int(d.buildTotalSeconds));
            sb.Append(", \"buildEndUtc\": ").Append(Int(d.buildEndUtc));
            sb.Append(", \"boosted\": ").Append(d.boosted ? "true" : "false");
            sb.Append(", \"builtAtUtc\": ").Append(Int(d.builtAtUtc)).Append(", \"lastCrossingUtc\": ").Append(Int(d.lastCrossingUtc));
            sb.Append(", \"crossings\": ").Append(Int(d.crossings));
            AppendTasks(sb, d.tasks);
            sb.Append(" }");
        }

        static void AppendTasks(StringBuilder sb, List<BuildingTask> tasks)
        {
            sb.Append(", \"tasks\": [");
            bool first = true;
            foreach (BuildingTask t in tasks ?? new List<BuildingTask>())
            {
                if (!first) sb.Append(", ");
                first = false;
                sb.Append("{ \"id\": ").Append(Str(t.id)).Append(", \"startUtc\": ").Append(Int(t.startUtc)).Append(", \"endUtc\": ").Append(Int(t.endUtc));
                sb.Append(", \"totalSeconds\": ").Append(Int(t.totalSeconds)).Append(", \"paused\": ").Append(t.paused ? "true" : "false");
                sb.Append(", \"remainingSeconds\": ").Append(Int(t.remainingSeconds)).Append(" }");
            }
            sb.Append(']');
        }

        static bool ReadTasks(Dictionary<string, object> building, List<BuildingTask> tasks, out string error)
        {
            error = null;
            if (!(Get(building, "tasks") is List<object> list)) { error = "missing tasks list"; return false; }
            foreach (object item in list)
            {
                var d = item as Dictionary<string, object>;
                if (d == null || !(Get(d, "id") is string id) || id.Length == 0
                    || !GetLong(d, "endUtc", out long end) || end < 0
                    || !GetLong(d, "totalSeconds", out long total) || total < 0
                    || !(Get(d, "paused") is bool paused)
                    || !GetLong(d, "remainingSeconds", out long remaining) || remaining < 0)
                { error = "bad task"; return false; }
                // Before version 10 a task had no start: it is worked out from its end.
                if (!GetLong(d, "startUtc", out long start) || start < 0) start = Math.Max(0, end - total);
                tasks.Add(new BuildingTask { id = id, startUtc = start, endUtc = end, totalSeconds = total, paused = paused, remainingSeconds = remaining });
            }
            return true;
        }

        public static bool TryParse(string json, out SaveData data, out string error)
        {
            data = null;
            error = null;

            if (string.IsNullOrWhiteSpace(json)) { error = "file is empty"; return false; }

            try
            {
                var root = MiniJson.Parse(json) as Dictionary<string, object>;
                if (root == null) { error = "not a JSON object"; return false; }

                if (!GetLong(root, "version", out long version)) { error = "missing or bad version"; return false; }
                if (version < 1 || version > SaveData.CurrentVersion) { error = "unsupported save version " + version; return false; }
                if (!GetNumber(root, "wood", out double wood) || wood < 0.0) { error = "missing or bad wood value"; return false; }
                if (!GetLong(root, "lastSavedUtc", out long saved) || saved < 0) { error = "missing or bad lastSavedUtc value"; return false; }

                var result = new SaveData { version = (int)version, wood = wood, lastSavedUtc = saved };

                if (version >= 2 && !ReadVersion2(root, result, (int)version, out error)) return false;
                if (version >= 3 && !ReadVersion3(root, result, (int)version, out error)) return false;
                if (version >= 13 && !ReadVillage(root, result, out error)) return false;
                if (version >= 14 && !ReadLodge(root, result, out error)) return false;
                if (version >= 15 && !ReadForester(root, result, out error)) return false;
                if (version >= 5 && !ReadVersion5(root, result, out error)) return false;
                if (version >= 6 && !ReadVersion6(root, result, out error)) return false;
                if (version >= 7)
                {
                    if (!ReadBridges(root, result, out error)) return false;
                }
                else if (!ReadDams(root, result, (int)version, out error)) return false;
                if (!ReadSources(root, result, out error)) return false;
                if (!ReadClock(root, result, out error)) return false;

                data = result;
                return true;
            }
            catch (Exception e)
            {
                data = null;
                error = e.Message;
                return false;
            }
        }

        static bool ReadClock(Dictionary<string, object> root, SaveData result, out string error)
        {
            error = null;
            if (!root.TryGetValue("clock", out object value)) return true;
            var d = value as Dictionary<string, object>;
            if (d == null || !GetNumber(d, "maxSeenUtc", out double max) || max < 0.0
                || !GetNumber(d, "anchorUtc", out double anchorUtc) || anchorUtc < 0.0
                || !GetNumber(d, "anchorMono", out double anchorMono) || anchorMono < 0.0
                || !(Get(d, "bootId") is string bootId)
                || !(Get(d, "fromServer") is bool fromServer) || !(Get(d, "everFromServer") is bool ever)
                || !GetNumber(d, "devOffset", out double offset) || offset < 0.0)
            { error = "bad clock"; return false; }
            result.clock = new ClockState { MaxSeenUtc = max, AnchorUtc = anchorUtc, AnchorMono = anchorMono, BootId = bootId,
                                            FromServer = fromServer, EverFromServer = ever };
#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
            result.clock.DevOffset = offset;
#endif
            return true;
        }

        // Optional in every version: a save without it just has no stored sources.
        static bool ReadSources(Dictionary<string, object> root, SaveData result, out string error)
        {
            error = null;
            if (!root.TryGetValue("sources", out object value)) return true;
            if (!(value is List<object> list)) { error = "bad sources list"; return false; }
            foreach (object item in list)
            {
                if (!(item is string id) || id.Length == 0) { error = "bad source id"; return false; }
                result.sources.Add(id);
            }
            return true;
        }

        static bool ReadVersion6(Dictionary<string, object> root, SaveData result, out string error)
        {
            error = null;
            if (!GetNumber(root, "apples", out double apples) || apples < 0.0) { error = "missing or bad apples value"; return false; }
            if (!GetNumber(root, "mushrooms", out double mushrooms) || mushrooms < 0.0) { error = "missing or bad mushrooms value"; return false; }
            if (!GetNumber(root, "carrots", out double carrots) || carrots < 0.0) { error = "missing or bad carrots value"; return false; }
            result.apples = apples;
            result.mushrooms = mushrooms;
            result.carrots = carrots;
            return true;
        }

        // Versions 1-6: the Twig Dam becomes bridge 1 at level 1, the Log Dam becomes bridge 2 at level 3.
        static bool ReadDams(Dictionary<string, object> root, SaveData result, int version, out string error)
        {
            error = null;
            var first = new BridgeData();
            var second = new BridgeData();
            if (version >= 3 && !ReadDam(root, "dam", version, TwigBridgeLevel, out first, out error)) return false;
            if (version >= 6 && !ReadDam(root, "logDam", version, LogBridgeLevel, out second, out error)) return false;

            // The xp of a dam was given once: it must not be given again.
            if (version >= 5)
            {
                if (!(Get(root, "damXpGranted") is bool granted)) { error = "missing damXpGranted"; return false; }
                first.xpLevel = granted ? TwigBridgeLevel : 0;
            }
            else first.xpLevel = first.level; // older saves: a built dam has been counted
            if (version >= 6)
            {
                if (!(Get(root, "logDamXpGranted") is bool granted)) { error = "missing logDamXpGranted"; return false; }
                // Without the xp yet, only the reward of level 3 (the old Log Dam) is still to come.
                if (second.Phase != BridgePhase.NotBuilt) second.xpLevel = granted ? LogBridgeLevel : LogBridgeLevel - 1;
            }
            result.bridges = new List<BridgeData> { first, second };
            return true;
        }

        static bool ReadBridges(Dictionary<string, object> root, SaveData result, out string error)
        {
            error = null;
            if (!(Get(root, "bridges") is List<object> list)) { error = "missing bridges list"; return false; }
            result.bridges = new List<BridgeData>();
            foreach (object item in list)
            {
                var d = item as Dictionary<string, object>;
                if (d == null || !GetLong(d, "level", out long level) || level < 0 || level > MaxBridgeLevel
                    || !GetLong(d, "targetLevel", out long target) || target < 0 || target > MaxBridgeLevel
                    || !GetLong(d, "xpLevel", out long xpLevel) || xpLevel < 0 || xpLevel > MaxBridgeLevel)
                { error = "bad bridge level"; return false; }
                if (!ReadBuild(d, true, out BridgeData bridge, out error)) return false;
                bridge.level = (int)level;
                bridge.targetLevel = (int)target;
                bridge.xpLevel = (int)xpLevel;
                // Version 7 had no tasks: none are lost.
                if (result.version >= 8 && !ReadTasks(d, bridge.tasks, out error)) return false;
                result.bridges.Add(bridge);
            }
            return true;
        }

        static bool ReadVersion5(Dictionary<string, object> root, SaveData result, out string error)
        {
            error = null;
            if (!GetNumber(root, "xp", out double xp) || xp < 0.0) { error = "missing or bad xp value"; return false; }
            if (!(Get(root, "orders") is List<object> orderList)) { error = "missing orders list"; return false; }
            result.xp = xp;

            result.orders = new List<OrderSlot>();
            foreach (object item in orderList)
            {
                if (!ReadOrder(item, false, out OrderSlot order, out error)) return false;
                result.orders.Add(order);
            }
            if (root.ContainsKey("dailyDay"))
            {
                if (!GetLong(root, "dailyDay", out long day) || day < 0) { error = "bad daily day"; return false; }
                result.dailyDay = day;
            }
            if (root.TryGetValue("daily", out object daily))
            {
                if (!ReadOrder(daily, true, out OrderSlot order, out error)) return false;
                result.daily = order;
            }
            return true;
        }

        static bool ReadOrder(object item, bool daily, out OrderSlot order, out string error)
        {
            order = null;
            error = null;
            var d = item as Dictionary<string, object>;
            if (d == null || !GetLong(d, "slot", out long slot) || slot < (daily ? -1 : 0) || slot > 1000
                || !(Get(d, "templateId") is string templateId)
                || !GetNumber(d, "xpReward", out double reward) || reward < 0.0
                || !(Get(d, "state") is string stateName) || !Enum.TryParse(stateName, false, out OrderState state) || !Enum.IsDefined(typeof(OrderState), state)
                || !GetLong(d, "waitEndUtc", out long waitEnd) || waitEnd < 0
                || !GetLong(d, "waitTotalSeconds", out long waitTotal) || waitTotal < 0
                || !(Get(d, "requirements") is List<object> reqList))
            { error = "bad order entry"; return false; }

            order = new OrderSlot { slot = (int)slot, templateId = templateId, xpReward = reward, state = state,
                                        waitEndUtc = waitEnd, waitTotalSeconds = waitTotal };
            if (d.TryGetValue("animal", out object animal))
            {
                if (!(animal is string name)) { error = "bad order animal"; return false; }
                order.animal = name;
            }
            if (d.TryGetValue("boosted", out object boosted))
            {
                if (!(boosted is bool once)) { error = "bad order boost"; return false; }
                order.boosted = once;
            }
            if (d.TryGetValue("daily", out object isDaily))
            {
                if (!(isDaily is bool one)) { error = "bad order daily"; return false; }
                order.daily = one;
            }
            if (!ReadAmounts(reqList, order.requirements)) { error = "bad order requirement"; return false; }
            if (d.TryGetValue("rewards", out object rewards)
                && (!(rewards is List<object> rewardList) || !ReadAmounts(rewardList, order.rewards)))
            { error = "bad order reward"; return false; }
            return true;
        }

        static void AppendOrder(StringBuilder sb, OrderSlot o)
        {
            sb.Append("    { \"slot\": ").Append(Int(o.slot)).Append(", \"templateId\": ").Append(Str(o.templateId));
            if (!string.IsNullOrEmpty(o.animal)) sb.Append(", \"animal\": ").Append(Str(o.animal)); // version 9
            if (o.boosted) sb.Append(", \"boosted\": true");
            if (o.daily) sb.Append(", \"daily\": true"); // version 12
            sb.Append(", \"xpReward\": ").Append(Num(o.xpReward)).Append(", \"state\": \"").Append(o.state.ToString());
            sb.Append("\", \"waitEndUtc\": ").Append(Int(o.waitEndUtc)).Append(", \"waitTotalSeconds\": ").Append(Int(o.waitTotalSeconds));
            sb.Append(", \"requirements\": [");
            for (int i = 0; i < o.requirements.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append("{ \"resource\": \"").Append(o.requirements[i].resource.ToString()).Append("\", \"amount\": ").Append(Num(o.requirements[i].amount)).Append(" }");
            }
            sb.Append("]");
            if (o.rewards != null && o.rewards.Count > 0) // optional
            {
                sb.Append(", \"rewards\": [");
                for (int i = 0; i < o.rewards.Count; i++)
                {
                    if (i > 0) sb.Append(", ");
                    sb.Append("{ \"resource\": \"").Append(o.rewards[i].resource.ToString()).Append("\", \"amount\": ").Append(Num(o.rewards[i].amount)).Append(" }");
                }
                sb.Append("]");
            }
            sb.Append(" }");
        }

        static bool ReadAmounts(List<object> list, List<OrderRequirement> into)
        {
            foreach (object item in list)
            {
                var r = item as Dictionary<string, object>;
                if (r == null || !(Get(r, "resource") is string resName) || !TryResource(resName, out ResourceType resource)
                    || !GetNumber(r, "amount", out double amount) || amount <= 0.0)
                    return false;
                into.Add(new OrderRequirement { resource = resource, amount = amount });
            }
            return true;
        }

        // A resource by its name. "Acorns" of an older save are nuts now.
        static bool TryResource(string name, out ResourceType resource)
        {
            if (name == "Acorns") name = "Nuts";
            return Enum.TryParse(name, false, out resource) && Enum.IsDefined(typeof(ResourceType), resource) && resource.ToString() == name;
        }

        static bool ReadVersion3(Dictionary<string, object> root, SaveData result, int version, out string error)
        {
            error = null;
            double acorns = 0.0, clay = 0.0, flint = 0.0;
            if (version < 13 && (!GetNumber(root, "acorns", out acorns) || acorns < 0.0)) { error = "missing or bad acorns value"; return false; }
            if (!GetNumber(root, "nuts", out double nuts) || nuts < 0.0) { error = "missing or bad nuts value"; return false; }
            if (version >= 13 && (!GetNumber(root, "clay", out clay) || clay < 0.0)) { error = "missing or bad clay value"; return false; }
            if (version >= 13 && (!GetNumber(root, "flint", out flint) || flint < 0.0)) { error = "missing or bad flint value"; return false; }
            // Acorns and nuts are one resource now: an old save gets the sum.
            result.nuts = Math.Min(double.MaxValue, acorns + nuts);
            result.clay = clay;
            result.flint = flint;
            return true;
        }

        // One dam of an old save as a bridge (builtLevel = the level it stands for).
        static bool ReadDam(Dictionary<string, object> root, string key, int version, int builtLevel, out BridgeData bridge, out string error)
        {
            bridge = null;
            error = null;
            var d = Get(root, key) as Dictionary<string, object>;
            if (d == null) { error = "missing " + key; return false; }
            if (!(Get(d, "state") is string state) || !Enum.TryParse(state, false, out BridgePhase phase) || !Enum.IsDefined(typeof(BridgePhase), phase))
            { error = "bad dam state"; return false; }
            if (!ReadBuild(d, version >= 4, out bridge, out error)) return false;
            if (phase == BridgePhase.Built) bridge.level = builtLevel;
            else if (phase == BridgePhase.Building) bridge.targetLevel = builtLevel;
            return true;
        }

        // The times, builders and crossings (the same fields for a bridge and for an old dam).
        static bool ReadBuild(Dictionary<string, object> d, bool withBuilders, out BridgeData bridge, out string error)
        {
            bridge = null;
            error = null;
            if (!GetLong(d, "buildEndUtc", out long buildEnd) || buildEnd < 0
                || !(Get(d, "boosted") is bool boosted)
                || !GetLong(d, "builtAtUtc", out long builtAt) || builtAt < 0
                || !GetLong(d, "lastCrossingUtc", out long lastCrossing) || lastCrossing < 0
                || !GetLong(d, "crossings", out long crossings) || crossings < 0)
            { error = "bad construction data"; return false; }

            var builders = new List<int>();
            long buildStart = 0, buildTotal = 0;
            if (withBuilders)
            {
                if (!(Get(d, "builderIds") is List<object> ids)
                    || !GetLong(d, "buildStartUtc", out buildStart) || buildStart < 0
                    || !GetLong(d, "buildTotalSeconds", out buildTotal) || buildTotal < 0)
                { error = "bad builders"; return false; }
                foreach (object idItem in ids)
                {
                    if (!(idItem is long builderId) || builderId < 1 || builderId > int.MaxValue) { error = "bad builder id"; return false; }
                    builders.Add((int)builderId);
                }
            }

            bridge = new BridgeData { builderIds = builders, buildStartUtc = buildStart, buildTotalSeconds = buildTotal, buildEndUtc = buildEnd,
                                      boosted = boosted, builtAtUtc = builtAt, lastCrossingUtc = lastCrossing, crossings = crossings };
            return true;
        }

        static bool ReadVersion2(Dictionary<string, object> root, SaveData result, int version, out string error)
        {
            error = null;

            if (!(Get(root, "beavers") is List<object> beaverList)) { error = "missing beavers list"; return false; }
            if (!(Get(root, "trips") is List<object> tripList)) { error = "missing trips list"; return false; }

            result.beavers = new List<Beaver>();
            foreach (object item in beaverList)
            {
                var d = item as Dictionary<string, object>;
                if (d == null || !GetLong(d, "id", out long id) || id < 1 || id > int.MaxValue
                    || !GetNumber(d, "capacity", out double capacity) || capacity < 0.0)
                { error = "bad beaver entry"; return false; }
                // buildPower exists from version 4 on (0 = "use the default from the balance").
                double buildPower = 0.0;
                if (version >= 4 && (!GetNumber(d, "buildPower", out buildPower) || buildPower < 0.0))
                { error = "bad beaver build power"; return false; }
                result.beavers.Add(new Beaver { id = (int)id, capacity = capacity, buildPower = buildPower });
            }

            int maxTripId = 0;
            foreach (object item in tripList)
            {
                var d = item as Dictionary<string, object>;
                if (d == null || !GetLong(d, "id", out long id) || id < 1 || id > int.MaxValue
                    || !(Get(d, "beaverIds") is List<object> ids)
                    || !GetLong(d, "startUtc", out long start) || start < 0
                    || !GetLong(d, "endUtc", out long end) || end < 0
                    || !GetNumber(d, "load", out double load) || load < 0.0
                    || !(Get(d, "boosted") is bool boosted))
                { error = "bad trip entry"; return false; }

                var trip = new Trip { id = (int)id, startUtc = start, endUtc = end, load = load, boosted = boosted };
                if (d.ContainsKey("resource"))
                {
                    if (!(Get(d, "resource") is string goods) || !TryResource(goods, out ResourceType resource)) { error = "bad trip resource"; return false; }
                    trip.resource = resource;
                }
                if (d.ContainsKey("share"))
                {
                    if (!GetNumber(d, "share", out double share) || share <= 0.0) { error = "bad trip share"; return false; }
                    trip.share = share;
                }
                foreach (object idItem in ids)
                {
                    if (!(idItem is long beaverId) || beaverId < 1 || beaverId > int.MaxValue) { error = "bad beaver id in a trip"; return false; }
                    trip.beaverIds.Add((int)beaverId);
                }
                result.trips.Add(trip);
                if (trip.id > maxTripId) maxTripId = trip.id;
            }

            // nextTripId is optional: if it is missing or too small, take the next free number.
            long next = 0;
            GetLong(root, "nextTripId", out next);
            result.nextTripId = (int)Math.Min(int.MaxValue - 1, Math.Max(Math.Max(next, maxTripId + 1L), 1L));
            return true;
        }

        static object Get(Dictionary<string, object> d, string key)
        {
            return d.TryGetValue(key, out object value) ? value : null;
        }

        // Whole numbers only (a value like 1.5 is rejected).
        static bool GetLong(Dictionary<string, object> d, string key, out long value)
        {
            value = 0;
            if (!d.TryGetValue(key, out object o) || !(o is long l)) return false;
            value = l;
            return true;
        }

        static bool GetNumber(Dictionary<string, object> d, string key, out double value)
        {
            value = 0.0;
            if (!d.TryGetValue(key, out object o)) return false;
            if (o is long l) value = l;
            else if (o is double x) value = x;
            else return false;
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}

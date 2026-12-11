using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BeaverTown
{
    /// <summary>
    /// Turns SaveData into JSON text and back (no Unity code, testable outside Unity).
    /// Reads version 1 (wood and time only), 2 (also beavers and trips) 3 (also acorns, nuts and the dam) and 4 (also the builders). Writes version 4.
    /// TryParse never throws: a bad text just returns false.
    /// </summary>
    public static class SaveCodec
    {
        static string Num(double value)
        {
            if (double.IsNaN(value) || value < 0.0) value = 0.0;
            if (double.IsInfinity(value)) value = double.MaxValue;
            return value.ToString("R", CultureInfo.InvariantCulture);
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
            sb.Append("  \"acorns\": ").Append(Num(data.acorns)).Append(",\n");
            sb.Append("  \"nuts\": ").Append(Num(data.nuts)).Append(",\n");
            DamData d = data.dam ?? new DamData();
            sb.Append("  \"dam\": { \"state\": \"").Append(d.phase.ToString()).Append("\", \"builderIds\": [").Append(string.Join(", ", (d.builderIds ?? new List<int>()).ConvertAll(x => Int(x))));
            sb.Append("], \"buildStartUtc\": ").Append(Int(d.buildStartUtc)).Append(", \"buildTotalSeconds\": ").Append(Int(d.buildTotalSeconds));
            sb.Append(", \"buildEndUtc\": ").Append(Int(d.buildEndUtc));
            sb.Append(", \"boosted\": ").Append(d.boosted ? "true" : "false");
            sb.Append(", \"builtAtUtc\": ").Append(Int(d.builtAtUtc)).Append(", \"lastCrossingUtc\": ").Append(Int(d.lastCrossingUtc));
            sb.Append(", \"crossings\": ").Append(Int(d.crossings)).Append(" },\n");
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
                sb.Append(", \"boosted\": ").Append(t.boosted ? "true" : "false").Append(" }");
            }
            sb.Append(first ? "]\n" : "\n  ]\n");
            sb.Append("}\n");
            return sb.ToString();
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
                if (version < 1 || version > 4) { error = "unsupported save version " + version; return false; }
                if (!GetNumber(root, "wood", out double wood) || wood < 0.0) { error = "missing or bad wood value"; return false; }
                if (!GetLong(root, "lastSavedUtc", out long saved) || saved < 0) { error = "missing or bad lastSavedUtc value"; return false; }

                var result = new SaveData { version = (int)version, wood = wood, lastSavedUtc = saved };

                if (version >= 2 && !ReadVersion2(root, result, (int)version, out error)) return false;
                if (version >= 3 && !ReadVersion3(root, result, (int)version, out error)) return false;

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

        static bool ReadVersion3(Dictionary<string, object> root, SaveData result, int version, out string error)
        {
            error = null;
            if (!GetNumber(root, "acorns", out double acorns) || acorns < 0.0) { error = "missing or bad acorns value"; return false; }
            if (!GetNumber(root, "nuts", out double nuts) || nuts < 0.0) { error = "missing or bad nuts value"; return false; }
            result.acorns = acorns;
            result.nuts = nuts;

            var d = Get(root, "dam") as Dictionary<string, object>;
            if (d == null) { error = "missing dam"; return false; }
            if (!(Get(d, "state") is string state) || !Enum.TryParse(state, false, out DamPhase phase) || !Enum.IsDefined(typeof(DamPhase), phase))
            { error = "bad dam state"; return false; }
            if (!GetLong(d, "buildEndUtc", out long buildEnd) || buildEnd < 0
                || !(Get(d, "boosted") is bool boosted)
                || !GetLong(d, "builtAtUtc", out long builtAt) || builtAt < 0
                || !GetLong(d, "lastCrossingUtc", out long lastCrossing) || lastCrossing < 0
                || !GetLong(d, "crossings", out long crossings) || crossings < 0)
            { error = "bad dam data"; return false; }

            var builders = new List<int>();
            long buildStart = 0, buildTotal = 0;
            if (version >= 4)
            {
                if (!(Get(d, "builderIds") is List<object> ids)
                    || !GetLong(d, "buildStartUtc", out buildStart) || buildStart < 0
                    || !GetLong(d, "buildTotalSeconds", out buildTotal) || buildTotal < 0)
                { error = "bad dam builders"; return false; }
                foreach (object idItem in ids)
                {
                    if (!(idItem is long builderId) || builderId < 1 || builderId > int.MaxValue) { error = "bad builder id"; return false; }
                    builders.Add((int)builderId);
                }
            }

            result.dam = new DamData { builderIds = builders, buildStartUtc = buildStart, buildTotalSeconds = buildTotal, phase = phase, buildEndUtc = buildEnd, boosted = boosted, builtAtUtc = builtAt,
                                       lastCrossingUtc = lastCrossing, crossings = crossings };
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

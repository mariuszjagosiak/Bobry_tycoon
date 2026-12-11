using System;
using System.Globalization;

namespace BeaverTown
{
    /// <summary>
    /// Turns SaveData into JSON text and back. Small hand-written parser (no Unity code),
    /// so it can be tested outside Unity. Never throws: a bad text just returns false.
    /// </summary>
    public static class SaveCodec
    {
        public static string ToJson(SaveData data)
        {
            double wood = data.wood;
            if (double.IsNaN(wood) || wood < 0.0) wood = 0.0;
            if (double.IsInfinity(wood)) wood = double.MaxValue;

            return "{\n" +
                   "  \"version\": " + data.version.ToString(CultureInfo.InvariantCulture) + ",\n" +
                   "  \"wood\": " + wood.ToString("R", CultureInfo.InvariantCulture) + ",\n" +
                   "  \"lastSavedUtc\": " + data.lastSavedUtc.ToString(CultureInfo.InvariantCulture) + "\n" +
                   "}\n";
        }

        public static bool TryParse(string json, out SaveData data, out string error)
        {
            data = null;
            error = null;

            if (string.IsNullOrWhiteSpace(json)) { error = "file is empty"; return false; }
            string text = json.Trim();
            if (text.Length < 2 || text[0] != '{' || text[text.Length - 1] != '}')
            {
                error = "not a JSON object";
                return false;
            }

            bool hasVersion = false, hasWood = false, hasTime = false;
            int version = 0;
            double wood = 0.0;
            long time = 0;

            string body = text.Substring(1, text.Length - 2);
            foreach (string pair in body.Split(','))
            {
                if (pair.Trim().Length == 0) continue;

                int colon = pair.IndexOf(':');
                if (colon < 0) { error = "missing ':' in \"" + pair.Trim() + "\""; return false; }

                string key = pair.Substring(0, colon).Trim();
                string value = pair.Substring(colon + 1).Trim();
                if (key.Length < 2 || key[0] != '"' || key[key.Length - 1] != '"')
                {
                    error = "bad key " + key;
                    return false;
                }
                key = key.Substring(1, key.Length - 2);

                switch (key)
                {
                    case "version":
                        if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out version))
                        { error = "bad version value"; return false; }
                        hasVersion = true;
                        break;
                    case "wood":
                        if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out wood)
                            || double.IsNaN(wood) || double.IsInfinity(wood) || wood < 0.0)
                        { error = "bad wood value"; return false; }
                        hasWood = true;
                        break;
                    case "lastSavedUtc":
                        if (!long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out time) || time < 0)
                        { error = "bad lastSavedUtc value"; return false; }
                        hasTime = true;
                        break;
                    // Unknown keys are ignored, so newer saves with extra fields still load.
                }
            }

            if (!hasVersion || !hasWood || !hasTime) { error = "missing field (version, wood or lastSavedUtc)"; return false; }
            if (version != SaveData.CurrentVersion) { error = "unsupported save version " + version; return false; }

            data = new SaveData { version = version, wood = wood, lastSavedUtc = time };
            return true;
        }
    }
}

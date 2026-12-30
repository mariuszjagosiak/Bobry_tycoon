#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BeaverTown
{
    public enum StepKind { Command, Expect, Remember, Unknown }

    /// <summary>One line of a scenario file.</summary>
    public class ScenarioStep
    {
        public int Line;
        /// <summary>The line as written (without the comment).</summary>
        public string Text;
        public StepKind Kind;
        /// <summary>Command: the words that name it ("reset save"), lower case.</summary>
        public string Key;
        /// <summary>Command: what follows the name. Remember: the query.</summary>
        public string[] Args = new string[0];
        /// <summary>Expect: "not" in front.</summary>
        public bool Not;
        /// <summary>Expect and remember: the question, as words.</summary>
        public string[] Query = new string[0];
        /// <summary>Expect: the comparison ("==", "!=", "&lt;", ... "contains"); empty = the answer must be "true".</summary>
        public string Op = "";
        /// <summary>Expect: what to compare with; "$name" is a remembered value.</summary>
        public string Value = "";
        /// <summary>Remember: the name. </summary>
        public string Name = "";
        /// <summary>Unknown: why the line cannot be run.</summary>
        public string Error;
    }

    /// <summary>
    /// Turns the text of a scenario into steps. One command on a line, "#" starts a comment, "double quotes" keep
    /// words together. A line that cannot be understood is a step of the kind Unknown (it fails when it is run).
    /// No Unity code.
    /// </summary>
    /// <summary>Which button closes the open window (no Unity code): Close, Cancel, the second button, or the only button when it says OK.</summary>
    public static class WindowClose
    {
        public static readonly string[] Names = { "CloseButton", "CancelButton", "SecondaryButton", "PrimaryButton" };

        public const string Back = "BackButton";

        /// <summary>The Back button of the Great Lodge screen (it is not a window to close: its own command presses it), or -1.</summary>
        public static int PickBack(IList<string> names)
        {
            for (int i = 0; i < names.Count; i++) if (names[i] == Back) return i;
            return -1;
        }

        /// <summary>The index of the button to press, or -1. A "PrimaryButton" is pressed only if its label is the OK of a message.</summary>
        public static int Pick(IList<string> names, IList<string> labels, string ok)
        {
            foreach (string wanted in Names)
                for (int i = 0; i < names.Count; i++)
                    if (names[i] == wanted && (wanted != "PrimaryButton" || labels[i] == ok)) return i;
            return -1;
        }
    }

    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class ScenarioParser
    {
        /// <summary>The commands and how many words must follow them at least.</summary>
        public static readonly Dictionary<string, int> Commands = new Dictionary<string, int>
        {
            { "reset save", 0 }, { "restart session", 0 }, { "install save", 1 },
            { "set level", 1 }, { "level up", 0 }, { "add resource", 2 },
            { "tap", 1 }, { "send beavers", 1 }, { "set beavers", 1 }, { "add beavers", 1 }, { "lodge scale", 1 }, { "dump layout", 1 }, { "close window", 0 }, { "close all", 1 }, { "close lodge", 0 }, { "build time", 1 }, { "lodge built", 1 }, { "measure lodge", 1 }, { "allow violations", 0 }, { "focus", 1 }, { "advance time", 1 },
            { "hide ui", 0 }, { "show ui", 0 }, { "toggle grid", 0 }, { "zoom out", 0 }, { "zoom in", 0 }, { "zoom to", 1 },
            { "screenshot", 1 }, { "build bridge", 2 }, { "build plot", 1 }, { "build forester", 0 }, { "set forester", 1 }, { "deliver order", 1 },
            { "trade", 3 }, { "discard", 2 }, { "clear banners", 0 }, { "wait", 1 }, { "grid on", 0 }, { "grid off", 0 }, { "paths on", 0 }, { "paths off", 0 }, { "pathnames on", 0 }, { "pathnames off", 0 }, { "show scenarios", 0 }, { "hide scenarios", 0 }, { "mark resources", 0 }, { "camera to", 1 }, { "camera at", 2 }, { "camera back", 0 }
        };

        /// <summary>What a scenario may ask: the beginning of every question the game answers.</summary>
        public static readonly string[] Questions =
        {
            "level", "xp", "resource", "capacity", "traded", "banners", "window open", "window title", "window body", "window icon",
            "window load", "window buttons inside frame", "lodge screen", "lodge chambers", "source panel", "plot panel", "gained", "plot built", "plots built", "plot building", "quest active", "quest done", "sign visible",
            "sign gray", "signs left", "signs right", "button visible", "trips running", "trips duplicates", "trips resource",
            "trips remaining", "beavers free", "beavers total", "dev panel inside screen", "beavers walking", "orders count", "orders ready", "market fee", "trade preview",
            "ui hidden", "grid shown", "grid fog overlaps", "grid fog line overlaps", "whole map", "farthest view", "instant transitions", "lodge builder visible", "lodge puffs", "great lodge cell", "great lodge clear of water", "great lodge overlaps", "great lodge stage", "great lodge stage sprite loaded", "great lodge stage in frame", "lodge new burrow alpha", "map build dust active", "map build dust outside", "map dust before work", "clay pit", "clay pit beaver", "trips waiting", "storage full shown", "lodge build dust active", "lodge build dust outside", "lodge builder path worst", "lodge shadows drawn", "lodge shadow mismatch", "lodge building usable", "lodge tap building", "lodge builder work changes", "beaver path crosses obstacle", "door state", "map routes have graph", "map routes at lodge door", "map bridge work point on bank", "map graph fallbacks", "map graph ways", "map route problems", "map off graph worst", "map off graph report", "lodge beaver facing", "map beaver facing", "lodge blocked edges", "lodge zigzag ways", "paths shown", "path names shown", "lodge building scale", "lodge buildings covering", "lodge buildings off screen", "beaver walk speed", "animal walk speed", "lodge builder speed", "lodge expected builder speed", "lodge burrow door state", "map door state", "door open when beaver at threshold", "door closed when no beaver near", "beaver alpha", "beaver starts at lodge door", "lodge burrow door used", "map beaver path crosses obstacle", "map beaver work point centred", "beaver work point centred", "beaver work point outside building", "beaver start at door", "beaver visible at screen bottom", "bridge", "window title gap", "market slider",
            "trips list overlaps", "map texts hidden", "map texts under window", "hud under window", "hud column problems", "level panel problems", "map padlocks", "empty signs visible", "empty bubbles visible", "plots overlap", "beaver houses", "lodge background difference", "lodge building difference", "lodge burrow difference", "shown window", "lodge signs", "lodge padlocks", "lodge needs", "lodge wrong needs", "lodge sign problems", "lodge locked buildings drawn", "lodge padlocks on buildings", "lodge sign padlocks", "lodge closed buildings", "lodge sign overlaps", "lodge numbers", "lodge sign at building base", "lodge open signs drawn", "lodge closed signs drawn", "lodge sign text margins", "lodge sign least margin", "lodge sign lines", "lodge name lines", "lodge sign covers building", "lodge dev buttons over numbers", "lodge texts outside", "construction window",
            "coming soon texts", "market preview overlaps bar",
            "forest trees", "forest old trees", "forest trees in area", "forest problems", "mountains", "mountain problems", "mountains on paths", "paths blocked by landscape",
            "forester level", "forester state", "forester picture", "forester window", "forester rows", "window seconds",
            "flint work point problems", "flint cells", "far small texts", "zoom now", "far zoom", "frame rate", "memory mb", "mountain overlap", "mountain empty cells", "mountain obstacles", "mountain rectangles"
        };

        /// <summary>
        /// The question of these words: the longest known question that begins them (word by word), or null. The game and the
        /// tests use this one code, so a question that is not known here is known nowhere.
        /// </summary>
        public static string Question(string[] words, out int used)
        {
            string found = null;
            used = 0;
            if (words == null) return null;
            foreach (string q in Questions)
            {
                string[] parts = q.Split(' ');
                if (parts.Length > words.Length || parts.Length <= used) continue;
                bool same = true;
                for (int i = 0; i < parts.Length && same; i++) same = string.Equals(parts[i], words[i], StringComparison.OrdinalIgnoreCase);
                if (!same) continue;
                found = q;
                used = parts.Length;
            }
            return found;
        }

        /// <summary>Marks the steps that ask what nobody answers (the game runs them as failures at once).</summary>
        public static int MarkUnknownQuestions(List<ScenarioStep> steps)
        {
            int count = 0;
            foreach (ScenarioStep step in steps)
            {
                if ((step.Kind != StepKind.Expect && step.Kind != StepKind.Remember) || Question(step.Query, out _) != null) continue;
                Fail(step, "unknown question: " + string.Join(" ", step.Query));
                count++;
            }
            return count;
        }

        static readonly string[] Operators = { "==", "!=", "<=", ">=", "<", ">", "contains" };

        public static List<ScenarioStep> Parse(string text)
        {
            var steps = new List<ScenarioStep>();
            string[] lines = (text ?? "").Replace("\r\n", "\n").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                List<string> words = Words(lines[i], out string error);
                if (words.Count == 0 && error == null) continue;
                var step = new ScenarioStep { Line = i + 1, Text = string.Join(" ", words) };
                if (error != null) Fail(step, error);
                else Fill(step, words);
                steps.Add(step);
            }
            return steps;
        }

        static void Fail(ScenarioStep step, string why)
        {
            step.Kind = StepKind.Unknown;
            step.Error = why;
        }

        static void Fill(ScenarioStep step, List<string> words)
        {
            string first = words[0].ToLowerInvariant();
            if (first == "expect") { Expect(step, words); return; }
            if (first == "remember") { Remember(step, words); return; }

            string key = null;
            int used = 0;
            if (words.Count >= 2 && Commands.ContainsKey(first + " " + words[1].ToLowerInvariant())) { key = first + " " + words[1].ToLowerInvariant(); used = 2; }
            else if (Commands.ContainsKey(first)) { key = first; used = 1; }
            if (key == null) { Fail(step, "unknown command: " + words[0]); return; }
            if (words.Count - used < Commands[key]) { Fail(step, "'" + key + "' needs " + Commands[key] + " more word(s)"); return; }
            step.Kind = StepKind.Command;
            step.Key = key;
            step.Args = words.GetRange(used, words.Count - used).ToArray();
        }

        static void Expect(ScenarioStep step, List<string> words)
        {
            int at = 1;
            if (words.Count > at && words[at].ToLowerInvariant() == "not") { step.Not = true; at++; }
            int op = -1;
            for (int i = at; i < words.Count && op < 0; i++)
                if (Array.IndexOf(Operators, words[i].ToLowerInvariant()) >= 0) op = i;
            int end = op < 0 ? words.Count : op;
            if (end <= at) { Fail(step, "expect: what is asked?"); return; }
            step.Query = words.GetRange(at, end - at).ToArray();
            if (op >= 0)
            {
                if (op + 1 >= words.Count) { Fail(step, "expect: nothing after '" + words[op] + "'"); return; }
                step.Op = words[op].ToLowerInvariant();
                step.Value = string.Join(" ", words.GetRange(op + 1, words.Count - op - 1));
            }
            step.Kind = StepKind.Expect;
        }

        static void Remember(ScenarioStep step, List<string> words)
        {
            if (words.Count < 4 || words[2] != "=") { Fail(step, "remember: write 'remember NAME = question'"); return; }
            step.Kind = StepKind.Remember;
            step.Name = words[1].TrimStart('$').ToLowerInvariant();
            step.Query = words.GetRange(3, words.Count - 3).ToArray();
        }

        /// <summary>The words of a line: split at spaces, "quoted words" together, the comment cut off.</summary>
        public static List<string> Words(string line, out string error)
        {
            error = null;
            var words = new List<string>();
            var word = new StringBuilder();
            bool quoted = false, any = false;
            foreach (char c in line ?? "")
            {
                if (c == '"') { quoted = !quoted; any = true; continue; }
                if (c == '#' && !quoted) break;
                if (char.IsWhiteSpace(c) && !quoted)
                {
                    if (any) words.Add(word.ToString());
                    word.Clear();
                    any = false;
                    continue;
                }
                word.Append(c);
                any = true;
            }
            if (quoted) error = "a quote is not closed";
            if (any) words.Add(word.ToString());
            return words;
        }

        /// <summary>"90", "30s", "5m", "2h" in seconds.</summary>
        public static bool TryParseSeconds(string text, out double seconds)
        {
            seconds = 0.0;
            if (string.IsNullOrEmpty(text)) return false;
            double factor = 1.0;
            string number = text;
            char last = char.ToLowerInvariant(text[text.Length - 1]);
            if (last == 's' || last == 'm' || last == 'h')
            {
                factor = last == 'h' ? 3600.0 : last == 'm' ? 60.0 : 1.0;
                number = text.Substring(0, text.Length - 1);
            }
            if (!double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || double.IsNaN(value) || value < 0.0) return false;
            seconds = value * factor;
            return true;
        }
    }
}
#endif

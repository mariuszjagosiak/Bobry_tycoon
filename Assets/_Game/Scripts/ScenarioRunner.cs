#if UNITY_EDITOR || UNITY_ENABLE_CHECKS
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace BeaverTown
{
    /// <summary>What a scenario needs from the game. The game implements it; the tests use a fake.</summary>
    public interface IScenarioHost
    {
        /// <summary>Does a command. Null = done; "ok: text" = done, with a note for the report; any other text = failed.</summary>
        string Do(string key, string[] args);
        /// <summary>The answer to a question, as text ("true"/"false" for yes/no). Throws ScenarioError for a question it does not know.</summary>
        string Ask(string[] query);
    }

    /// <summary>A step that cannot be done or asked (not a bug of the runner).</summary>
    public class ScenarioError : Exception
    {
        public ScenarioError(string message) : base(message) { }
    }

    public class StepResult
    {
        public ScenarioStep Step;
        public bool Ok;
        public string Detail = "";
    }

    /// <summary>The steps of one scenario with OK or FAIL.</summary>
    public class ScenarioReport
    {
        public string Name = "";
        public readonly List<StepResult> Results = new List<StepResult>();
        /// <summary>The violations (checks.log) written while the scenario ran, one line each.</summary>
        public readonly List<string> Violations = new List<string>();
        /// <summary>The exceptions and errors of the Unity log while the scenario ran (the first line of each).</summary>
        public readonly List<string> LogErrors = new List<string>();

        public int OkCount { get { int n = 0; foreach (StepResult r in Results) if (r.Ok) n++; return n; } }
        public int FailCount => Results.Count - OkCount;

        public string Summary => OkCount + " OK, " + FailCount + " FAIL";

        public string ToText()
        {
            var sb = new StringBuilder();
            sb.Append("Scenario: ").Append(Name).Append('\n');
            foreach (StepResult r in Results)
            {
                sb.Append(r.Step.Line.ToString().PadLeft(3)).Append("  ").Append(r.Ok ? "OK   " : "FAIL ").Append(r.Step.Text);
                if (r.Detail.Length > 0) sb.Append("   (").Append(r.Detail).Append(')');
                sb.Append('\n');
            }
            sb.Append(Summary).Append('\n');
            sb.Append("Log errors: ").Append(LogErrors.Count).Append(LogErrors.Count > 0 ? ", the first: " + LogErrors[0] : "").Append('\n');
            sb.Append("Violations: ").Append(Violations.Count).Append('\n');
            foreach (string v in Violations) sb.Append("  ").Append(v).Append('\n');
            return sb.ToString();
        }

        /// <summary>One short report of a whole run.</summary>
        public static string Combine(IList<ScenarioReport> reports)
        {
            var sb = new StringBuilder("Run all\n");
            int ok = 0, fail = 0;
            foreach (ScenarioReport r in reports)
            {
                sb.Append(r.FailCount == 0 ? "OK   " : "FAIL ").Append(r.Name).Append(": ").Append(r.Summary).Append(", violations ").Append(r.Violations.Count).Append(", log errors ").Append(r.LogErrors.Count).Append('\n');
                ok += r.OkCount;
                fail += r.FailCount;
            }
            sb.Append("Total: ").Append(ok).Append(" OK, ").Append(fail).Append(" FAIL\n");
            foreach (ScenarioReport r in reports)
                foreach (StepResult s in r.Results)
                    if (!s.Ok) sb.Append("  ").Append(r.Name).Append(" line ").Append(s.Step.Line).Append(": ").Append(s.Step.Text).Append("   (").Append(s.Detail).Append(")\n");
            return sb.ToString();
        }
    }

    /// <summary>The plaque at the end of a run (no Unity code): its words and its colour.</summary>
    public static class ScenarioFinish
    {
        public static string Title(int ok, int fail) => "Scenarios finished: " + ok + " OK, " + fail + " FAIL";
        public static string ReportLine(string folder) => "Report: " + folder;
        public static string FinishedLine(DateTime at) => "FINISHED at " + at.ToString("HH:mm:ss", CultureInfo.InvariantCulture);

        /// <summary>Green when nothing failed, else red; red, green, blue (0..1).</summary>
        public static float[] Color(int fail) => fail == 0 ? new[] { 0.16f, 0.55f, 0.2f } : new[] { 0.72f, 0.13f, 0.1f };

        /// <summary>True when the run has not moved for longer than limit seconds (the window may have lost the focus).</summary>
        public static bool Stalled(double lastProgress, double now, double limit = 5.0) => now - lastProgress > limit;
    }

    /// <summary>How "expect" compares an answer with a value.</summary>
    public static class ScenarioCompare
    {
        /// <summary>True when the answer fits. Numbers are compared as numbers, other words without caring about the case.</summary>
        public static bool Holds(string actual, string op, string expected, out string problem)
        {
            problem = null;
            actual = actual ?? "";
            expected = expected ?? "";
            if (op.Length == 0) return actual.Equals("true", StringComparison.OrdinalIgnoreCase);
            if (op == "contains") return actual.IndexOf(expected, StringComparison.OrdinalIgnoreCase) >= 0;

            bool numbers = double.TryParse(actual, NumberStyles.Float, CultureInfo.InvariantCulture, out double a)
                         & double.TryParse(expected, NumberStyles.Float, CultureInfo.InvariantCulture, out double b);
            if (op == "==") return numbers ? Math.Abs(a - b) < 1e-9 : actual.Equals(expected, StringComparison.OrdinalIgnoreCase);
            if (op == "!=") return numbers ? Math.Abs(a - b) >= 1e-9 : !actual.Equals(expected, StringComparison.OrdinalIgnoreCase);
            if (!numbers) { problem = "'" + op + "' needs numbers"; return false; }
            switch (op)
            {
                case "<": return a < b;
                case ">": return a > b;
                case "<=": return a <= b + 1e-9;
                case ">=": return a >= b - 1e-9;
                default: problem = "unknown comparison " + op; return false;
            }
        }
    }

    /// <summary>Runs steps against a host. Never throws: every problem is a FAIL, and the next step still runs.</summary>
    public class ScenarioRunner
    {
        readonly IScenarioHost host;
        readonly Dictionary<string, string> remembered = new Dictionary<string, string>();

        public ScenarioRunner(IScenarioHost scenarioHost) { host = scenarioHost; }

        public StepResult Run(ScenarioStep step)
        {
            var result = new StepResult { Step = step };
            try
            {
                switch (step.Kind)
                {
                    case StepKind.Command: Command(step, result); break;
                    case StepKind.Expect: Expect(step, result); break;
                    case StepKind.Remember:
                        remembered[step.Name] = host.Ask(step.Query);
                        result.Ok = true;
                        result.Detail = step.Name + " = " + remembered[step.Name];
                        break;
                    default: result.Detail = step.Error ?? "cannot be understood"; break;
                }
            }
            catch (ScenarioError e) { result.Ok = false; result.Detail = e.Message; }
            catch (Exception e) { result.Ok = false; result.Detail = e.GetType().Name + ": " + e.Message; }
            return result;
        }

        void Command(ScenarioStep step, StepResult result)
        {
            string answer = host.Do(step.Key, step.Args);
            result.Ok = answer == null || answer.StartsWith("ok:", StringComparison.Ordinal);
            result.Detail = answer == null ? "" : result.Ok ? answer.Substring(3).Trim() : answer;
        }

        void Expect(ScenarioStep step, StepResult result)
        {
            string expected = step.Value;
            if (expected.StartsWith("$", StringComparison.Ordinal))
            {
                if (!remembered.TryGetValue(expected.Substring(1).ToLowerInvariant(), out expected)) throw new ScenarioError("nothing remembered as " + step.Value);
            }
            string actual = host.Ask(step.Query);
            bool holds = ScenarioCompare.Holds(actual, step.Op, expected, out string problem);
            result.Ok = problem == null && holds != step.Not;
            string wanted = (step.Not ? "not " : "") + (step.Op.Length == 0 ? "true" : step.Op + " " + expected);
            result.Detail = result.Ok ? "actual " + actual : problem ?? "expected " + wanted + ", actual " + actual;
        }

        /// <summary>The whole scenario at once (for the tests; the game runs it a step at a time).</summary>
        public static ScenarioReport RunAll(string name, string text, IScenarioHost host)
        {
            var report = new ScenarioReport { Name = name };
            var runner = new ScenarioRunner(host);
            foreach (ScenarioStep step in ScenarioParser.Parse(text)) report.Results.Add(runner.Run(step));
            return report;
        }
    }
}
#endif

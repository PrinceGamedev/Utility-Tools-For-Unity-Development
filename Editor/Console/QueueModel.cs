#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace UtilityTools.AIConsole
{
    /// <summary>One test of an agent's run, as <c>unity.py tests</c> writes it. Times are unix seconds.</summary>
    [Serializable]
    internal sealed class PlannedTest
    {
        public string name;
        public string state; // waiting, running, passed, failed, blocked, stopped
        public string note;
        public double expected, started, ended;
    }

    /// <summary>An agent's test run: <c>testruns/&lt;agent&gt;.json</c> in the AI folder.</summary>
    [Serializable]
    internal sealed class TestRunPlan
    {
        internal const string Folder = "testruns";
        /// <summary>A run without a sign of life for so long was killed.</summary>
        private const double Dead = 40;

        public string agent;
        public double beat, moved;
        public bool over;
        public PlannedTest[] tests = Array.Empty<PlannedTest>();

        internal bool Alive(double now) => !over && now - beat < Dead;

        internal static List<TestRunPlan> Load(string folder)
        {
            var plans = new List<TestRunPlan>();
            string place = Path.Combine(folder, Folder);
            if (!Directory.Exists(place)) return plans;
            foreach (string file in Directory.GetFiles(place, "*.json"))
            {
                if (Path.GetFileName(file).StartsWith("_", StringComparison.Ordinal)) continue;
                try
                {
                    var plan = JsonUtility.FromJson<TestRunPlan>(File.ReadAllText(file));
                    if (!string.IsNullOrEmpty(plan?.agent)) plans.Add(plan);
                }
                catch (Exception e) when (e is IOException || e is ArgumentException || e is UnauthorizedAccessException) { } // just being written: the next look has it
            }

            return plans;
        }
    }

    internal enum QueueColor { Free, Working, Waiting, Good, Bad }

    internal sealed class QueueRow
    {
        public string Agent, What, Note;
        public QueueColor Color;
        /// <summary>How far it is, 0 to 1; negative when nobody knows how long it takes.</summary>
        public float Done = -1;
    }

    /// <summary>What the "Who is using Unity" panel shows.</summary>
    internal sealed class QueueView
    {
        public string Status;
        public QueueColor Color;
        public QueueRow Now;
        public readonly List<QueueRow> Next = new List<QueueRow>();
        public readonly List<QueueRow> Finished = new List<QueueRow>();
    }

    /// <summary>What the Editor knows at one moment.</summary>
    internal sealed class QueueFacts
    {
        public double Now;
        public LeaseInfo Lease; // null = free
        public double LeaseSince, RunningSince;
        public string RunningAgent;
        public IReadOnlyList<string> RunningCommands = Array.Empty<string>();
        /// <summary>The requests in line, first one first.</summary>
        public IReadOnlyList<(string agent, IReadOnlyList<string> commands)> Waiting = Array.Empty<(string, IReadOnlyList<string>)>();
        public IReadOnlyList<TestRunPlan> Plans = Array.Empty<TestRunPlan>();
        public bool AsksUser;
        public int CompileErrors;
    }

    /// <summary>Who uses Unity now, who is next and how the last tests ended. Pure: facts in, view out.</summary>
    internal static class QueueModel
    {
        internal const int MostNext = 5, MostFinished = 3;
        private const double StuckAfter = 300, StartsGame = 40, OldNews = 12 * 3600;
        private const string TestLease = "game tests: ";

        internal static QueueView Build(QueueFacts f)
        {
            var view = new QueueView();
            string user = f.Lease?.agent ?? f.RunningAgent;
            var plan = f.Plans.FirstOrDefault(p => p.agent == user && p.Alive(f.Now));
            var test = plan?.tests.FirstOrDefault(t => t.state == "running");
            double left = 0; // seconds until the next one starts; NaN: nobody knows

            if (user != null)
            {
                double since = test != null ? test.started : f.Lease != null ? f.LeaseSince : f.RunningSince;
                double spent = Math.Max(0, f.Now - since);
                view.Now = new QueueRow { Agent = user, Color = QueueColor.Working, Note = Time(spent) };
                left = double.NaN;
                if (test != null)
                {
                    view.Now.What = "Testing " + test.name + (plan.tests.Length > 1 ? $" ({Array.IndexOf(plan.tests, test) + 1} of {plan.tests.Length})" : "");
                    if (test.expected > 0)
                    {
                        view.Now.Done = Mathf.Clamp01((float)(spent / test.expected));
                        view.Now.Note += " of about " + Time(test.expected);
                        left = Math.Max(0, test.expected - spent);
                    }
                }
                else if (plan != null && f.Lease != null) view.Now.What = "Starting the game for " + After(f.Lease.task, TestLease);
                else if (user == f.RunningAgent) view.Now.What = Phrase(f.RunningCommands);
                else view.Now.What = string.IsNullOrEmpty(f.Lease?.task) ? "Reserved" : Capital(f.Lease.task);
            }

            AddNext(view, f, left);
            AddFinished(view, f);

            double still = plan != null ? f.Now - plan.moved : 0;
            (view.Status, view.Color) =
                f.AsksUser ? ("Your answer is needed", QueueColor.Waiting)
                : f.CompileErrors > 0 ? ("Scripts don't compile", QueueColor.Bad)
                : user == null ? ("Unity is free", QueueColor.Free)
                : still > StuckAfter ? ($"No progress for {(int)(still / 60)} min", QueueColor.Bad)
                : ("Working normally", QueueColor.Good);
            if (view.Now != null && view.Color == QueueColor.Bad) view.Now.Color = QueueColor.Bad;
            return view;
        }

        private static void AddNext(QueueView view, QueueFacts f, double left)
        {
            var rows = new List<(string agent, string what, double seconds)>();
            var listed = new HashSet<string>();
            foreach (var (agent, commands) in f.Waiting)
            {
                if (commands.All(IsSmall)) continue;
                string tests = commands.Select(c => After(c, TestLease)).FirstOrDefault(c => c != null);
                double seconds = double.NaN;
                if (tests != null)
                {
                    var named = tests.Split(',').Select(n => n.Trim()).ToList();
                    foreach (string name in named) listed.Add(agent + "/" + name);
                    var known = f.Plans.Where(p => p.agent == agent).SelectMany(p => p.tests).Where(t => named.Contains(t.name)).ToList();
                    if (known.Count == named.Count && known.All(t => t.expected > 0)) seconds = StartsGame + known.Sum(t => t.expected);
                }

                rows.Add((agent, tests != null ? "Test " + tests : Phrase(commands), seconds));
            }

            // what a run has still to do after the test that is in line or running
            foreach (var plan in f.Plans.Where(p => p.Alive(f.Now)).OrderByDescending(p => p.agent == f.Lease?.agent).ThenBy(p => p.agent, StringComparer.Ordinal))
                foreach (var t in plan.tests)
                    if (t.state == "waiting" && !listed.Contains(plan.agent + "/" + t.name) && !(plan.agent == f.Lease?.agent && Names(f.Lease.task).Contains(t.name)))
                        rows.Add((plan.agent, "Test " + t.name, t.expected > 0 ? StartsGame + t.expected : double.NaN));

            foreach (var (agent, what, seconds) in rows.Take(MostNext))
            {
                view.Next.Add(new QueueRow { Agent = agent, What = what, Color = QueueColor.Waiting, Note = double.IsNaN(left) ? "" : left < 5 ? "next" : "in about " + About(left) });
                left += seconds;
            }

            if (rows.Count > MostNext) view.Next.Add(new QueueRow { Agent = "", What = $"and {rows.Count - MostNext} more", Color = QueueColor.Waiting, Note = "" });
        }

        private static void AddFinished(QueueView view, QueueFacts f)
        {
            var done = from p in f.Plans
                from t in p.tests
                let killed = t.state == "running" && !p.Alive(f.Now)
                let at = killed ? p.beat : t.ended
                where (killed || t.ended > 0) && f.Now - at < OldNews
                orderby at descending
                select new QueueRow
                {
                    Agent = p.agent, What = "Test " + t.name,
                    Color = killed || t.state == "failed" ? QueueColor.Bad : t.state == "passed" ? QueueColor.Good : QueueColor.Waiting,
                    Note = killed ? "Stopped in the middle" : t.state == "passed" ? "Passed" : t.state == "blocked" ? "Blocked by " + LastPart(t.note) : t.state == "failed" ? "Failed" : "Not finished"
                };
            view.Finished.AddRange(done.Take(MostFinished));
        }

        // ---------- words ----------

        /// <summary>Commands nobody waits for: they are answered in a moment.</summary>
        private static bool IsSmall(string command)
        {
            string verb = (command ?? "").TrimStart().Split(' ')[0];
            return verb == "lease" && !command.Contains("take") || verb == "status" || verb == "tell" || verb == "agents" || verb == "keys" || verb == "session" || verb.Length == 0;
        }

        /// <summary>A request in plain words: what its most telling command does.</summary>
        internal static string Phrase(IReadOnlyList<string> commands)
        {
            string best = "Small request";
            int weight = 0, more = 0;
            foreach (string command in commands)
            {
                string[] words = command.Trim().Split(new[] { ' ' }, 2);
                string arg = words.Length > 1 ? words[1] : "";
                (int w, string text) =
                    words[0] == "run" ? (4, "Run " + arg.Split(' ')[0])
                    : words[0] == "test" ? (4, "Unity tests")
                    : words[0] == "screenshot" ? (3, "Take a picture")
                    : words[0] == "ask" ? (5, "Ask you something")
                    : words[0] == "play" ? (2, "Start the game")
                    : words[0] == "stop" ? (1, "Stop the game")
                    : words[0] == "refresh" || words[0] == "compile" ? (1, "Compile scripts")
                    : (0, null);
                if (w == 4) more++;
                if (w <= weight) continue;
                weight = w;
                best = text;
            }

            return weight == 4 && more > 1 ? best + $" and {more - 1} more" : best;
        }

        private static IEnumerable<string> Names(string leaseTask) => (After(leaseTask, TestLease) ?? "").Split(',').Select(n => n.Trim());

        private static string After(string text, string mark)
        {
            int at = text?.IndexOf(mark, StringComparison.Ordinal) ?? -1;
            return at < 0 ? null : text.Substring(at + mark.Length);
        }

        private static string LastPart(string path) => string.IsNullOrEmpty(path) ? "something" : path.Split('/').Last();

        private static string Capital(string text) => char.ToUpperInvariant(text[0]) + text.Substring(1);

        internal static string Time(double seconds) => $"{(int)(seconds / 60)}:{(int)(seconds % 60):00}";

        private static string About(double seconds) => seconds < 50 ? $"{Math.Ceiling(seconds / 10) * 10:0} s" : $"{Math.Round(seconds / 60):0} min";
    }
}
#endif

#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace UtilityTools.AIConsole
{
    /// <summary>
    /// Adds up <c>history.jsonl</c>: where the time of a period went, from one small command to a long test session, who used
    /// it, what waited, and signs of waste (the same command failing again and again, a Unity session that got slow).
    /// </summary>
    internal static class TimeReport
    {
        private const int LoopLength = 3;
        private const int TrendSample = 5;
        /// <summary>A refresh shorter than this compiled nothing, so it says nothing about how slow a reload has become.</summary>
        private const float CompileSeconds = 3;

#pragma warning disable 0649 // filled by JsonUtility
        [Serializable]
        internal sealed class Request
        {
            public string t, agent, request, picked_up;
            public int batch;
            public float wait_s, run_s;
            public List<Command> cmds;
            public List<Cause> waited_for = new List<Cause>();
            public List<Cause> worked_on = new List<Cause>();
            [NonSerialized] public DateTime DoneUtc;
            /// <summary>Counts Unity sessions in the file.</summary>
            [NonSerialized] public int Session;

            public float AskedSeconds => cmds.Where(c => Kind(c.c) == "ask").Sum(c => c.s);
            /// <summary>Without the time a person took to answer.</summary>
            public float WorkedSeconds => Math.Max(0, run_s - AskedSeconds);
        }

        [Serializable]
        internal sealed class Command
        {
            public string c;
            public float s;
            public bool failed;
        }
        [Serializable]
        internal sealed class Cause
        {
            public string why;
            public float s;
        }
#pragma warning restore 0649

        /// <summary>The requests with times. <paramref name="untimed"/>: lines from before the console recorded times.</summary>
        internal static List<Request> Read(IEnumerable<string> lines, DateTime sinceUtc, string agent, out int untimed)
        {
            var timed = new List<Request>();
            untimed = 0;
            foreach (string line in lines)
            {
                Request request;
                try
                {
                    request = JsonUtility.FromJson<Request>(line);
                }
                catch (ArgumentException)
                {
                    continue; // half a line: Unity was closed while writing it
                }

                if (request == null || !DateTime.TryParse(request.t, CultureInfo.InvariantCulture,
                        DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out request.DoneUtc)) continue;
                if (line.IndexOf("\"cmds\"", StringComparison.Ordinal) >= 0) timed.Add(request);
                else if (Wanted(request, sinceUtc, agent)) untimed++;
            }

            NumberSessions(timed);
            return timed.Where(r => Wanted(r, sinceUtc, agent)).ToList();
        }

        private static bool Wanted(Request request, DateTime sinceUtc, string agent) =>
            request.DoneUtc >= sinceUtc && (agent == null || request.agent == agent);

        /// <summary>
        /// Batches count from 1 in each Unity session. In the order they were picked up; the file has them in the order they
        /// finished, where a quick request stands before the long one it overtook.
        /// </summary>
        private static void NumberSessions(List<Request> requests)
        {
            int session = 0, previous = 0;
            foreach (var r in requests.OrderBy(r => r.picked_up, StringComparer.Ordinal))
            {
                if (r.batch < previous) session++;
                previous = r.batch;
                r.Session = session;
            }
        }

        internal static string Build(List<Request> requests, string period, int untimed)
        {
            if (requests.Count == 0)
                return $"no timed requests in {period}" + (untimed > 0 ? $" ({untimed} older ones have no times)" : "");

            var commands = requests.SelectMany(r => r.cmds.Select(c => (request: r, command: c))).ToList();
            float asked = requests.Sum(r => r.AskedSeconds);
            var sb = new StringBuilder();
            // The answer to the command shows only this first line; the rest is in the file.
            sb.Append($"Where the time went, {period}: {requests.Count} requests, {commands.Count} commands. Unity worked " +
                      $"{Time(requests.Sum(r => r.WorkedSeconds))}; requests waited {Time(requests.Sum(r => r.wait_s))} in line" +
                      (asked > 0 ? $" and {Time(asked)} for a person" : "") + ".\n");
            if (untimed > 0) sb.Append($"{untimed} older requests have no times and are left out.\n");

            Warnings(sb, requests);

            Causes(sb, "Why requests waited", requests.SelectMany(r => r.waited_for));
            Causes(sb, "What the time after the pick-up went to", requests.SelectMany(r => r.worked_on));
            sb.Append("\n## By area\n\n| Area | Time | Share | Commands | Failed |\n|---|---|---|---|---|\n");
            float total = Math.Max(0.1f, commands.Sum(c => c.command.s));
            foreach (var g in commands.GroupBy(c => Area(c.command.c)).OrderByDescending(g => g.Sum(c => c.command.s)))
                sb.Append($"| {g.Key} | {Time(g.Sum(c => c.command.s))} | {Percent(g.Sum(c => c.command.s) / total)} | {g.Count()} | {g.Count(c => c.command.failed)} |\n");

            sb.Append("\n## By command\n\n| Command | Total | Times | Usual | Longest | Failed |\n|---|---|---|---|---|---|\n");
            foreach (var g in commands.GroupBy(c => Kind(c.command.c)).OrderByDescending(g => g.Sum(c => c.command.s)).Take(12))
                sb.Append($"| `{g.Key}` | {Time(g.Sum(c => c.command.s))} | {g.Count()} | {Time(Median(g.Select(c => c.command.s)))} | " +
                          $"{Time(g.Max(c => c.command.s))} | {g.Count(c => c.command.failed)} |\n");

            sb.Append("\n## Slowest single commands\n\n");
            foreach (var c in commands.OrderByDescending(c => c.command.s).Take(5))
                sb.Append($"- {Time(c.command.s)} `{c.command.c}` by {c.request.agent}, {c.request.DoneUtc:MM-dd HH:mm} UTC{(c.command.failed ? ", failed" : "")}\n");

            sb.Append("\n## By agent\n\n| Agent | Unity worked | Waited in line | Requests | Failed commands |\n|---|---|---|---|---|\n");
            foreach (var g in requests.GroupBy(r => r.agent).OrderByDescending(g => g.Sum(r => r.WorkedSeconds)).Take(12))
                sb.Append($"| {g.Key} | {Time(g.Sum(r => r.WorkedSeconds))} | {Time(g.Sum(r => r.wait_s))} | {g.Count()} | {g.Sum(r => r.cmds.Count(c => c.failed))} |\n");

            return sb.ToString();
        }

        private static void Causes(StringBuilder sb, string title, IEnumerable<Cause> causes)
        {
            var sums = causes.GroupBy(c => c.why).Select(g => (why: g.Key, seconds: g.Sum(c => c.s))).OrderByDescending(c => c.seconds).ToList();
            float total = sums.Sum(c => c.seconds);
            if (total <= 0) return;
            sb.Append($"\n## {title}\n\nThe words are explained at the top of each file in {TraceFile.Folder}/.\n\n| Cause | Time | Share |\n|---|---|---|\n");
            foreach (var c in sums) sb.Append($"| {c.why} | {Time(c.seconds)} | {Percent(c.seconds / total)} |\n");
        }

        private static void Warnings(StringBuilder sb, List<Request> requests)
        {
            var found = Loops(requests);
            string slower = SlowerCompiles(requests);
            if (slower != null) found.Add(slower);
            var longest = requests.OrderByDescending(r => r.wait_s).First();
            if (longest.wait_s >= 60) found.Add($"Longest wait in line: {Time(longest.wait_s)}, {longest.agent} (`{longest.request}`)");
            float unknown = requests.Sum(r => r.waited_for.Concat(r.worked_on).Where(c => c.why == RequestTrace.NotKnown).Sum(c => c.s));
            if (unknown >= 1) found.Add($"{Time(unknown)} has no known cause: search `{RequestTrace.NotKnown}` in {TraceFile.Folder}/, and write what is missing in {TraceFile.Folder}/missing-data.txt");
            if (found.Count == 0) return;
            sb.Append("\n## Look at this first\n\n");
            foreach (string line in found) sb.Append("- ").Append(line).Append('\n');
        }

        /// <summary>The same command of one agent failing several times in a row, with nothing in between that succeeded.</summary>
        private static List<string> Loops(List<Request> requests)
        {
            var found = new List<string>();
            foreach (var g in requests.SelectMany(r => r.cmds.Select(c => (r.agent, command: c))).GroupBy(c => (c.agent, c.command.c)))
            {
                if (g.Key.c.EndsWith("…", StringComparison.Ordinal)) continue; // cut off: may be different commands
                int run = 0, longest = 0;
                foreach (var c in g) longest = Math.Max(longest, run = c.command.failed ? run + 1 : 0);
                if (longest >= LoopLength) found.Add($"Possible loop: {g.Key.agent} got a failure from `{g.Key.c}` {longest} times in a row");
            }

            return found;
        }

        /// <summary>Unity's script reloads get slower the longer it stays open; a restart brings the time back.</summary>
        private static string SlowerCompiles(List<Request> requests)
        {
            int latest = requests.Max(r => r.Session);
            var times = requests.Where(r => r.Session == latest).SelectMany(r => r.cmds)
                .Where(c => Kind(c.c) == "refresh" && !c.failed && c.s >= CompileSeconds).Select(c => c.s).ToList();
            if (times.Count < 2 * TrendSample) return null;
            float first = Median(times.Take(TrendSample)), last = Median(times.Skip(times.Count - TrendSample));
            return last < 2 * first ? null
                : $"`refresh` got slower in this Unity session: usually {Time(first)} at first, {Time(last)} lately. Restarting Unity brings it back";
        }

        /// <summary>What counts as the same command: <c>run ui.build</c> and <c>test editmode</c>, without their arguments.</summary>
        internal static string Kind(string command)
        {
            string[] words = (command ?? "").Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) return "";
            string verb = words[0].ToLowerInvariant();
            return words.Length > 1 && (verb == "run" || verb == "call" || verb == "test" || verb == "screenshot") ? verb + " " + words[1] : verb;
        }

        internal static string Area(string command)
        {
            switch (Kind(command).Split(' ')[0])
            {
                case "test": return "Testing";
                case "refresh": case "compile": case "packages": return "Importing and compiling";
                case "play": case "stop": case "pause": case "resume": case "wait": return "Play Mode and waiting";
                case "run": case "call": case "menu": return "Project commands";
                case "screenshot": case "inspect": case "scene": return "Looking";
                case "ask": return "Waiting for a person";
                default: return "Working together (keys, messages, status)";
            }
        }

        private static float Median(IEnumerable<float> values)
        {
            var sorted = values.OrderBy(v => v).ToList();
            return sorted.Count % 2 == 1 ? sorted[sorted.Count / 2] : (sorted[sorted.Count / 2 - 1] + sorted[sorted.Count / 2]) / 2;
        }

        private static string Percent(float share) => Math.Round(share * 100).ToString(CultureInfo.InvariantCulture) + "%";

        private static string Time(float seconds) => seconds < 100
            ? seconds.ToString("0.0", CultureInfo.InvariantCulture) + " s"
            : (seconds / 60).ToString("0.0", CultureInfo.InvariantCulture) + " min";
    }

    /// <summary><c>times [today|&lt;N&gt;h|&lt;N&gt;d|all] [agent]</c>: writes and returns the time report.</summary>
    internal sealed class TimesVerb : IInstantVerb
    {
        internal const string ReportFile = "time-report.md";

        public string Name => "times";
        public string Usage => "times [today|<N>h|<N>d|all] [agent] — where the time went (default 24h); also in " + ReportFile;
        public bool ReadOnly => true;

        public AgentVerbResult Start(AgentVerbCall call)
        {
            if (!TryParse(call.Arg, DateTime.Now, out var sinceUtc, out string period, out string agent))
                return AgentVerbResult.Failure("usage: " + Usage);

            string history = Path.Combine(AIBridge.FullFolder, AgentQueue.HistoryFile);
            var lines = File.Exists(history) ? File.ReadLines(history) : Enumerable.Empty<string>();
            var requests = TimeReport.Read(lines, sinceUtc, agent, out int untimed);
            if (agent != null && requests.Count + untimed == 0) return AgentVerbResult.Failure($"no requests by `{agent}` in that time; usage: {Usage}");
            string report = TimeReport.Build(requests, period, untimed);
            AIBridge.WriteAtomic(Path.Combine(AIBridge.FullFolder, ReportFile), report);
            return AgentVerbResult.Success(report);
        }

        public AgentVerbResult Check(AgentVerbCall call) => AgentVerbResult.Failure("interrupted");

        internal static bool TryParse(string arg, DateTime now, out DateTime sinceUtc, out string period, out string agent)
        {
            var words = (arg ?? "").Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries).ToList();
            string span = "24h";
            string first = words.Count > 0 ? words[0].ToLowerInvariant() : "";
            if (first == "today" || first == "all" || HoursOf(first) > 0)
            {
                span = first;
                words.RemoveAt(0);
            }

            agent = words.Count > 0 ? words[0] : null;
            sinceUtc = span == "all" ? DateTime.MinValue : span == "today" ? now.Date.ToUniversalTime() : now.ToUniversalTime().AddHours(-HoursOf(span));
            period = (span == "all" ? "everything recorded" : span == "today" ? "today" : $"last {HoursOf(span)} hours") + (agent == null ? "" : ", " + agent);
            return words.Count <= 1;
        }

        /// <summary>The hours in <c>8h</c> or <c>14d</c>, up to a year; 0 for anything else.</summary>
        private static int HoursOf(string word)
        {
            int unit = word.EndsWith("h", StringComparison.Ordinal) ? 1 : word.EndsWith("d", StringComparison.Ordinal) ? 24 : 0;
            return unit > 0 && int.TryParse(word.Substring(0, word.Length - 1), NumberStyles.None, CultureInfo.InvariantCulture, out int count) &&
                   count <= 24 * 366 / unit ? count * unit : 0;
        }
    }
}
#endif

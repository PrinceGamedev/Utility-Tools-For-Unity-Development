#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;

namespace UtilityTools.AIConsole
{
    /// <summary>One request as both sides saw it: what the agent called, and what Unity did with it.</summary>
    internal sealed class RequestTrace
    {
        internal const string ConsoleCheck = "console-check", NotKnown = "not-known", Own = "command-itself", Watching = "console-watching", Person = "person", AskedWait = "asked-to-wait";
        /// <summary>The console looks at the queue 4 times a second and leaves a file alone until it is 0.15 s old.</summary>
        private static readonly long LongestConsoleCheck = TimeSpan.FromSeconds(0.6).Ticks;

        /// <summary>After refresh and compile the console waits 2.5 s to see whether a compile starts. Longer without an event has another reason.</summary>
        private static readonly long LongestWatch = TimeSpan.FromSeconds(3).Ticks;

        /// <summary>Why a request waits. A dialog stops everything; then whose turn it was; then what Unity itself was busy with.</summary>
        private static readonly string[] WaitOrder =
        {
            UnityActivity.NotRunning, UnityActivity.Dialog, UnityActivity.Starting, UnityActivity.Request, UnityActivity.Lease,
            UnityActivity.Reload, UnityActivity.Compile, UnityActivity.Tests, UnityActivity.Build, UnityActivity.PlayChange, UnityActivity.NoTurn
        };

        private static readonly string[] WorkOrder = { UnityActivity.Dialog, UnityActivity.Reload, UnityActivity.Compile, UnityActivity.Tests, UnityActivity.Build, UnityActivity.PlayChange };

        internal sealed class Step
        {
            public int Number;
            public string Text, Result;
            public bool Ok;
            /// <summary>When Unity started it, when the call into Unity returned, and when the console saw it was finished.</summary>
            public long Started, Returned, Ended;
            public List<Span> Parts;
            /// <summary>The time between the end of the one before (or the pick-up) and this start.</summary>
            public List<Span> Before = new List<Span>();
        }

        public string Agent, SessionCode, File;
        public int Number;
        public long Written, PickedUp, Answered, PreviousAnswer;
        public List<Span> Waits = new List<Span>();
        public List<Step> Steps = new List<Step>();
        /// <summary>The time between the end of the last command and the answer.</summary>
        public List<Span> After = new List<Span>();

        internal static List<Span> ExplainWait(string file, long written, long pickedUp, IEnumerable<Span> known) =>
            // The lease only explains the wait of the request it kept in the queue.
            TimeSplit.Split(written, pickedUp, known.Where(s => s.kind != UnityActivity.Lease || s.detail.StartsWith("request=" + file + " ", StringComparison.Ordinal)).ToList(),
                WaitOrder, (from, to) => to - from <= LongestConsoleCheck
                    ? new Span(ConsoleCheck, from, to)
                    : new Span(NotKnown, from, to));

        internal static List<Span> ExplainStep(Step step, IReadOnlyList<Span> known)
        {
            string verb = TimeReport.Kind(step.Text);
            string purpose = verb == "ask" ? Person : verb == "wait" ? AskedWait : null;
            long returned = step.Returned > 0 ? Math.Min(step.Returned, step.Ended) : step.Ended;
            var causes = known.Concat(new[] { new Span(Own, step.Started, returned) }).ToList();
            return TimeSplit.Split(step.Started, step.Ended, causes, WorkOrder.Concat(new[] { Own, UnityActivity.NoTurn }).ToArray(),
                (from, to) => new Span(purpose ?? (to - from <= LongestWatch ? Watching : NotKnown), from, to));
        }

        /// <summary>Fills in the time in which none of the request's own commands ran, so that nothing after the pick-up is left out.</summary>
        internal void ExplainGaps(IReadOnlyList<Span> known)
        {
            long previous = PickedUp;
            foreach (var step in Steps.Where(s => s.Started > 0))
            {
                step.Before = ExplainWait(File, previous, step.Started, known);
                previous = step.Ended;
            }

            After = ExplainWait(File, previous, Answered, known);
        }

        /// <summary>All parts after the pick-up; together they are the whole time until the answer.</summary>
        internal IEnumerable<Span> Work => Steps.SelectMany(s => s.Before.Concat(s.Parts ?? new List<Span>())).Concat(After);

        /// <summary>Seconds per cause, longest first.</summary>
        internal static List<KeyValuePair<string, double>> Sum(IEnumerable<Span> parts) =>
            parts.GroupBy(p => p.kind).Select(g => new KeyValuePair<string, double>(g.Key, g.Sum(p => p.Seconds))).OrderByDescending(p => p.Value).ToList();
    }
}
#endif

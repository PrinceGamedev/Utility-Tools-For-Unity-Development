#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;

namespace UtilityTools.AIConsole
{
    /// <summary>A stretch of time with its cause. Kinds are the words used in the trace file (see <see cref="TraceText.Legend"/>).</summary>
    [Serializable]
    internal sealed class Span
    {
        public string kind;
        public long from;
        public long to;
        public string detail;

        public Span() { }

        public Span(string kind, long from, long to, string detail = "")
        {
            this.kind = kind;
            this.from = from;
            this.to = to;
            this.detail = detail ?? "";
        }

        public double Seconds => TimeSpan.FromTicks(Math.Max(0, to - from)).TotalSeconds;
    }

    /// <summary>
    /// Divides a stretch of time among its causes. Every moment gets exactly one cause, so the parts always add up to the whole;
    /// when several causes overlap, the one that comes first in the list wins. What no cause covers is named, never dropped.
    /// </summary>
    internal static class TimeSplit
    {
        internal static List<Span> Split(long from, long to, IReadOnlyList<Span> causes, IReadOnlyList<string> firstWins, Func<long, long, Span> uncovered)
        {
            var parts = new List<Span>();
            if (to <= from) return parts;

            var relevant = causes.Where(c => c.to > from && c.from < to && firstWins.Contains(c.kind))
                .OrderBy(c => IndexOf(firstWins, c.kind)).ThenBy(c => c.from).ToList();
            var cuts = new SortedSet<long> { from, to };
            foreach (var c in relevant)
            {
                cuts.Add(Math.Max(from, c.from));
                cuts.Add(Math.Min(to, c.to));
            }

            long start = from;
            Span last = null; // the cause of the part added last; null = uncovered
            foreach (long end in cuts.Skip(1))
            {
                var cause = relevant.FirstOrDefault(c => c.from <= start && c.to >= end);
                if (parts.Count > 0 && ReferenceEquals(cause, last)) parts[parts.Count - 1].to = end;
                else parts.Add(new Span(cause?.kind, start, end, cause?.detail));
                last = cause;
                start = end;
            }

            for (int i = 0; i < parts.Count; i++)
                if (parts[i].kind == null) parts[i] = uncovered(parts[i].from, parts[i].to);
            return parts;
        }

        private static int IndexOf(IReadOnlyList<string> list, string value)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] == value) return i;
            return list.Count;
        }
    }
}
#endif

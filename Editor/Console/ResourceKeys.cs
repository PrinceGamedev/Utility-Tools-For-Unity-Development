#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace UtilityTools.AIConsole
{
    /// <summary>One key: <see cref="agent"/> may change <see cref="resource"/> until <see cref="expiresTicks"/>.</summary>
    [Serializable]
    internal sealed class KeyHold
    {
        public string resource;
        public string agent;
        public string why;
        public int minutes;
        public long grantedTicks;
        public long expiresTicks;
        public string until; // readable copy of expiresTicks, for agents reading keys.json
    }

    /// <summary>An agent waiting for all of <see cref="resources"/> at once.</summary>
    [Serializable]
    internal sealed class KeyRequest
    {
        public string agent;
        public List<string> resources = new List<string>();
        public string why;
        public int minutes;
        public long askedTicks;
        public long seenTicks;
    }

    /// <summary>Everything about keys, as stored in keys.json. The waiting line is in arrival order.</summary>
    [Serializable]
    internal sealed class KeyState
    {
        public List<KeyHold> held = new List<KeyHold>();
        public List<KeyRequest> waiting = new List<KeyRequest>();
    }

    internal enum ClaimOutcome { Granted, Waiting, Refused }

    /// <summary>
    /// Keys for scenes, prefabs, parts of prefabs and files, so several agents can change one project without
    /// overwriting each other (Documentation~/design/agent-resource-keys.md). Pure logic on a <see cref="KeyState"/>;
    /// storage and commands are elsewhere.
    /// <list type="bullet">
    /// <item>One holder per resource. Resources overlap when one contains the other: a folder and a file in it,
    /// a prefab and a part of it (<c>file#Main_Canvas/WinScreen</c>), a part and a part inside it.</item>
    /// <item>A claim takes all its keys at once or none. An agent holding keys never waits for more: that rule
    /// alone makes it impossible for two agents to wait on each other.</item>
    /// <item>Waiting agents form one line in arrival order; a later claim never jumps ahead of an earlier one that
    /// wants an overlapping resource. When keys come free, the first in line gets them without asking again.</item>
    /// <item>Keys run out: renewed by every command of their holder, never past <see cref="MaxHoldMinutes"/> after
    /// they were given. A waiting agent that goes quiet leaves the line.</item>
    /// </list>
    /// </summary>
    internal static class ResourceKeys
    {
        internal const int DefaultMinutes = 10;
        internal const int MaxMinutes = 30;
        internal const int MaxHoldMinutes = 30;
        internal const int WaitingTimeoutMinutes = 3;

        // ---------- Resources ----------

        /// <summary>Forward slashes, no surrounding spaces or "./", one '#' between file and part; null when invalid.</summary>
        internal static string Normalize(string resource)
        {
            if (resource == null) return null;
            string r = resource.Trim().Replace('\\', '/');
            while (r.StartsWith("./", StringComparison.Ordinal)) r = r.Substring(2);
            while (r.Contains("//")) r = r.Replace("//", "/");
            if (r.Length == 0) return null;
            if (r[0] == '@') return r.Length > 1 && r.IndexOfAny(new[] { '/', '#', ' ' }) < 0 ? r : null;

            int hash = r.IndexOf('#');
            if (hash >= 0)
            {
                string file = r.Substring(0, hash).TrimEnd('/');
                string part = r.Substring(hash + 1).Trim('/');
                if (file.Length == 0 || file.EndsWith("/", StringComparison.Ordinal)) return null;
                r = part.Length == 0 ? file : file + "#" + part;
            }

            return r.StartsWith("Assets", StringComparison.OrdinalIgnoreCase) ||
                   r.StartsWith("Packages", StringComparison.OrdinalIgnoreCase) ||
                   r.StartsWith("ProjectSettings", StringComparison.OrdinalIgnoreCase)
                ? r
                : null;
        }

        /// <summary>True when changing one could change the other.</summary>
        internal static bool Overlaps(string a, string b)
        {
            if (a == null || b == null) return false;
            if (a[0] == '@' || b[0] == '@') return Same(a, b);

            Split(a, out string fileA, out string partA);
            Split(b, out string fileB, out string partB);

            bool folderA = fileA.EndsWith("/", StringComparison.Ordinal);
            bool folderB = fileB.EndsWith("/", StringComparison.Ordinal);
            if (folderA || folderB)
                return folderA && StartsWith(fileB, fileA) || folderB && StartsWith(fileA, fileB);

            if (!Same(fileA, fileB)) return false;
            if (partA.Length == 0 || partB.Length == 0) return true;
            return Same(partA, partB) || StartsWith(partA, partB + "/") || StartsWith(partB, partA + "/");
        }

        /// <summary>True when holding <paramref name="outer"/> already covers <paramref name="inner"/>.</summary>
        internal static bool Contains(string outer, string inner)
        {
            if (outer == null || inner == null) return false;
            if (outer[0] == '@' || inner[0] == '@') return Same(outer, inner);
            Split(outer, out string fileO, out string partO);
            Split(inner, out string fileI, out string partI);
            if (fileO.EndsWith("/", StringComparison.Ordinal)) return StartsWith(fileI, fileO);
            if (!Same(fileO, fileI)) return false;
            return partO.Length == 0 || Same(partO, partI) || StartsWith(partI, partO + "/");
        }

        private static void Split(string r, out string file, out string part)
        {
            int hash = r.IndexOf('#');
            file = hash < 0 ? r : r.Substring(0, hash);
            part = hash < 0 ? "" : r.Substring(hash + 1);
        }

        private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        private static bool StartsWith(string s, string prefix) => s.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);

        // ---------- Claim / release / renew / tick ----------

        internal static ClaimOutcome Claim(KeyState state, string agent, IReadOnlyList<string> resources, int minutes, string why,
                                           DateTime nowUtc, out string text)
        {
            Tick(state, nowUtc);
            var wanted = new List<string>();
            foreach (var raw in resources ?? Array.Empty<string>())
            {
                string r = Normalize(raw);
                if (r == null)
                {
                    text = $"not a resource: \"{raw}\" — use an asset path (Assets/…, a folder ending in /), a part of a prefab or scene (file#Path/In/Hierarchy), or a shared one (@play, @compile, @settings)";
                    return ClaimOutcome.Refused;
                }

                if (!wanted.Any(w => Same(w, r))) wanted.Add(r);
            }

            if (wanted.Count == 0)
            {
                text = "usage: claim <resource> [<resource> …] [for <minutes>] [why <text>]";
                return ClaimOutcome.Refused;
            }

            minutes = ClampMinutes(minutes);
            var blockers = Blockers(state, agent, wanted, LineIndex(state, agent));
            if (blockers.Count == 0)
            {
                Grant(state, agent, wanted, minutes, why, nowUtc);
                state.waiting.RemoveAll(w => w.agent == agent);
                text = "granted " + List(wanted) + " until " + Clock(state.held.Where(h => h.agent == agent).Max(h => h.expiresTicks)) +
                       "; `release` when done";
                return ClaimOutcome.Granted;
            }

            var mine = state.held.Where(h => h.agent == agent).Select(h => h.resource).ToList();
            if (mine.Count > 0)
            {
                text = $"refused: you hold {List(mine)} and {List(blockers.Select(b => b.what))} is taken — an agent holding keys never waits " +
                       "(two agents could end up waiting on each other). `release`, then claim everything you need in one go";
                return ClaimOutcome.Refused;
            }

            var request = state.waiting.FirstOrDefault(w => w.agent == agent);
            if (request == null || !SameSet(request.resources, wanted))
            {
                state.waiting.RemoveAll(w => w.agent == agent);
                request = new KeyRequest { agent = agent, resources = wanted, askedTicks = nowUtc.Ticks };
                state.waiting.Add(request);
            }

            request.why = why;
            request.minutes = minutes;
            request.seenTicks = nowUtc.Ticks;
            int position = state.waiting.IndexOf(request) + 1;
            text = $"waiting: number {position} in line — " + string.Join("; ", blockers.Select(b => b.what + " " + b.reason)) +
                   ". You get the keys by yourself when it is your turn: run the same claim (or `keys`) every ~10 s to check, or you leave the line after " +
                   WaitingTimeoutMinutes + " min";
            return ClaimOutcome.Waiting;
        }

        /// <summary>Gives back the agent's keys that overlap <paramref name="resources"/>, or all of them; leaves the line too.</summary>
        internal static string Release(KeyState state, string agent, IReadOnlyList<string> resources, DateTime nowUtc)
        {
            Tick(state, nowUtc);
            var targets = (resources ?? Array.Empty<string>()).Select(Normalize).Where(r => r != null).ToList();
            var gone = state.held.Where(h => h.agent == agent && (targets.Count == 0 || targets.Any(t => Overlaps(t, h.resource)))).ToList();
            foreach (var h in gone) state.held.Remove(h);
            bool left = targets.Count == 0 && state.waiting.RemoveAll(w => w.agent == agent) > 0;
            var events = Promote(state, nowUtc);
            string result = gone.Count > 0 ? "released " + List(gone.Select(h => h.resource)) : "you held none of those keys";
            if (left) result += "; left the line";
            if (events.Count > 0) result += "; " + string.Join("; ", events);
            return result;
        }

        /// <summary>The agent is alive: its keys last longer (up to the cap) and it stays in the line.</summary>
        internal static void Renew(KeyState state, string agent, DateTime nowUtc)
        {
            foreach (var h in state.held)
            {
                if (h.agent != agent) continue;
                long cap = h.grantedTicks + TimeSpan.FromMinutes(MaxHoldMinutes).Ticks;
                h.expiresTicks = Math.Max(h.expiresTicks, Math.Min(nowUtc.AddMinutes(h.minutes).Ticks, cap));
                h.until = Iso(h.expiresTicks);
            }

            foreach (var w in state.waiting)
                if (w.agent == agent) w.seenTicks = nowUtc.Ticks;
        }

        /// <summary>Drops run-out keys and quiet waiters, then gives free keys to the line. Returns what happened.</summary>
        internal static List<string> Tick(KeyState state, DateTime nowUtc)
        {
            var events = new List<string>();
            foreach (var h in state.held.Where(h => h.expiresTicks <= nowUtc.Ticks).ToList())
            {
                state.held.Remove(h);
                events.Add($"{h.agent}'s key on {h.resource} ran out");
            }

            long quiet = nowUtc.AddMinutes(-WaitingTimeoutMinutes).Ticks;
            foreach (var w in state.waiting.Where(w => w.seenTicks <= quiet).ToList())
            {
                state.waiting.Remove(w);
                events.Add($"{w.agent} left the line (quiet for {WaitingTimeoutMinutes} min)");
            }

            events.AddRange(Promote(state, nowUtc));
            return events;
        }

        private static List<string> Promote(KeyState state, DateTime nowUtc)
        {
            var events = new List<string>();
            for (int i = 0; i < state.waiting.Count; i++)
            {
                var w = state.waiting[i];
                if (Blockers(state, w.agent, w.resources, i).Count > 0) continue;
                Grant(state, w.agent, w.resources, w.minutes, w.why, nowUtc);
                state.waiting.RemoveAt(i--);
                var waited = TimeSpan.FromTicks(nowUtc.Ticks - w.askedTicks);
                events.Add($"{w.agent} got {List(w.resources)} after waiting {(int)waited.TotalSeconds}s");
            }

            return events;
        }

        private static void Grant(KeyState state, string agent, IReadOnlyList<string> resources, int minutes, string why, DateTime nowUtc)
        {
            minutes = ClampMinutes(minutes);
            foreach (var r in resources)
            {
                var existing = state.held.FirstOrDefault(h => h.agent == agent && Same(h.resource, r));
                if (existing == null)
                {
                    existing = new KeyHold { resource = r, agent = agent, grantedTicks = nowUtc.Ticks };
                    state.held.Add(existing);
                }

                existing.why = why;
                existing.minutes = minutes;
                long cap = existing.grantedTicks + TimeSpan.FromMinutes(MaxHoldMinutes).Ticks;
                existing.expiresTicks = Math.Min(nowUtc.AddMinutes(minutes).Ticks, cap);
                existing.until = Iso(existing.expiresTicks);
            }
        }

        /// <summary>What stops <paramref name="agent"/> from taking <paramref name="wanted"/>: other agents' keys, and earlier waiters.</summary>
        private static List<(string what, string reason)> Blockers(KeyState state, string agent, IReadOnlyList<string> wanted, int lineIndex)
        {
            var result = new List<(string, string)>();
            foreach (var r in wanted)
            {
                if (state.held.Any(h => h.agent == agent && Contains(h.resource, r))) continue; // already yours
                var hold = state.held.FirstOrDefault(h => h.agent != agent && Overlaps(h.resource, r));
                if (hold != null)
                {
                    string task = string.IsNullOrEmpty(hold.why) ? "" : $" ({hold.why})";
                    result.Add((r, $"is held by {hold.agent}{task} until {Clock(hold.expiresTicks)}"));
                    continue;
                }

                int ahead = lineIndex < 0 ? state.waiting.Count : lineIndex;
                for (int i = 0; i < ahead; i++)
                {
                    var w = state.waiting[i];
                    if (w.agent == agent || !w.resources.Any(x => Overlaps(x, r))) continue;
                    result.Add((r, $"is wanted by {w.agent}, who is ahead of you in line"));
                    break;
                }
            }

            return result;
        }

        private static int LineIndex(KeyState state, string agent) => state.waiting.FindIndex(w => w.agent == agent);

        /// <summary>The agent holding a key that overlaps <paramref name="resource"/>, or null.</summary>
        internal static string HolderOf(KeyState state, string resource, DateTime nowUtc)
        {
            string r = Normalize(resource);
            var hold = state.held.FirstOrDefault(h => h.expiresTicks > nowUtc.Ticks && Overlaps(h.resource, r));
            return hold?.agent;
        }

        // ---------- Text ----------

        internal static string Describe(KeyState state, string forAgent, DateTime nowUtc)
        {
            var sb = new StringBuilder();
            if (state.held.Count == 0 && state.waiting.Count == 0) return "no keys held, nobody waiting";
            foreach (var h in state.held.OrderBy(h => h.agent, StringComparer.Ordinal).ThenBy(h => h.resource, StringComparer.Ordinal))
            {
                string task = string.IsNullOrEmpty(h.why) ? "" : $" ({h.why})";
                string you = h.agent == forAgent ? " ← you" : "";
                sb.Append($"held: {h.resource} by {h.agent}{task}, {Left(h.expiresTicks, nowUtc)} left{you}\n");
            }

            for (int i = 0; i < state.waiting.Count; i++)
            {
                var w = state.waiting[i];
                string you = w.agent == forAgent ? " ← you" : "";
                sb.Append($"line {i + 1}: {w.agent} wants {List(w.resources)}, waiting {(int)TimeSpan.FromTicks(nowUtc.Ticks - w.askedTicks).TotalSeconds}s{you}\n");
            }

            return sb.ToString().TrimEnd('\n');
        }

        /// <summary>For status.txt: <c>keys=3 waiting=1</c>, or empty when there are none.</summary>
        internal static string StatusField(KeyState state)
        {
            if (state == null || state.held.Count == 0 && state.waiting.Count == 0) return "";
            return " keys=" + state.held.Count.ToString(CultureInfo.InvariantCulture) +
                   (state.waiting.Count > 0 ? " waiting=" + state.waiting.Count.ToString(CultureInfo.InvariantCulture) : "");
        }

        // ---------- Command line ----------

        /// <summary>
        /// Splits <c>claim</c> / <c>release</c> arguments: resources (double quotes keep spaces together),
        /// then optional <c>for &lt;minutes&gt;</c> and <c>why &lt;text…&gt;</c>.
        /// </summary>
        internal static void ParseArgs(string arg, out List<string> resources, out int minutes, out string why)
        {
            resources = new List<string>();
            minutes = DefaultMinutes;
            why = "";
            var tokens = Tokens(arg ?? "");
            for (int i = 0; i < tokens.Count; i++)
            {
                var (word, quoted) = tokens[i];
                if (!quoted && word == "why")
                {
                    why = string.Join(" ", tokens.Skip(i + 1).Select(t => t.word));
                    return;
                }

                if (!quoted && word == "for" && i + 1 < tokens.Count &&
                    int.TryParse(tokens[i + 1].word, NumberStyles.None, CultureInfo.InvariantCulture, out int m))
                {
                    minutes = m;
                    i++;
                    continue;
                }

                resources.Add(word);
            }
        }

        private static List<(string word, bool quoted)> Tokens(string s)
        {
            var result = new List<(string, bool)>();
            int i = 0;
            while (i < s.Length)
            {
                if (char.IsWhiteSpace(s[i])) { i++; continue; }
                if (s[i] == '"')
                {
                    int end = s.IndexOf('"', i + 1);
                    if (end < 0) end = s.Length;
                    result.Add((s.Substring(i + 1, end - i - 1), true));
                    i = end + 1;
                    continue;
                }

                int start = i;
                while (i < s.Length && !char.IsWhiteSpace(s[i])) i++;
                result.Add((s.Substring(start, i - start), false));
            }

            return result;
        }

        // ---------- Helpers ----------

        private static int ClampMinutes(int minutes) => minutes < 1 ? DefaultMinutes : Math.Min(minutes, MaxMinutes);

        private static bool SameSet(List<string> a, List<string> b) =>
            a.Count == b.Count && a.All(x => b.Any(y => Same(x, y)));

        private static string List(IEnumerable<string> items) => string.Join(", ", items);

        private static string Iso(long ticks) => new DateTime(ticks, DateTimeKind.Utc).ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);

        private static string Clock(long ticks) => new DateTime(ticks, DateTimeKind.Utc).ToString("HH:mm:ss", CultureInfo.InvariantCulture) + " UTC";

        private static string Left(long expiresTicks, DateTime nowUtc)
        {
            var left = TimeSpan.FromTicks(Math.Max(0, expiresTicks - nowUtc.Ticks));
            return left.TotalMinutes >= 1 ? $"{(int)left.TotalMinutes} min" : $"{(int)left.TotalSeconds}s";
        }
    }
}
#endif

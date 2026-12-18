#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace UtilityTools.AIConsole
{
    [Serializable]
    internal sealed class BoardAgent
    {
        public string name;
        public string task;
        public long firstTicks;
        public long lastTicks;
        public string lastCommand;
        public bool lastFailed;
        public List<string> saved = new List<string>(); // newest last
    }

    [Serializable]
    internal sealed class BoardMessage
    {
        public long ticks;
        public string from;
        public string to; // an agent, or "all"
        public string text;
    }

    /// <summary>A note waiting for an agent's next command. Kept on disk so a domain reload doesn't lose it.</summary>
    [Serializable]
    internal sealed class BoardNote
    {
        public string agent;
        public string text;
    }

    /// <summary>Everything the board knows, as stored in agents.json.</summary>
    [Serializable]
    internal sealed class BoardState
    {
        public List<BoardAgent> agents = new List<BoardAgent>();
        public List<BoardMessage> messages = new List<BoardMessage>();
        public List<BoardNote> inbox = new List<BoardNote>();
    }

    /// <summary>What the rest of the Editor knows right now, for drawing the board.</summary>
    internal readonly struct BoardLive
    {
        public readonly string RunningAgent;
        public readonly string RunningCommand;
        public readonly IReadOnlyCollection<string> InLine;
        public readonly KeyState Keys;

        public BoardLive(string runningAgent, string runningCommand, IReadOnlyCollection<string> inLine, KeyState keys)
        {
            RunningAgent = runningAgent;
            RunningCommand = runningCommand;
            InLine = inLine ?? Array.Empty<string>();
            Keys = keys ?? new KeyState();
        }
    }

    /// <summary>
    /// Who is working on what, so agents in separate sessions see each other: each agent's task (from <c>hello</c>),
    /// what it is doing now, the keys it holds, what it saved, and messages between agents (<c>tell</c>).
    /// Pure logic on a <see cref="BoardState"/>; storage and commands are in <see cref="AgentBoardService"/>.
    /// </summary>
    internal static class AgentBoard
    {
        /// <summary>No command for this long and no keys: the agent is shown as gone.</summary>
        internal static readonly TimeSpan ActiveFor = TimeSpan.FromMinutes(30);
        /// <summary>Gone agents are dropped from the file after this long.</summary>
        internal static readonly TimeSpan ForgetAfter = TimeSpan.FromHours(4);
        internal const int MaxMessages = 20;
        internal const int MessagesShown = 8;
        internal const int MaxSaved = 6;
        internal const int MaxTaskChars = 120;
        internal const int MaxMessageChars = 300;
        internal const string All = "all";

        internal static BoardAgent Find(BoardState state, string agent) =>
            state.agents.FirstOrDefault(a => string.Equals(a.name, agent, StringComparison.Ordinal));

        private static BoardAgent Ensure(BoardState state, string agent, DateTime now)
        {
            var a = Find(state, agent);
            if (a != null) return a;
            a = new BoardAgent { name = agent, firstTicks = now.Ticks, lastTicks = now.Ticks };
            state.agents.Add(a);
            return a;
        }

        /// <summary>An agent sent a batch: it is alive, and this is what it is doing.</summary>
        internal static void Seen(BoardState state, string agent, string command, DateTime now)
        {
            if (string.IsNullOrEmpty(agent)) return;
            var a = Ensure(state, agent, now);
            a.lastTicks = now.Ticks;
            a.lastCommand = Clip(OneLine(command), 80);
            a.lastFailed = false;
        }

        internal static void Finished(BoardState state, string agent, bool failed)
        {
            var a = Find(state, agent);
            if (a != null) a.lastFailed = failed;
        }

        /// <summary>
        /// Sets the agent's task. The answer lists the other active agents, so one <c>hello</c> tells the newcomer who
        /// else is here. A name another session used a moment ago with a different task gets a warning.
        /// </summary>
        internal static string Hello(BoardState state, string agent, string task, DateTime now, KeyState keys)
        {
            task = Clip(OneLine(task), MaxTaskChars);
            var a = Find(state, agent);
            string warning = "";
            if (a != null && !string.IsNullOrEmpty(a.task) && task.Length > 0 && a.task != task &&
                now - new DateTime(a.lastTicks, DateTimeKind.Utc) < TimeSpan.FromMinutes(10))
                warning = $" (note: `{agent}` was working on \"{a.task}\" {Ago(a.lastTicks, now)} — if that wasn't you, pick another agent name)";

            a = Ensure(state, agent, now);
            a.lastTicks = now.Ticks;
            if (task.Length > 0) a.task = task;

            var others = Active(state, now, keys).Where(o => o.name != agent).ToList();
            string who = others.Count == 0
                ? "no other agents are active"
                : "other agents: " + string.Join("; ", others.Select(o => o.name + " (" + (string.IsNullOrEmpty(o.task) ? "no task given" : o.task) +
                                                                    KeysText(keys, o.name, ", holds ") + ")"));
            return (task.Length > 0 ? "hello " + agent + ": \"" + a.task + "\"" : "hello " + agent) + " — " + who + warning;
        }

        /// <summary>A message to one agent or to every other active agent; delivered with its next command.</summary>
        internal static string Tell(BoardState state, string from, string arg, DateTime now, KeyState keys)
        {
            arg = (arg ?? "").Trim();
            int space = arg.IndexOfAny(new[] { ' ', '\t' });
            if (space <= 0) return null;
            string to = arg.Substring(0, space);
            string text = Clip(OneLine(arg.Substring(space + 1)), MaxMessageChars);
            if (text.Length == 0) return null;

            List<string> recipients;
            if (to == All) recipients = Active(state, now, keys).Select(a => a.name).Where(n => n != from).ToList();
            else recipients = new List<string> { to };

            Ensure(state, from, now).lastTicks = now.Ticks;
            state.messages.Add(new BoardMessage { ticks = now.Ticks, from = from, to = to, text = text });
            if (state.messages.Count > MaxMessages) state.messages.RemoveRange(0, state.messages.Count - MaxMessages);
            foreach (var r in recipients) AddNote(state, r, "message from " + from + ": " + text);

            if (to == All) return recipients.Count == 0 ? "sent to all — no other agent is active yet; it stays on the board" : "sent to " + string.Join(", ", recipients);
            return Find(state, to) == null ? $"sent to {to} — no agent called {to} has been seen yet; it gets it with its first command" : "sent to " + to;
        }

        internal static void AddNote(BoardState state, string agent, string text)
        {
            if (string.IsNullOrEmpty(agent)) return;
            if (state.inbox.Any(n => n.agent == agent && n.text == text)) return;
            state.inbox.Add(new BoardNote { agent = agent, text = text });
        }

        /// <summary>Removes and returns the agent's waiting notes, oldest first.</summary>
        internal static List<string> TakeNotes(BoardState state, string agent)
        {
            var mine = state.inbox.Where(n => n.agent == agent).Select(n => n.text).ToList();
            state.inbox.RemoveAll(n => n.agent == agent);
            return mine;
        }

        internal static void Saved(BoardState state, string agent, string file, DateTime now)
        {
            if (string.IsNullOrEmpty(agent) || string.IsNullOrEmpty(file)) return;
            var a = Ensure(state, agent, now);
            a.saved.Remove(file);
            a.saved.Add(file);
            if (a.saved.Count > MaxSaved) a.saved.RemoveRange(0, a.saved.Count - MaxSaved);
        }

        internal static bool IsActive(BoardAgent a, DateTime now, KeyState keys) =>
            now - new DateTime(a.lastTicks, DateTimeKind.Utc) < ActiveFor ||
            keys.held.Any(h => h.agent == a.name && h.expiresTicks > now.Ticks) ||
            keys.waiting.Any(w => w.agent == a.name);

        internal static List<BoardAgent> Active(BoardState state, DateTime now, KeyState keys) =>
            state.agents.Where(a => IsActive(a, now, keys)).OrderByDescending(a => a.lastTicks).ToList();

        /// <summary>Drops agents gone for hours (and their undelivered notes). True when something was removed.</summary>
        internal static bool Prune(BoardState state, DateTime now, KeyState keys)
        {
            var forget = state.agents.Where(a => !IsActive(a, now, keys) && now - new DateTime(a.lastTicks, DateTimeKind.Utc) > ForgetAfter)
                .Select(a => a.name).ToList();
            if (forget.Count == 0) return false;
            state.agents.RemoveAll(a => forget.Contains(a.name));
            state.inbox.RemoveAll(n => forget.Contains(n.agent));
            return true;
        }

        /// <summary>What the agent is doing now, in a few words.</summary>
        internal static string StateOf(BoardAgent a, BoardLive live, DateTime now)
        {
            if (a.name == live.RunningAgent) return "working: " + Clip(OneLine(live.RunningCommand), 40);
            var wait = live.Keys.waiting.FirstOrDefault(w => w.agent == a.name);
            if (wait != null) return "waiting for keys: " + string.Join(" ", wait.resources);
            if (live.InLine.Contains(a.name)) return "in line for the Editor";
            if (!IsActive(a, now, live.Keys)) return "gone (" + Ago(a.lastTicks, now) + ")";
            return "idle " + Ago(a.lastTicks, now).Replace(" ago", "");
        }

        /// <summary>agents.md: one row per active agent, recently gone ones, and the latest messages.</summary>
        internal static string Render(BoardState state, BoardLive live, DateTime now)
        {
            var sb = new StringBuilder(1024);
            sb.Append("# AI Console — agents\n");
            sb.Append("updated ").Append(AIFormatTime(now)).Append(" · `hello <task>` to join · `tell <agent|all> <text>` to message\n\n");

            var active = Active(state, now, live.Keys);
            if (active.Count == 0) sb.Append("No agents are active.\n");
            else
            {
                sb.Append("| agent | now | task | keys | last command | saved |\n|---|---|---|---|---|---|\n");
                foreach (var a in active)
                    sb.Append("| ").Append(Cell(a.name))
                        .Append(" | ").Append(Cell(StateOf(a, live, now)))
                        .Append(" | ").Append(Cell(string.IsNullOrEmpty(a.task) ? "—" : a.task))
                        .Append(" | ").Append(Cell(KeysText(live.Keys, a.name, "", "—")))
                        .Append(" | ").Append(Cell((a.lastCommand ?? "—") + (a.lastFailed ? " (failed)" : "") + ", " + Ago(a.lastTicks, now)))
                        .Append(" | ").Append(Cell(a.saved.Count == 0 ? "—" : string.Join(", ", Enumerable.Reverse(a.saved).Select(ShortPath))))
                        .Append(" |\n");
            }

            var gone = state.agents.Where(a => !IsActive(a, now, live.Keys)).OrderByDescending(a => a.lastTicks).Take(5).ToList();
            if (gone.Count > 0)
                sb.Append("\nRecently gone: ").Append(string.Join(", ", gone.Select(a => a.name + " (" + Ago(a.lastTicks, now) + ")"))).Append('\n');

            if (state.messages.Count > 0)
            {
                sb.Append("\n## Messages (newest first)\n");
                foreach (var m in Enumerable.Reverse(state.messages).Take(MessagesShown))
                    sb.Append("- ").Append(AIFormatTime(new DateTime(m.ticks, DateTimeKind.Utc))).Append(' ')
                        .Append(m.from).Append(" → ").Append(m.to).Append(": ").Append(m.text).Append('\n');
            }

            return sb.ToString();
        }

        internal static string KeysText(KeyState keys, string agent, string prefix, string none = "")
        {
            var mine = keys.held.Where(h => h.agent == agent).Select(h => h.resource).ToList();
            return mine.Count == 0 ? none : prefix + string.Join(" ", mine);
        }

        internal static string Ago(long ticks, DateTime now)
        {
            var span = now - new DateTime(ticks, DateTimeKind.Utc);
            if (span < TimeSpan.Zero) span = TimeSpan.Zero;
            if (span.TotalSeconds < 60) return (int)span.TotalSeconds + "s ago";
            if (span.TotalMinutes < 60) return (int)span.TotalMinutes + "m ago";
            return (int)span.TotalHours + "h ago";
        }

        private static string AIFormatTime(DateTime t) => t.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + "Z";

        private static string ShortPath(string path)
        {
            int slash = path.LastIndexOf('/');
            return slash >= 0 ? path.Substring(slash + 1) : path;
        }

        private static string Cell(string s) => (s ?? "").Replace("|", "/").Replace("\n", " ");

        private static string OneLine(string s) => (s ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim();

        private static string Clip(string s, int max) => s.Length > max ? s.Substring(0, max - 1) + "…" : s;
    }
}
#endif

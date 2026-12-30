#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace UtilityTools.AIConsole
{
    /// <summary>
    /// The Editor side of <see cref="AgentBoard"/>: keeps the state in <c>agents.json</c> (survives domain reloads and
    /// restarts) and writes <c>agents.md</c>, the board agents and people read. Main thread only.
    /// </summary>
    [InitializeOnLoad]
    internal static class AgentBoardService
    {
        internal const string StateFile = "agents.json";
        internal const string BoardFile = "agents.md";
        private const double WriteDelay = 0.3;      // batches several changes into one write
        private const double AgeRefresh = 60;       // "idle 3m" stays roughly right while agents are active

        private static BoardState s_State;
        private static bool s_Dirty;
        private static double s_WriteAt;
        private static double s_NextAgeRefresh;
        private static string s_LastBoard;
        private static HashSet<string> s_InLine = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Raised after the board changes, for the AI Console window.</summary>
        public static event Action Changed;

        static AgentBoardService()
        {
            EditorApplication.update += Update;
        }

        internal static BoardState State => s_State ?? (s_State = Load(AIBridge.FullFolder));

        internal static IReadOnlyCollection<string> InLine => s_InLine;

        /// <summary>" agents=3" in status.txt when more than one agent is active, so each knows to read agents.md.</summary>
        internal static string StatusField
        {
            get
            {
                int n = AgentBoard.Active(State, DateTime.UtcNow, ResourceKeyService.State).Count;
                return n > 1 ? " agents=" + n : "";
            }
        }

        /// <summary>True when an agent sent something lately or holds keys.</summary>
        internal static bool AnyActive => AgentBoard.Active(State, DateTime.UtcNow, ResourceKeyService.State).Count > 0;

        internal static void Seen(string agent, string command)
        {
            AgentBoard.Seen(State, agent, command, DateTime.UtcNow);
            MarkDirty();
        }

        internal static void Finished(string agent, bool failed)
        {
            int compile = ConsoleStore.CompileErrorCount, errors = ConsoleStore.ErrorCount;
            string end = compile == 0 && errors == 0 ? "no errors"
                : string.Join(", ", new[] { compile > 0 ? compile + " compile error" + (compile == 1 ? "" : "s") : null,
                                            errors > 0 ? errors + " error" + (errors == 1 ? "" : "s") : null }.Where(x => x != null));
            AgentBoard.Finished(State, agent, failed, end);
            MarkDirty();
        }

        /// <summary>Null when the request may run; otherwise why not (another session uses the name).</summary>
        internal static string CheckSession(string agent, string code, out string note)
        {
            string refusal = AgentBoard.CheckSession(State, agent, code, DateTime.UtcNow, ResourceKeyService.State, out note);
            MarkDirty();
            return refusal;
        }

        internal static string Handover(string agent, string text)
        {
            string answer = AgentBoard.Handover(State, agent, text, DateTime.UtcNow);
            if (answer != null) MarkDirty();
            return answer;
        }

        internal static string Hello(string agent, string task)
        {
            string text = AgentBoard.Hello(State, agent, task, DateTime.UtcNow, ResourceKeyService.State);
            if (!string.IsNullOrWhiteSpace(task)) ConsoleCapture.AddMarker("◆ Agents: " + agent + " — " + task.Trim());
            MarkDirty();
            return text;
        }

        internal static string Tell(string from, string arg)
        {
            string text = AgentBoard.Tell(State, from, arg, DateTime.UtcNow, ResourceKeyService.State);
            if (text != null) MarkDirty();
            return text;
        }

        internal static void AddNote(string agent, string note)
        {
            AgentBoard.AddNote(State, agent, note);
            MarkDirty();
        }

        /// <summary>Called when the agent's batch starts: its notes and messages go into its first command's result.</summary>
        internal static void Deliver(string agent)
        {
            var notes = AgentBoard.TakeNotes(State, agent);
            if (notes.Count == 0) return;
            foreach (var note in notes) AICommands.NoteSaveInfo(note.StartsWith("message from ", StringComparison.Ordinal) ? note : "note: " + note);
            MarkDirty();
        }

        internal static void SavedBy(string agent, IEnumerable<string> paths)
        {
            if (string.IsNullOrEmpty(agent) || agent == KeyEnforcement.User) return;
            bool any = false;
            foreach (var path in paths)
            {
                string file = ResourceKeys.Normalize(path);
                if (file == null) continue;
                AgentBoard.Saved(State, agent, file, DateTime.UtcNow);
                any = true;
            }
            if (any) MarkDirty();
        }

        /// <summary>The agents whose requests are waiting in the queue, from the last poll.</summary>
        internal static void SetInLine(IEnumerable<string> agents)
        {
            var now = new HashSet<string>(agents, StringComparer.Ordinal);
            if (now.SetEquals(s_InLine)) return;
            s_InLine = now;
            MarkDirty();
        }

        internal static BoardLive Live() =>
            new BoardLive(AICommands.CurrentAgent, AICommands.CurrentCommandText, s_InLine, ResourceKeyService.State);

        internal static string Render() => AgentBoard.Render(State, Live(), DateTime.UtcNow);

        internal static void MarkDirty()
        {
            if (!s_Dirty) s_WriteAt = EditorApplication.timeSinceStartup + WriteDelay;
            s_Dirty = true;
        }

        private static void Update()
        {
            if (!AIBridge.Enabled) return;
            double now = EditorApplication.timeSinceStartup;
            if (!s_Dirty && now >= s_NextAgeRefresh)
            {
                s_NextAgeRefresh = now + AgeRefresh;
                var utc = DateTime.UtcNow;
                if (AgentBoard.Prune(State, utc, ResourceKeyService.State)) s_Dirty = true;
                else if (State.agents.Count > 0) WriteBoard(); // ages only
            }

            if (s_Dirty && now >= s_WriteAt) Write();
        }

        private static void Write()
        {
            s_Dirty = false;
            try
            {
                AIBridge.WriteAtomic(Path.Combine(AIBridge.FullFolder, StateFile), JsonUtility.ToJson(State, true));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[UtilityTools] AI Console could not save " + StateFile + ": " + e.Message);
            }

            WriteBoard();
            AIBridge.Flush(true); // status.txt shows agents=…
            Changed?.Invoke();
        }

        private static void WriteBoard()
        {
            string board = Render();
            if (board == s_LastBoard) return;
            try
            {
                AIBridge.WriteAtomic(Path.Combine(AIBridge.FullFolder, BoardFile), board);
                s_LastBoard = board;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[UtilityTools] AI Console could not write " + BoardFile + ": " + e.Message);
            }
        }

        /// <summary>Reads agents.json; a missing or unreadable file gives an empty board (it only describes, never decides).</summary>
        internal static BoardState Load(string folder)
        {
            string path = Path.Combine(folder, StateFile);
            try
            {
                if (!File.Exists(path)) return new BoardState();
                return Parse(File.ReadAllText(path));
            }
            catch (Exception)
            {
                return new BoardState();
            }
        }

        internal static BoardState Parse(string text)
        {
            if (string.IsNullOrWhiteSpace(text) || text.IndexOf('\0') >= 0) return new BoardState();
            BoardState state;
            try { state = JsonUtility.FromJson<BoardState>(text); }
            catch (Exception) { return new BoardState(); }
            if (state == null) return new BoardState();
            state.agents = (state.agents ?? new List<BoardAgent>()).Where(a => a != null && !string.IsNullOrEmpty(a.name)).ToList();
            foreach (var a in state.agents) a.saved = a.saved ?? new List<string>();
            state.messages = (state.messages ?? new List<BoardMessage>()).Where(m => m != null).ToList();
            state.inbox = (state.inbox ?? new List<BoardNote>()).Where(n => n != null && !string.IsNullOrEmpty(n.agent)).ToList();
            return state;
        }
    }

    internal sealed class HelloVerb : IInstantVerb
    {
        public string Name => "hello";
        public string Usage => "hello <your task> — join the agents board; lists the other agents";
        public bool ReadOnly => true;

        public AgentVerbResult Start(AgentVerbCall call) => AgentVerbResult.Success(AgentBoardService.Hello(call.Agent, call.Arg));

        public AgentVerbResult Check(AgentVerbCall call) => AgentVerbResult.Failure("interrupted");
    }

    internal sealed class TellVerb : IInstantVerb
    {
        public string Name => "tell";
        public string Usage => "tell <agent|all> <text> — message other agents (they get it with their next command)";
        public bool ReadOnly => true;

        public AgentVerbResult Start(AgentVerbCall call)
        {
            string text = AgentBoardService.Tell(call.Agent, call.Arg);
            return text == null ? AgentVerbResult.Failure("usage: " + Usage) : AgentVerbResult.Success(text);
        }

        public AgentVerbResult Check(AgentVerbCall call) => AgentVerbResult.Failure("interrupted");
    }

    internal sealed class HandoverVerb : IInstantVerb
    {
        public string Name => "handover";
        public string Usage => "handover <what is done, what is left> — for the next session on this task (shown by hello)";
        public bool ReadOnly => true;

        public AgentVerbResult Start(AgentVerbCall call)
        {
            string text = AgentBoardService.Handover(call.Agent, call.Arg);
            return text == null ? AgentVerbResult.Failure("usage: " + Usage) : AgentVerbResult.Success(text);
        }

        public AgentVerbResult Check(AgentVerbCall call) => AgentVerbResult.Failure("interrupted");
    }

    internal sealed class AgentsVerb : IInstantVerb
    {
        public string Name => "agents";
        public string Usage => "agents — who is working on what (same as agents.md)";
        public bool ReadOnly => true;

        public AgentVerbResult Start(AgentVerbCall call) => AgentVerbResult.Success(AgentBoardService.Render());

        public AgentVerbResult Check(AgentVerbCall call) => AgentVerbResult.Failure("interrupted");
    }
}
#endif

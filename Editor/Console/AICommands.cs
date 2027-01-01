#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;

namespace UtilityTools.AIConsole
{
    /// <summary>
    /// Lets an AI agent drive the Editor through files: it writes <c>commands.txt</c> in the AI folder,
    /// Unity takes it, runs the commands in order and writes <c>results.txt</c>. A running batch survives
    /// domain reloads (compiles, entering Play Mode) through SessionState.
    /// </summary>
    [InitializeOnLoad]
    internal static class AICommands
    {
        internal const string CommandsFile = "commands.txt";
        internal const string ResultsFile = "results.txt";

        private const string BatchKey = "UtilityTools.AIConsole.CommandBatch";
        private const string SeqKey = "UtilityTools.AIConsole.CommandSeq";
        private const double PollInterval = 0.25;
        /// <summary>A command file younger than this may still be being written.</summary>
        private static readonly TimeSpan SettleTime = TimeSpan.FromMilliseconds(150);
        /// <summary>After refresh/compile: how long to wait for a compile to start before "nothing to compile".</summary>
        private static readonly TimeSpan CompileGrace = TimeSpan.FromSeconds(2.5);
        /// <summary>Once commands took this long in one Editor tick, the next one waits for the next tick.</summary>
        private static readonly TimeSpan MaxTickTime = TimeSpan.FromMilliseconds(100);

        [Serializable]
        private sealed class Command
        {
            public int n;
            public string verb;
            public string arg;
            public string text;
            public string state = "queued"; // queued | running | done | failed
            public string result = "";
            public long startTicks;
            public long returnedTicks; // when the call into Unity came back; the console then watches for the end
            public long endTicks;
            public long baselineTicks; // LastCompileTicks when a refresh/compile started
            public bool compileSeen;
            public int fromId;         // ask: first entry id written while waiting
            public double seconds;
            public string data;        // state an extension verb keeps across domain reloads
        }

        [Serializable]
        private sealed class Batch
        {
            public int number;
            public long writtenTicks;
            public long pickedUpTicks;
            public string agent = AgentQueue.LegacyAgent;
            public string request = CommandsFile; // file name in queue/, or commands.txt
            public bool legacy = true;
            public string session;
            public long previousAnswerTicks;
            public List<Span> waits = new List<Span>();
            public bool refused; // another session uses the agent name: nothing ran, the board is left alone
            public List<Command> commands = new List<Command>();
        }

        private static Batch s_Batch;
        private static readonly List<string> s_SaveNotes = new List<string>();

        /// <summary>The agent whose batch is running, or null (then changes come from the user).</summary>
        internal static string CurrentAgent => s_Batch?.agent;

        /// <summary>When Unity took the running batch (UTC ticks), and its command lines, for the queue panel.</summary>
        internal static long CurrentSince => s_Batch?.pickedUpTicks ?? 0;
        internal static IReadOnlyList<string> CurrentCommands => s_Batch == null ? (IReadOnlyList<string>)Array.Empty<string>() : s_Batch.commands.Select(c => c.text).ToList();

        /// <summary>The line of the command running now, for the agents board; null when idle.</summary>
        internal static string CurrentCommandText => Current()?.text;

        /// <summary>A save the running command made was refused or undone: its result says so and it fails.</summary>
        internal static void NoteRefusedSave(string note)
        {
            if (s_Batch != null && !s_SaveNotes.Contains(note)) s_SaveNotes.Add(note);
        }

        private static readonly List<string> s_SaveInfo = new List<string>();

        /// <summary>Something the running command's save led to (a merge): added to its result, which stays a success.</summary>
        internal static void NoteSaveInfo(string note)
        {
            if (s_Batch != null && !s_SaveInfo.Contains(note)) s_SaveInfo.Add(note);
        }
        private static double s_LastPoll;
        private static bool s_WarnedIo;
        private static int s_QueueLength;
        private static LeaseInfo s_Lease;
        /// <summary>A finished batch whose final answer could not be written yet; retried on the next polls.</summary>
        private static Batch s_UnwrittenBatch;

        /// <summary>Raised when a batch starts, a command changes state or an ask is answered.</summary>
        public static event Action Changed;

        public static bool Busy => s_Batch != null;

        /// <summary>Requests waiting in the queue at the last poll (not counting the running batch).</summary>
        internal static int QueueLength => s_QueueLength;

        /// <summary>The lease as of the last read of its file; <c>null</c> or expired = free.</summary>
        internal static LeaseInfo Lease => s_Lease;

        static AICommands()
        {
            string json = SessionState.GetString(BatchKey, "");
            if (json.Length > 0)
            {
                try { s_Batch = JsonUtility.FromJson<Batch>(json); }
                catch (Exception) { s_Batch = null; }
                if (s_Batch != null && s_Batch.commands.Count == 0) s_Batch = null;
            }

            // Before anything reports them: a batch that finishes on the first tick after a domain reload would
            // otherwise say the lease is free and nobody waits.
            if (AIBridge.Enabled) ReadLeaseAndQueue();

            EditorApplication.update += Tick;
        }

        // ---------- Ask (shown by the AI Console window) ----------

        public readonly struct AskRequest
        {
            public readonly int Number;
            public readonly string Text;
            public readonly DateTime StartedUtc;

            public AskRequest(int number, string text, DateTime startedUtc)
            {
                Number = number;
                Text = text;
                StartedUtc = startedUtc;
            }
        }

        /// <summary>The question waiting for the user, if any.</summary>
        public static bool TryGetPendingAsk(out AskRequest request)
        {
            var c = Current();
            if (c != null && c.verb == "ask" && c.state == "running")
            {
                request = new AskRequest(c.n, c.arg, new DateTime(c.startTicks, DateTimeKind.Utc));
                return true;
            }

            request = default;
            return false;
        }

        /// <summary>The user's answer to the pending ask: done, or could not do it, with an optional note.</summary>
        public static void Answer(bool done, string note)
        {
            var c = Current();
            if (c == null || c.verb != "ask" || c.state != "running") return;

            note = (note ?? "").Replace('\n', ' ').Replace('\r', ' ').Trim();
            ConsoleCapture.Drain();
            int to = ConsoleStore.LastId;
            string range = to >= c.fromId ? $"logs=#{c.fromId}..#{to} ({Summarize(c.fromId, to)})" : "logs=none";
            string quoted = note.Length > 0 ? " note=\"" + note.Replace("\"", "'") + "\"" : "";
            ConsoleCapture.AddMarker((done ? "◆ User: done" : "◆ User: could not do it") + (note.Length > 0 ? " — " + note : ""));
            Finish(c, done, (done ? "user=done" : "user=could-not") + quoted + " " + range);
        }

        // ---------- Loop ----------

        private static void Tick()
        {
            // The queue first: a message that arrived during a slow command is answered before the next one starts.
            UnityActivity.OnTurn();
            bool running = s_Batch != null;
            Poll();
            if (running) Advance();
            UnityActivity.ConsoleWorked();
        }

        private static void Poll()
        {
            if (!Enabled) return;
            double now = EditorApplication.timeSinceStartup;
            if (now - s_LastPoll < PollInterval) return;
            s_LastPoll = now;

            RetryUnwrittenAnswer();
            var pending = RefreshSnapshot();
            if (pending == null) return;
            if (s_Batch == null) TryPickUp(pending);
            else AnswerBetweenCommands(pending);
            TellTheLine(pending);
        }

        private static void TellTheLine(List<AgentRequest> pending)
        {
            try
            {
                pending.RemoveAll(p => !File.Exists(p.Path)); // taken or taken back since the list was made
                WaitingLine.Update(AIBridge.FullFolder, pending, s_Batch?.agent, ActiveHolder() != null ? s_Lease : null, DateTime.UtcNow);
            }
            catch (Exception e)
            {
                WarnOnce(e);
            }
        }

        private static bool Enabled => ConsoleProjectSettings.instance.aiCommandsEnabled && AIBridge.Enabled;

        /// <summary>Reloads the lease and the waiting requests; <c>null</c> when the folder can't be read.</summary>
        private static List<AgentRequest> RefreshSnapshot()
        {
            string holderBefore = ActiveHolder();
            int queueBefore = s_QueueLength;
            var pending = ReadLeaseAndQueue();
            if (pending == null) return null;

            AgentBoardService.SetInLine(pending.Select(p => p.Agent));
            if (queueBefore != s_QueueLength || holderBefore != ActiveHolder()) AIBridge.Flush(true); // keep status.txt's queue/lease current
            return pending;
        }

        private static List<AgentRequest> ReadLeaseAndQueue()
        {
            try
            {
                s_Lease = AgentLease.Load(AIBridge.FullFolder);
                var pending = AgentQueue.Pending(AIBridge.FullFolder);
                s_QueueLength = pending.Count;
                return pending;
            }
            catch (Exception e)
            {
                WarnOnce(e);
                return null;
            }
        }

        private static string ActiveHolder() => AgentLease.IsActive(s_Lease, DateTime.UtcNow) ? s_Lease.agent : null;

        /// <summary>Starts the oldest request the lease allows. Requests blocked by another agent's lease wait.</summary>
        private static void TryPickUp(List<AgentRequest> pending)
        {
            var nowUtc = DateTime.UtcNow;
            foreach (var request in pending)
            {
                if (nowUtc - request.WrittenUtc < SettleTime) return; // this and every younger file may still be being written
                if (!TryRead(request.Path, out string text)) return;

                var lines = CommandLine.Parse(text);
                if (!AgentLease.Allows(s_Lease, request.Agent, lines, nowUtc))
                {
                    UnityActivity.LeaseBlocks(request.Name, s_Lease, nowUtc.Ticks);
                    continue;
                }

                StartBatch(request, lines, CommandLine.SessionOf(text));
                return;
            }
        }

        /// <summary>
        /// While a request runs, other agents' requests that only use the board, the keys or the lease are answered
        /// between its commands: a message to the agent keeping Unity busy must not wait for that agent to finish.
        /// </summary>
        private static void AnswerBetweenCommands(List<AgentRequest> pending)
        {
            foreach (var request in pending)
            {
                if (request.Legacy || request.Agent == s_Batch.agent) continue; // an agent's own requests stay in order
                if (DateTime.UtcNow - request.WrittenUtc < SettleTime || !TryRead(request.Path, out string text)) continue;
                var lines = CommandLine.Parse(text);
                if (!AgentVerbs.AllInstant(lines)) continue;

                var running = s_Batch;
                var saveNotes = s_SaveNotes.ToArray();
                var saveInfo = s_SaveInfo.ToArray();
                s_SaveNotes.Clear();
                s_SaveInfo.Clear();
                try
                {
                    StartBatch(request, lines, CommandLine.SessionOf(text));
                    // Each pass finishes at least one command; bounded, so a wrong IInstantVerb can't hang the Editor.
                    for (int i = 0; i <= lines.Count && s_Batch != null; i++) Advance();
                }
                finally
                {
                    s_Batch = running;
                    s_SaveNotes.AddRange(saveNotes);
                    s_SaveInfo.AddRange(saveInfo);
                    Save();
                }
            }
        }

        private static bool TryRead(string path, out string text)
        {
            text = null;
            try
            {
                text = File.ReadAllText(path);
                return true;
            }
            catch (IOException)
            {
                return false; // still being written; next poll
            }
            catch (Exception e)
            {
                WarnOnce(e);
                return false;
            }
        }

        private static void StartBatch(AgentRequest request, List<CommandLine> lines, string session = null)
        {
            int number = SessionState.GetInt(SeqKey, 0) + 1;
            SessionState.SetInt(SeqKey, number);
            long now = DateTime.UtcNow.Ticks;
            var known = UnityActivity.Until(now);
            if (s_Batch != null)
                known.Add(new Span(UnityActivity.Request, s_Batch.pickedUpTicks, now, UnityActivity.RequestDetail(s_Batch.agent, s_Batch.request, CommandsOf(s_Batch))));
            s_Batch = new Batch
            {
                number = number,
                writtenTicks = request.WrittenUtc.Ticks,
                pickedUpTicks = now,
                waits = RequestTrace.ExplainWait(request.Name, request.WrittenUtc.Ticks, now, known),
                session = session,
                previousAnswerTicks = UnityActivity.PreviousAnswer(request.Agent),
                agent = request.Agent,
                request = request.Name,
                legacy = request.Legacy
            };
            for (int i = 0; i < lines.Count; i++)
                s_Batch.commands.Add(new Command { n = i + 1, verb = lines[i].Verb, arg = lines[i].Arg, text = lines[i].Text });
            // Another session using this agent name must not renew its keys or read its notes: refuse the whole request.
            string refusal = null, takeover = null;
            if (!request.Legacy) refusal = AgentBoardService.CheckSession(request.Agent, session, out takeover);
            if (refusal != null)
            {
                s_Batch.refused = true;
                foreach (var c in s_Batch.commands)
                {
                    c.state = "failed";
                    c.result = refusal;
                }
            }
            else
            {
                ResourceKeyService.Renew(request.Agent); // any request shows the agent is alive: its keys last longer
                AgentBoardService.Seen(request.Agent, string.Join("; ", lines.Select(l => l.Text)));
                if (takeover != null) NoteSaveInfo(takeover);
                KeyCoordination.Deliver(request.Agent); // notes for it go into its first command's result
            }

            TraceFile.PickedUp(UnityActivity.RequestDetail(request.Agent, request.Name, CommandsOf(s_Batch)), now);
            WaitingLine.Taken(request.Name);
            // The result says "running" before the request file disappears, so an agent that sees its file gone
            // never reads the previous batch's "done".
            WriteResults();
            try { File.Delete(request.Path); }
            catch (Exception e) { WarnOnce(e); }
            s_QueueLength = Math.Max(0, s_QueueLength - 1);

            if (s_Batch.commands.Count == 0)
            {
                CompleteBatch();
                return;
            }

            Save();
            Changed?.Invoke();
            Advance();
        }

        private static void Advance()
        {
            // Several instant commands (mark, clear…) may finish in one tick. After a slow one Unity gets a turn first:
            // it redraws, and requests that can be answered between commands are.
            var started = DateTime.UtcNow;
            for (int guard = 0; guard < 32 && s_Batch != null; guard++)
            {
                if (guard > 0 && DateTime.UtcNow - started > MaxTickTime && Current() != null) return;
                var c = Current();
                if (c == null)
                {
                    CompleteBatch();
                    return;
                }

                string before = c.state;
                EditorWatchdog.AgentWorks = true;
                try
                {
                    if (c.state == "queued")
                    {
                        Start(c);
                        c.returnedTicks = DateTime.UtcNow.Ticks;
                        Save();
                    }
                    else Check(c);
                }
                finally
                {
                    EditorWatchdog.AgentWorks = false;
                }

                if (c.state == before || c.state == "running") return;
            }
        }

        private static Command Current()
        {
            if (s_Batch == null) return null;
            foreach (var c in s_Batch.commands)
                if (c.state == "queued" || c.state == "running") return c;
            return null;
        }

        // ---------- Commands ----------

        private static void Start(Command c)
        {
            c.startTicks = DateTime.UtcNow.Ticks;
            c.state = "running";
            try
            {
                switch (c.verb)
                {
                    case "refresh":
                        if (PlayModeScripts.Holding) { Finish(c, false, PlayModeScripts.NotNow(s_Batch.agent)); return; }
                        c.baselineTicks = ConsoleStore.LastCompileTicks;
                        Save();
                        AssetDatabase.Refresh();
                        break;

                    case "compile":
                        if (PlayModeScripts.Holding) { Finish(c, false, PlayModeScripts.NotNow(s_Batch.agent)); return; }
                        c.baselineTicks = ConsoleStore.LastCompileTicks;
                        Save();
                        // "compile all": clean rebuild, so every assembly reports its warnings again.
                        if (string.Equals(c.arg, "all", StringComparison.OrdinalIgnoreCase))
                            CompilationPipeline.RequestScriptCompilation(RequestScriptCompilationOptions.CleanBuildCache);
                        else
                            CompilationPipeline.RequestScriptCompilation();
                        break;

                    case "clear":
                        ConsoleCapture.ClearAll("AI");
                        Finish(c, true, "cleared");
                        return;

                    case "play":
                        if (EditorApplication.isPlaying) { Finish(c, true, "already in Play Mode"); return; }
                        if (ConsoleStore.CompileErrorCount > 0 || EditorUtility.scriptCompilationFailed)
                        {
                            Finish(c, false, "compile errors block Play Mode — listed under status below");
                            return;
                        }
                        Save();
                        EditorApplication.isPlaying = true;
                        break;

                    case "stop":
                        if (!EditorApplication.isPlaying) { Finish(c, true, "not in Play Mode"); return; }
                        c.baselineTicks = ConsoleStore.LastCompileTicks;
                        c.compileSeen = PlayModeScripts.ScriptsWait;
                        Save();
                        EditorApplication.isPlaying = false;
                        break;

                    case "pause":
                    case "resume":
                        if (!EditorApplication.isPlaying) { Finish(c, false, "not in Play Mode"); return; }
                        EditorApplication.isPaused = c.verb == "pause";
                        Finish(c, true, c.verb == "pause" ? "paused" : "resumed");
                        return;

                    case "wait":
                        if (!double.TryParse(c.arg.TrimEnd('s'), NumberStyles.Float, CultureInfo.InvariantCulture, out double secs) ||
                            secs < 0)
                        {
                            Finish(c, false, "usage: wait <seconds> (max 300)");
                            return;
                        }
                        c.seconds = Math.Min(secs, 300);
                        break;

                    case "mark":
                        ConsoleCapture.AddMarker("◆ " + (c.arg.Length > 0 ? c.arg : "AI mark"));
                        ConsoleCapture.Drain();
                        Finish(c, true, "#" + ConsoleStore.LastId);
                        return;

                    case "show":
                        Show(c);
                        return;

                    case "ask":
                        if (c.arg.Length == 0) { Finish(c, false, "usage: ask <what the user should do>"); return; }
                        ConsoleCapture.AddMarker("◆ AI asks: " + c.arg);
                        ConsoleCapture.Drain();
                        c.fromId = ConsoleStore.LastId + 1;
                        Save();
                        AIConsoleWindow.ShowAsk(c.arg);
                        break;

                    case "lease":
                        RunLease(c);
                        return;

                    case "status":
                        Finish(c, true, "see status line below");
                        return;

                    case "menu":
                        if (!ConsoleProjectSettings.instance.aiAllowMenuCommands)
                        {
                            Finish(c, false, "menu commands are off (Project Settings › Utility Tools › AI Console › AI agents)");
                            return;
                        }
                        bool ran = EditorApplication.ExecuteMenuItem(c.arg);
                        Finish(c, ran, ran ? "ran" : "no such menu item");
                        return;

                    case "help":
                        Finish(c, true, Help());
                        return;

                    default:
                        if (AgentVerbs.TryGet(c.verb, out var verb)) RunVerb(c, verb, starting: true);
                        else Finish(c, false, "unknown command — send `help`");
                        return;
                }
            }
            catch (Exception e)
            {
                Finish(c, false, e.GetType().Name + ": " + e.Message);
                return;
            }

            WriteResults();
            Changed?.Invoke();
        }

        private static void Check(Command c)
        {
            var elapsed = DateTime.UtcNow - new DateTime(c.startTicks, DateTimeKind.Utc);
            switch (c.verb)
            {
                case "refresh":
                case "compile":
                    if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                    {
                        if (!c.compileSeen) { c.compileSeen = true; Save(); }
                        return;
                    }

                    if (ConsoleStore.LastCompileTicks > c.baselineTicks)
                    {
                        int errors = ConsoleStore.CompileErrorCount;
                        Finish(c, errors == 0, (errors == 0 ? "compiled" : $"compile failed: {errors} error(s) — listed under status below" + KeyCoordination.CompileErrorOwners(s_Batch.agent)) + Took(elapsed));
                    }
                    else if (!c.compileSeen && elapsed > CompileGrace)
                    {
                        Finish(c, true, (c.verb == "refresh" ? "imported; no script changes" : "nothing to compile") + Took(elapsed));
                    }
                    else if (elapsed > TimeSpan.FromMinutes(10))
                    {
                        Finish(c, false, "timed out waiting for the compile");
                    }
                    return;

                case "play":
                    if (EditorApplication.isPlaying && (!EditorApplication.isCompiling || PlayModeScripts.Holding))
                        Finish(c, true, "mode=play" + (PlayModeScripts.ScriptsWait ? "; scripts saved meanwhile load after `stop`" : "") + Took(elapsed));
                    else if (!EditorApplication.isPlayingOrWillChangePlaymode && elapsed > TimeSpan.FromSeconds(3))
                        Finish(c, false, EditorApplication.isCompiling || ConsoleStore.LastCompileTicks > c.startTicks
                            ? "a script changed while the game started, so Unity stopped it — `play` again (its preference Script Changes While Playing decides this)"
                            : "Unity did not enter Play Mode — errors under status below");
                    else if (elapsed > TimeSpan.FromMinutes(2))
                        Finish(c, false, "timed out entering Play Mode");
                    return;

                case "stop":
                    if (!EditorApplication.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
                    {
                        if (!c.compileSeen) Finish(c, true, "mode=edit" + Took(elapsed));
                        else if (HeldScriptsLoaded(c, elapsed)) Finish(c, ConsoleStore.CompileErrorCount == 0, "mode=edit; scripts saved during Play Mode " +
                            (ConsoleStore.CompileErrorCount == 0 ? "loaded" : "don't compile — listed under status below" + KeyCoordination.CompileErrorOwners(s_Batch.agent)) + Took(elapsed));
                    }
                    else if (elapsed > TimeSpan.FromMinutes(1))
                        Finish(c, false, "timed out leaving Play Mode");
                    return;

                case "wait":
                    if (elapsed.TotalSeconds >= c.seconds) Finish(c, true, "waited " + c.seconds.ToString("0.#", CultureInfo.InvariantCulture) + "s");
                    return;

                case "ask":
                    return; // answered from the window

                default:
                    if (AgentVerbs.TryGet(c.verb, out var verb)) RunVerb(c, verb, starting: false);
                    else Finish(c, false, "interrupted");
                    return;
            }
        }

        /// <summary>After Play Mode the held scripts compile by themselves; the next command must not run in between.</summary>
        private static bool HeldScriptsLoaded(Command c, TimeSpan elapsed)
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return elapsed > TimeSpan.FromMinutes(10);
            return ConsoleStore.LastCompileTicks > c.baselineTicks || elapsed > CompileGrace + CompileGrace;
        }

        private static void RunVerb(Command c, IAgentVerb verb, bool starting)
        {
            var call = new AgentVerbCall(c.arg, s_Batch.agent, s_Batch.request, c.n, new DateTime(c.startTicks, DateTimeKind.Utc), c.data);
            AgentVerbResult result;
            try
            {
                result = starting ? verb.Start(call) : verb.Check(call);
            }
            catch (Exception e)
            {
                var inner = e is System.Reflection.TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                Finish(c, false, inner.GetType().Name + ": " + inner.Message);
                return;
            }

            if (result.Done)
            {
                Finish(c, result.Ok, result.Text);
                return;
            }

            if (call.Data == c.data && !starting) return;
            c.data = call.Data;
            Save();
            WriteResults();
            Changed?.Invoke();
        }

        private static string Help()
        {
            var sb = new StringBuilder("verbs: ").Append(string.Join(" ", CommandLine.Verbs));
            foreach (var verb in AgentVerbs.All) sb.Append(" · ").Append(verb.Usage);
            return sb.ToString();
        }

        private static void Show(Command c)
        {
            int id = CommandLine.ParseId(c.arg);
            ConsoleCapture.Drain();
            var e = id >= 0 ? ConsoleStore.FindById(id) : null;
            if (e == null)
            {
                Finish(c, false, id < 0 ? "usage: show <id>" : $"no entry #{id} in this session");
                return;
            }

            AIConsoleWindow.Reveal(e);
            Finish(c, true, "shown #" + id);
        }

        private static void RunLease(Command c)
        {
            string folder = AIBridge.FullFolder;
            var nowUtc = DateTime.UtcNow;
            var loaded = AgentLease.Load(folder);
            var current = AgentLease.IsActive(loaded, nowUtc) ? loaded : null;
            bool othersWait = AgentQueue.Pending(folder).Any(p => p.Agent != s_Batch.agent);
            string result = AgentLease.Apply(current, s_Batch.agent, c.arg, nowUtc, out var next, out bool ok, othersWait);

            if (ok && !ReferenceEquals(next, current))
            {
                AgentLease.Store(folder, next);
                s_Lease = next;
                ConsoleCapture.AddMarker("◆ Lease: " + s_Batch.agent + " — " + result);
            }

            Finish(c, ok, result);
        }

        private static string Took(TimeSpan t) => string.Format(CultureInfo.InvariantCulture, " ({0:0.0}s)", t.TotalSeconds);

        private static string Summarize(int from, int to)
        {
            int errors = 0, warnings = 0, logs = 0;
            foreach (var e in ConsoleStore.Entries)
            {
                if (e.id < from || e.id > to || e.kind == EntryKind.Marker) continue;
                if (e.IsError) errors++;
                else if (e.IsWarning) warnings++;
                else logs++;
            }

            return $"{errors} errors, {warnings} warnings, {logs} logs";
        }

        private static void Finish(Command c, bool ok, string result)
        {
            if (s_SaveInfo.Count > 0)
            {
                result = (result ?? "") + " — " + string.Join("; ", s_SaveInfo);
                s_SaveInfo.Clear();
            }

            if (s_SaveNotes.Count > 0)
            {
                ok = false;
                result = (result ?? "") + " — but " + string.Join("; ", s_SaveNotes);
                s_SaveNotes.Clear();
            }

            c.state = ok ? "done" : "failed";
            c.endTicks = DateTime.UtcNow.Ticks;
            c.result = KeepOnOneLine(c, result);
            Save();
            WriteResults();
            Changed?.Invoke();
        }

        /// <summary>
        /// Results are one line each. Longer output (inspect, run) goes to <c>out/</c> and the line points to it.
        /// </summary>
        private static string KeepOnOneLine(Command c, string result)
        {
            result = result ?? "";
            if (!AgentQueue.NeedsOutputFile(result)) return result;

            try
            {
                string file = AgentQueue.WriteOutput(AIBridge.FullFolder, s_Batch.request, c.n, result);
                return AgentQueue.Summary(result) + " — full output: " + AIBridge.Folder.Replace('\\', '/').TrimEnd('/') + "/" + file;
            }
            catch (Exception e)
            {
                WarnOnce(e);
                return AgentQueue.Summary(result);
            }
        }

        private static void CompleteBatch()
        {
            // Not busy any more before status is written, or it would still say commands=running.
            var batch = s_Batch;
            s_Batch = null;
            SessionState.EraseString(BatchKey);
            ConsoleCapture.Drain();
            AIBridge.Flush(true); // status / errors.md current before the agent reads them
            WriteResults(batch, done: true);
            RecordHistory(batch);
            if (!batch.refused) AgentBoardService.Finished(batch.agent, batch.commands.Any(c => c.state == "failed"));
            Changed?.Invoke();
        }

        /// <summary>One line per finished batch in history.jsonl, and clean-up of old answers.</summary>
        private static void RecordHistory(Batch batch)
        {
            var trace = TraceOf(batch, DateTime.UtcNow.Ticks);
            UnityActivity.RequestDone(batch.agent, batch.request, CommandsOf(batch), batch.pickedUpTicks, trace.Answered);
            TraceFile.Request(trace);
            string line = RequestHistory.Line(batch.number, batch.agent, batch.request, batch.writtenTicks, batch.pickedUpTicks,
                trace.Answered, batch.commands.Select(c =>
                    new RequestHistory.Entry(c.text, c.state != "failed", c.startTicks == 0 ? 0 : c.endTicks - c.startTicks)).ToList(),
                RequestTrace.Sum(trace.Waits), RequestTrace.Sum(trace.Work));
            try
            {
                AgentQueue.AppendHistory(AIBridge.FullFolder, line);
                AgentQueue.PruneResults(AIBridge.FullFolder, DateTime.UtcNow);
            }
            catch (Exception e)
            {
                WarnOnce(e);
            }
        }

        private static RequestTrace TraceOf(Batch batch, long now)
        {
            var known = UnityActivity.Until(now);
            var trace = new RequestTrace
            {
                Number = batch.number, Agent = batch.agent, SessionCode = batch.session, File = batch.request,
                Written = batch.writtenTicks, PickedUp = batch.pickedUpTicks, Answered = now,
                PreviousAnswer = batch.previousAnswerTicks, Waits = batch.waits
            };
            foreach (var c in batch.commands)
            {
                var step = new RequestTrace.Step
                {
                    Number = c.n, Text = c.text, Result = c.result, Ok = c.state != "failed",
                    Started = c.startTicks, Returned = c.returnedTicks, Ended = c.endTicks
                };
                if (c.startTicks > 0) step.Parts = RequestTrace.ExplainStep(step, known);
                trace.Steps.Add(step);
            }

            trace.ExplainGaps(known);
            return trace;
        }

        private static string CommandsOf(Batch batch) => AIFormat.Clip(string.Join("; ", batch.commands.Select(c => c.text)), 200);

        // ---------- Files ----------

        private static void Save()
        {
            if (s_Batch != null) SessionState.SetString(BatchKey, JsonUtility.ToJson(s_Batch));
        }

        private static void WriteResults() => WriteResults(s_Batch, done: false);

        private static void WriteResults(Batch batch, bool done)
        {
            if (batch == null) return;
            try
            {
                AIBridge.WriteAtomic(AgentQueue.ResultsPath(AIBridge.FullFolder, batch.legacy, batch.request), FormatResults(batch, done));
                if (done && ReferenceEquals(s_UnwrittenBatch, batch)) s_UnwrittenBatch = null;
            }
            catch (Exception e)
            {
                WarnOnce(e);
                // Progress writes are repeated by the next command; the final answer is not, so keep it for a retry.
                if (done) s_UnwrittenBatch = batch;
            }
        }

        private static void RetryUnwrittenAnswer()
        {
            if (s_UnwrittenBatch != null) WriteResults(s_UnwrittenBatch, done: true);
        }

        private static string FormatResults(Batch batch, bool done)
        {
            var sb = new StringBuilder(256);
            sb.Append("state=").Append(done ? "done" : "running");
            // results.txt is one shared file, so its batch number stays: it tells one answer from the next.
            bool brief = done && !batch.legacy && AIFormat.AllOk;
            if (!brief)
                sb.Append(" batch=").Append(batch.number).Append(" picked_up=").Append(AIFormat.Iso(batch.pickedUpTicks));
            if (!brief && !batch.legacy) sb.Append(" agent=").Append(batch.agent).Append(" request=").Append(batch.request);
            sb.Append('\n');
            if (batch.commands.Count == 0) sb.Append("(no commands — write one per line, e.g. `refresh`)\n");
            foreach (var c in batch.commands)
            {
                sb.Append('#').Append(c.n).Append(' ').Append(c.text).Append(" -> ").Append(c.state);
                if (!string.IsNullOrEmpty(c.result)) sb.Append(": ").Append(c.result);
                sb.Append('\n');
            }

            if (done) sb.Append("status: ").Append(AIFormat.AnswerStatus());
            return sb.ToString();
        }

        private static void WarnOnce(Exception e)
        {
            if (s_WarnedIo) return;
            s_WarnedIo = true;
            Debug.LogWarning($"[UtilityTools] AI Console commands: {e.Message}");
        }
    }
}
#endif

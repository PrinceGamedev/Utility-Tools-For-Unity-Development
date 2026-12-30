#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;

namespace UtilityTools.AIConsole
{
    /// <summary>
    /// What Unity was doing, and when: compiling, reloading scripts, entering or leaving Play Mode, showing a dialog, not
    /// responding. Taken from Unity's own events. It is what a request's waiting time is explained with, and it is kept
    /// across script reloads. While the Editor is idle it only notes the time of each turn.
    /// </summary>
    [InitializeOnLoad]
    internal static class UnityActivity
    {
        internal const string Compile = "compile", Reload = "reload", PlayChange = "play-mode-change", Tests = "tests", Build = "build", Dialog = "dialog", DialogOpened = "dialog-opened", Import = "import",
            Lease = "lease", Request = "other-request", NoTurn = "unity-gave-no-turn", NotRunning = "unity-not-running", Starting = "unity-starting";

        private const string StateKey = "UtilityTools.AIConsole.UnityActivity";
        private const int MaxSpans = 400;
        /// <summary>The main thread is normally back within a fraction of a second, also in the background.</summary>
        private static readonly long NoTurnTicks = TimeSpan.FromSeconds(1).Ticks;
        private static readonly TimeSpan OpeningTakesAtMost = TimeSpan.FromMinutes(10);
        private static readonly long LeaseSeenAgainTicks = TimeSpan.FromSeconds(2).Ticks;

        [Serializable]
        private sealed class State
        {
            public List<Span> done = new List<Span>();
            public List<Span> open = new List<Span>();
            public List<string> compiled = new List<string>();
            public List<LastAnswer> answers = new List<LastAnswer>();
            public long lastTurn;
            public int reloads;
            public long logOffset = -1;
        }

        [Serializable]
        private sealed class LastAnswer
        {
            public string agent;
            public long ticks;
        }

        private static readonly State s_State = Load();
        private static readonly object s_DialogLock = new object();
        private static string s_DialogText;
        private static Span s_Dialog; // written by the watchdog thread while the main thread is blocked

        static UnityActivity()
        {
            if (Application.isBatchMode) return;
            CompilationPipeline.compilationStarted += _ => { s_State.compiled.Clear(); Open(Compile); };
            CompilationPipeline.assemblyCompilationFinished += OnAssemblyCompiled;
            CompilationPipeline.compilationFinished += _ => Close(Compile, "assemblies=" + (s_State.compiled.Count == 0 ? "none" : string.Join(", ", s_State.compiled)));
            AssemblyReloadEvents.beforeAssemblyReload += OnBeforeReload;
            AssemblyReloadEvents.afterAssemblyReload += OnAfterReload;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.update += OnTurn;
        }

        /// <summary>The watchdog thread uses this class; its set-up needs the main thread, so it is done before that thread starts.</summary>
        internal static void EnsureReady() { }

        // ---------- What others report ----------

        /// <summary>Watchdog thread, twice a second: a dialog is open and nothing runs until it is answered.</summary>
        internal static void DialogOpen(DateTime nowUtc, string detail)
        {
            lock (s_DialogLock)
            {
                bool isNew = s_DialogText != detail || s_Dialog == null;
                s_DialogText = detail;
                if (s_Dialog == null) s_Dialog = new Span(Dialog, nowUtc.Ticks, nowUtc.Ticks, detail);
                else if (isNew) s_Dialog.detail += "; then " + detail;
                if (isNew) TraceFile.FromWatchdog(new Span(DialogOpened, nowUtc.Ticks, nowUtc.Ticks, detail));
                s_Dialog.to = nowUtc.Ticks;
            }
        }

        /// <summary>Watchdog thread: the console pressed a button.</summary>
        internal static void DialogAnswered(string button, string by)
        {
            lock (s_DialogLock)
                if (s_Dialog != null) s_Dialog.detail += $" answer={button} by={by}";
        }

        /// <summary>The console itself kept Unity busy until now: that time belongs to the request, not to Unity.</summary>
        internal static void ConsoleWorked() => s_State.lastTurn = DateTime.UtcNow.Ticks;

        internal static void TestsStarted() => Open(Tests);
        internal static void TestsFinished(string result) => Close(Tests, result);
        internal static void BuildStarted() => Open(Build);
        internal static void BuildFinished(string result) => Close(Build, result);

        /// <summary>A request had to be left in the queue because another agent holds the lease.</summary>
        internal static void LeaseBlocks(string request, LeaseInfo lease, long now)
        {
            string detail = $"request={request} held_by={lease.agent} task=\"{lease.task}\"";
            var last = s_State.done.LastOrDefault(s => s.kind == Lease && s.detail == detail);
            if (last != null && now - last.to < LeaseSeenAgainTicks) last.to = now;
            else Add(new Span(Lease, now, now, detail));
        }

        internal static void RequestDone(string agent, string request, string commands, long from, long to)
        {
            Add(new Span(Request, from, to, RequestDetail(agent, request, commands)));
            s_State.answers.RemoveAll(a => a.agent == agent);
            s_State.answers.Add(new LastAnswer { agent = agent, ticks = to });
        }

        internal static string RequestDetail(string agent, string request, string commands) => $"agent={agent} request={request} commands=\"{commands}\"";

        /// <summary>When the agent got its previous answer in this Unity session; 0 when this is its first request.</summary>
        internal static long PreviousAnswer(string agent) => s_State.answers.FirstOrDefault(a => a.agent == agent)?.ticks ?? 0;

        internal static void Imported(string[] files)
        {
            if (Application.isBatchMode || files.Length == 0) return;
            string kinds = string.Join(", ", files.GroupBy(f => Path.GetExtension(f).ToLowerInvariant()).OrderByDescending(g => g.Count())
                .Take(6).Select(g => (g.Key.Length == 0 ? "folder" : g.Key) + " x" + g.Count()));
            string names = string.Join(", ", files.Take(5)) + (files.Length > 5 ? ", ..." : "");
            long now = DateTime.UtcNow.Ticks;
            Finished(new Span(Import, now, now, $"files={files.Length} ({kinds}) names=\"{names}\""));
        }

        /// <summary>Everything known up to now, with what is still going on.</summary>
        internal static List<Span> Until(long now)
        {
            var spans = new List<Span>(s_State.done);
            spans.AddRange(s_State.open.Select(o => new Span(o.kind, o.from, now, "no end reported yet")));
            lock (s_DialogLock)
                if (s_Dialog != null) spans.Add(new Span(Dialog, s_Dialog.from, s_Dialog.to, s_Dialog.detail));
            var process = System.Diagnostics.Process.GetCurrentProcess().StartTime.ToUniversalTime().Ticks;
            spans.Add(new Span(NotRunning, 0, process));
            spans.Add(new Span(Starting, process, FirstTurn));
            return spans;
        }

        private const string FirstTurnKey = "UtilityTools.AIConsole.FirstTurn";
        private static bool s_FirstTurnNoted;
        private static long FirstTurn => long.TryParse(SessionState.GetString(FirstTurnKey, ""), out long ticks) ? ticks : DateTime.UtcNow.Ticks;

        /// <summary>What Unity's own log says it did since the last call.</summary>
        internal static List<string> ReadUnityLog()
        {
            try
            {
                string path = Application.consoleLogPath;
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return new List<string>();
                if (s_State.logOffset < 0)
                {
                    // The package can be added to a Unity that has been open for hours: what it did before is not news.
                    var open = DateTime.Now - System.Diagnostics.Process.GetCurrentProcess().StartTime;
                    s_State.logOffset = open < OpeningTakesAtMost ? 0 : new FileInfo(path).Length;
                }

                return UnityLogReader.Describe(UnityLogReader.ReadNew(path, ref s_State.logOffset));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return new List<string>();
            }
        }

        // ---------- Unity's events ----------

        private static void OnAssemblyCompiled(string path, CompilerMessage[] messages)
        {
            int errors = messages.Count(m => m.type == CompilerMessageType.Error), warnings = messages.Length - errors;
            s_State.compiled.Add(Path.GetFileNameWithoutExtension(path) + (errors > 0 ? $" ({errors} errors)" : "") + (warnings > 0 ? $" ({warnings} warnings)" : ""));
        }

        private static void OnBeforeReload()
        {
            Open(Reload);
            SessionState.SetString(StateKey, JsonUtility.ToJson(s_State));
        }

        private static void OnAfterReload()
        {
            s_State.reloads++;
            Close(Reload, $"number={s_State.reloads} in this Unity session");
            s_State.lastTurn = DateTime.UtcNow.Ticks;
        }

        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingEditMode || change == PlayModeStateChange.ExitingPlayMode) Open(PlayChange);
            else Close(PlayChange, change == PlayModeStateChange.EnteredPlayMode ? "entered Play Mode" : "left Play Mode");
        }

        /// <summary>Also called before the console looks at the queue, so a wait that just ended can be explained.</summary>
        internal static void OnTurn()
        {
            if (Application.isBatchMode) return;
            long now = DateTime.UtcNow.Ticks;
            if (!s_FirstTurnNoted)
            {
                s_FirstTurnNoted = true;
                if (SessionState.GetString(FirstTurnKey, "").Length == 0)
                {
                    SessionState.SetString(FirstTurnKey, now.ToString());
                    s_State.lastTurn = now; // before this Unity was starting
                }
            }

            // Nothing takes a turn during a build, so one that is still open now has ended without Unity saying so.
            if (s_State.open.Count > 0 && s_State.open.Exists(o => o.kind == Build)) Close(Build, "failed or cancelled");

            Span dialog = null;
            if (s_Dialog != null)
                lock (s_DialogLock)
                {
                    dialog = s_Dialog;
                    s_Dialog = null;
                }

            if (dialog != null)
            {
                Finished(dialog);
            }

            if (s_State.lastTurn > 0 && now - s_State.lastTurn >= NoTurnTicks)
            {
                Finished(new Span(NoTurn, s_State.lastTurn, now, WhatHappened(s_State.lastTurn, now) +
                    (UnityEditorInternal.InternalEditorUtility.isApplicationActive ? "Unity in front" : "Unity in the background")));
            }

            s_State.lastTurn = now;
        }

        /// <summary>Hints, not a cause: what Unity reported in that time, or what had ended within half a second before.</summary>
        private static string WhatHappened(long from, long to)
        {
            var own = s_State.done.Where(s => s.kind != NoTurn && s.kind != Lease && s.kind != Request).ToList();
            var during = own.Where(s => s.to > from && s.from < to || s.kind == Import && s.from >= from && s.from <= to).ToList();
            if (during.Count > 0) return "during it: " + string.Join("; ", during.Select(s => s.kind == Import ? Import + " " + s.detail : s.kind).Distinct()) + ", ";
            var before = own.LastOrDefault(s => s.to <= from && from - s.to < TimeSpan.TicksPerSecond / 2);
            return before == null ? "" : "right after: " + before.kind + ", ";
        }

        // ---------- Spans ----------

        private static void Open(string kind)
        {
            s_State.open.RemoveAll(o => o.kind == kind);
            s_State.open.Add(new Span(kind, DateTime.UtcNow.Ticks, 0));
        }

        private static void Close(string kind, string detail)
        {
            var open = s_State.open.FirstOrDefault(o => o.kind == kind);
            if (open == null) return;
            s_State.open.Remove(open);
            Finished(new Span(kind, open.from, DateTime.UtcNow.Ticks, detail));
        }

        private static void Finished(Span span)
        {
            Add(span);
            TraceFile.Unity(span);
        }

        private static void Add(Span span)
        {
            s_State.done.Add(span);
            if (s_State.done.Count > MaxSpans) s_State.done.RemoveRange(0, s_State.done.Count - MaxSpans);
        }

        private static State Load()
        {
            string json = SessionState.GetString(StateKey, "");
            try { return (json.Length > 0 ? JsonUtility.FromJson<State>(json) : null) ?? new State(); }
            catch (ArgumentException) { return new State(); }
        }
    }
}
#endif

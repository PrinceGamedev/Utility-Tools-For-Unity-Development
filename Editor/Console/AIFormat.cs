#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace UtilityTools.AIConsole
{
    /// <summary>
    /// Token-lean text formats for AI consumers: status line, issues digest (Markdown) and one JSON
    /// object per entry. Shared by the bridge files and the window's "Copy for AI".
    /// </summary>
    internal static class AIFormat
    {
        public const int SchemaVersion = 1;
        private const int MaxMessageChars = 2000;
        private const int MaxDigestLineChars = 200;
        // Every compile error must be fixed before anything runs, so errors.md lists them all; this only guards
        // against a pathological flood (a broken shared file can produce thousands).
        internal const int MaxCompileErrorsListed = 200;
        private const int MaxJsonFrames = 8;

        public static string Iso(long ticks) =>
            new DateTime(ticks, DateTimeKind.Utc).ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);

        public static string IsoNow() => Iso(DateTime.UtcNow.Ticks);

        // ---------- status.txt ----------
        public static string Status(bool editorRunning)
        {
            var compile = ConsoleStore.Compile;
            string state =
                !editorRunning ? "closed" :
                compile == ConsoleStore.CompileState.Compiling ? "compiling" :
                compile == ConsoleStore.CompileState.Failed ? "compile-failed" :
                ConsoleStore.ErrorCount > 0 ? "errors" : "ok";

            var sb = new StringBuilder(200);
            sb.Append("state=").Append(state);
            sb.Append(" mode=").Append(Mode());
            sb.Append(" compile=").Append(CompileName(compile));
            if (ConsoleStore.LastCompileTicks > 0) sb.Append(" compiled_at=").Append(Iso(ConsoleStore.LastCompileTicks));
            sb.Append(" compile_errors=").Append(ConsoleStore.CompileErrorCount);
            sb.Append(" errors=").Append(ConsoleStore.ErrorCount);
            sb.Append(" warnings=").Append(ConsoleStore.WarningCount);
            sb.Append(" last_id=").Append(ConsoleStore.LastId);
            if (editorRunning && AICommands.TryGetPendingAsk(out _)) sb.Append(" ask=pending");
            else if (editorRunning && AICommands.Busy) sb.Append(" commands=running");
            if (editorRunning)
            {
                sb.Append(" queue=").Append(AICommands.QueueLength);
                var lease = AICommands.Lease;
                if (AgentLease.IsActive(lease, DateTime.UtcNow)) sb.Append(" lease=").Append(lease.agent).Append(" lease_until=").Append(lease.expires);
                else sb.Append(" lease=free");
                sb.Append(ResourceKeyService.StatusField);
                sb.Append(AgentBoardService.StatusField);
            }
            sb.Append(" unity=").Append(Application.unityVersion);
            sb.Append(" updated=").Append(IsoNow());
            sb.Append('\n');
            if (editorRunning && (ConsoleStore.CompileErrorCount > 0 || ConsoleStore.ErrorCount > 0)) sb.Append(CurrentProblemLines());
            return sb.ToString();
        }

        /// <summary>True when nothing is wrong in Unity, so a command answer can be short.</summary>
        internal static bool AllOk => ConsoleStore.Compile == ConsoleStore.CompileState.Ok && ConsoleStore.CompileErrorCount == 0 &&
                                      ConsoleStore.ErrorCount == 0;

        /// <summary>
        /// The status at the end of a command answer: as in status.txt when something is wrong, otherwise only what an
        /// agent acts on (<c>state=ok mode=edit</c>, and warnings, queue, lease, keys, agents when there are any).
        /// </summary>
        internal static string AnswerStatus()
        {
            if (!AllOk) return Status(editorRunning: true);
            var lease = AICommands.Lease;
            return ShortStatus(Mode(), ConsoleStore.WarningCount, AICommands.QueueLength,
                AgentLease.IsActive(lease, DateTime.UtcNow) ? lease : null,
                ResourceKeyService.StatusField + AgentBoardService.StatusField);
        }

        internal static string ShortStatus(string mode, int warnings, int queue, LeaseInfo lease, string otherAgents)
        {
            var sb = new StringBuilder("state=ok mode=").Append(mode);
            if (warnings > 0) sb.Append(" warnings=").Append(warnings);
            if (queue > 0) sb.Append(" queue=").Append(queue);
            if (lease != null) sb.Append(" lease=").Append(lease.agent).Append(" lease_until=").Append(lease.expires);
            return sb.Append(otherAgents).Append('\n').ToString();
        }

        private static string Mode() => EditorApplication.isPlaying ? (EditorApplication.isPaused ? "paused" : "play") : "edit";

        private static string CompileName(ConsoleStore.CompileState s)
        {
            switch (s)
            {
                case ConsoleStore.CompileState.Compiling: return "compiling";
                case ConsoleStore.CompileState.Failed: return "failed";
                case ConsoleStore.CompileState.Ok: return "ok";
                default: return "unknown";
            }
        }

        // ---------- errors.md ----------
        public static string IssuesDigest(int topGroups, int userFrames)
        {
            var sb = new StringBuilder(2048);
            sb.Append("# AI Console — issues\n");
            sb.Append("updated ").Append(IsoNow())
                .Append(" · mode ").Append(EditorApplication.isPlaying ? "play" : "edit")
                .Append(" · last_id ").Append(ConsoleStore.LastId).Append('\n');

            var compileErrors = ConsoleStore.CompileIssues.Where(e => e.kind == EntryKind.CompileError).ToList();
            if (compileErrors.Count > 0)
            {
                sb.Append("\n## Compile errors (").Append(compileErrors.Count).Append(")\n");
                foreach (var e in compileErrors.Take(MaxCompileErrorsListed))
                    sb.Append("- #").Append(e.id).Append(' ').Append(e.file).Append(':').Append(e.line)
                        .Append(':').Append(e.column).Append(" — ").Append(Clip(CompilerText(e), MaxDigestLineChars)).Append('\n');
                if (compileErrors.Count > MaxCompileErrorsListed)
                    sb.Append("- … ").Append(compileErrors.Count - MaxCompileErrorsListed)
                        .Append(" more: search session.jsonl for \"k\":\"compile-error\"\n");
            }

            AppendGroups(sb, "Errors", g => g.Latest.IsError && !g.Latest.IsCompile, topGroups, userFrames);
            AppendGroups(sb, "Warnings", g => g.Latest.IsWarning && !g.Latest.IsCompile, Math.Max(3, topGroups / 2), 1);

            if (compileErrors.Count == 0 && ConsoleStore.ErrorCount == 0 && ConsoleStore.WarningCount == 0)
                sb.Append("\nNo errors or warnings.\n");
            return sb.ToString();
        }

        private static void AppendGroups(StringBuilder sb, string title, Func<EntryGroup, bool> filter, int top, int userFrames)
        {
            var groups = ConsoleStore.Groups.Values.Where(filter).ToList();
            if (groups.Count == 0) return;

            int total = groups.Sum(g => g.Count);
            sb.Append("\n## ").Append(title).Append(" (").Append(groups.Count).Append(" groups, ")
                .Append(total).Append(" total, newest first)\n");

            foreach (var g in groups.OrderByDescending(g => g.Latest.id).Take(top))
            {
                var e = g.Latest;
                sb.Append("- #").Append(e.id);
                if (g.Count > 1) sb.Append(" ×").Append(g.Count);
                sb.Append(' ').Append(e.KindName);
                if (e.TagCount > 0 || e.system != null) sb.Append(' ').Append(e.TagsText);
                sb.Append(' ').Append(Clip(e.FirstLine, MaxDigestLineChars)).Append('\n');

                AppendFrames(sb, e, userFrames, "  at ");

                var extra = new List<string>();
                if (e.FieldCount > 0) extra.Add("fields: " + FieldsInline(e));
                if (g.Count > 1) extra.Add("first #" + g.FirstId);
                if (!string.IsNullOrEmpty(e.context)) extra.Add("ctx " + e.context);
                if (extra.Count > 0) sb.Append("  ").Append(string.Join(" · ", extra)).Append('\n');
            }

            if (groups.Count > top) sb.Append("- … ").Append(groups.Count - top).Append(" more groups in session.jsonl\n");
        }

        private static void AppendFrames(StringBuilder sb, ConsoleEntry e, int max, string prefix)
        {
            int written = 0;
            foreach (var f in e.Frames)
            {
                if (!f.IsUser) continue;
                sb.Append(prefix).Append(f.File).Append(':').Append(f.Line).Append(' ').Append(f.Method).Append('\n');
                if (++written >= max) return;
            }

            if (written == 0)
            {
                // No frames in your code: show the top engine frame as a hint.
                foreach (var f in e.Frames)
                {
                    if (f.IsSeparator) continue;
                    sb.Append(prefix).Append(f.Method);
                    if (f.File != null) sb.Append(" (").Append(f.File).Append(':').Append(f.Line).Append(')');
                    sb.Append(" [engine]\n");
                    return;
                }
            }
        }

        private static string FieldsInline(ConsoleEntry e)
        {
            var parts = new string[e.FieldCount];
            for (int i = 0; i < parts.Length; i++) parts[i] = e.fieldKeys[i] + "=" + e.fieldValues[i];
            return string.Join(", ", parts);
        }

        /// <summary>Compiler message without the "path(line,col): " prefix (file/line are listed separately).</summary>
        internal static string CompilerText(ConsoleEntry e)
        {
            string m = e.message ?? "";
            int i = m.IndexOf("): ", StringComparison.Ordinal);
            return i > 0 && i < 260 ? m.Substring(i + 3) : m;
        }

        // ---------- Problems under the status line ----------
        internal const int StatusCompileLines = 5;
        internal const int StatusGroupLines = 3;
        private const int ProblemLineChars = 160;

        /// <summary>
        /// A few short lines under the status line when something is wrong, so an agent learns what broke from the file
        /// (or command answer) it reads anyway; errors.md stays the full list. Empty when there is nothing to show.
        /// </summary>
        internal static string ProblemLines(IReadOnlyList<ConsoleEntry> compileErrors, IEnumerable<EntryGroup> errorGroups,
            int maxCompile = StatusCompileLines, int maxGroups = StatusGroupLines)
        {
            var sb = new StringBuilder();
            foreach (var e in compileErrors.Take(maxCompile))
                sb.Append("- ").Append(e.file).Append(':').Append(e.line).Append(':').Append(e.column).Append(' ')
                    .Append(Clip(CompilerText(e), ProblemLineChars)).Append('\n');

            var groups = errorGroups.OrderByDescending(g => g.Latest.id).ToList();
            foreach (var g in groups.Take(maxGroups))
            {
                var e = g.Latest;
                sb.Append("- ").Append(e.KindName);
                if (g.Count > 1) sb.Append(" ×").Append(g.Count);
                sb.Append(' ').Append(Clip(e.FirstLine, ProblemLineChars));
                foreach (var f in e.Frames)
                {
                    if (!f.IsUser || f.File == null) continue;
                    sb.Append(" (").Append(f.File).Append(':').Append(f.Line).Append(')');
                    break;
                }
                sb.Append('\n');
            }

            int moreCompile = Math.Max(0, compileErrors.Count - maxCompile), moreGroups = Math.Max(0, groups.Count - maxGroups);
            if (moreCompile > 0 || moreGroups > 0)
            {
                var more = new List<string>();
                if (moreCompile > 0) more.Add(moreCompile + " more compile error" + (moreCompile == 1 ? "" : "s"));
                if (moreGroups > 0) more.Add(moreGroups + " more error group" + (moreGroups == 1 ? "" : "s"));
                sb.Append("- … ").Append(string.Join(", ", more)).Append(" in errors.md\n");
            }

            return sb.ToString();
        }

        private static string CurrentProblemLines()
        {
            var compileErrors = ConsoleStore.CompileIssues.Where(e => e.kind == EntryKind.CompileError).ToList();
            var groups = ConsoleStore.Groups.Values.Where(g => g.Latest.IsError && !g.Latest.IsCompile);
            return ProblemLines(compileErrors, groups);
        }

        // ---------- Copy for AI ----------
        public static string EntryMarkdown(ConsoleEntry e)
        {
            var sb = new StringBuilder(512);
            var g = ConsoleStore.GroupOf(e);
            sb.Append("#").Append(e.id).Append(' ').Append(e.KindName);
            if (e.TagCount > 0 || e.system != null) sb.Append(' ').Append(e.TagsText);
            if (g != null && g.Count > 1) sb.Append(" ×").Append(g.Count);
            sb.Append(" @ ").Append(Iso(e.ticks)).Append(e.play ? " (play" : " (edit");
            if (e.frame >= 0) sb.Append(", frame ").Append(e.frame);
            if (!string.IsNullOrEmpty(e.scene)) sb.Append(", scene ").Append(e.scene);
            sb.Append(")\n");

            sb.Append(e.IsCompile ? CompilerText(e) : Clip(e.message, MaxMessageChars)).Append('\n');
            if (e.IsCompile) sb.Append("  at ").Append(e.file).Append(':').Append(e.line).Append(':').Append(e.column).Append('\n');
            else AppendFrames(sb, e, 6, "  at ");

            if (e.FieldCount > 0) sb.Append("fields: ").Append(FieldsInline(e)).Append('\n');
            if (!string.IsNullOrEmpty(e.context)) sb.Append("context: ").Append(e.context).Append('\n');
            return sb.ToString();
        }

        // ---------- session.jsonl ----------
        public static string JsonLine(ConsoleEntry e)
        {
            var w = new StringBuilder(256);
            w.Append("{\"id\":").Append(e.id);
            Prop(w, "t", Iso(e.ticks));
            Prop(w, "k", e.KindName);
            if (e.system != null) Prop(w, "sys", e.system);
            if (e.TagCount > 0)
            {
                w.Append(",\"tags\":[");
                for (int i = 0; i < e.tags.Length; i++)
                {
                    if (i > 0) w.Append(',');
                    Str(w, e.tags[i]);
                }

                w.Append(']');
            }
            Prop(w, "msg", e.IsCompile ? CompilerText(e) : Clip(e.message, MaxMessageChars));

            if (e.kind != EntryKind.Marker)
            {
                if (e.fingerprint != null) Prop(w, "fp", e.fingerprint);
                Prop(w, "mode", e.play ? "play" : "edit");
                if (!string.IsNullOrEmpty(e.scene)) Prop(w, "scene", e.scene);
                if (e.frame >= 0) w.Append(",\"frame\":").Append(e.frame);
            }

            if (!string.IsNullOrEmpty(e.context)) Prop(w, "ctx", e.context);

            if (e.FieldCount > 0)
            {
                w.Append(",\"f\":{");
                for (int i = 0; i < e.FieldCount; i++)
                {
                    if (i > 0) w.Append(',');
                    Str(w, e.fieldKeys[i]);
                    w.Append(':');
                    Str(w, e.fieldValues[i]);
                }

                w.Append('}');
            }

            if (e.IsCompile)
            {
                if (e.file != null) Prop(w, "file", e.file);
                w.Append(",\"line\":").Append(e.line).Append(",\"col\":").Append(e.column);
            }
            else if (e.kind != EntryKind.Marker)
            {
                var at = new List<string>();
                int engine = 0;
                foreach (var f in e.Frames)
                {
                    if (f.IsSeparator) { at.Add(f.Method); continue; }
                    if (!f.IsUser) { engine++; continue; }
                    if (at.Count < MaxJsonFrames) at.Add(f.File + ":" + f.Line + " " + f.Method);
                }

                if (at.Count > 0)
                {
                    w.Append(",\"at\":[");
                    for (int i = 0; i < at.Count; i++)
                    {
                        if (i > 0) w.Append(',');
                        Str(w, at[i]);
                    }

                    w.Append(']');
                }

                if (engine > 0) w.Append(",\"engine_frames\":").Append(engine);
            }

            w.Append('}');
            return w.ToString();
        }

        private static void Prop(StringBuilder w, string key, string value)
        {
            w.Append(",\"").Append(key).Append("\":");
            Str(w, value);
        }

        internal static void Str(StringBuilder w, string s)
        {
            if (s == null)
            {
                w.Append("null");
                return;
            }

            w.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': w.Append("\\\""); break;
                    case '\\': w.Append("\\\\"); break;
                    case '\n': w.Append("\\n"); break;
                    case '\r': break;
                    case '\t': w.Append("\\t"); break;
                    default:
                        if (c < 0x20) w.Append("\\u").Append(((int)c).ToString("x4"));
                        else w.Append(c);
                        break;
                }
            }

            w.Append('"');
        }

        internal static string Clip(string s, int max)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= max) return s ?? "";
            return s.Substring(0, max) + "…";
        }

        // ---------- AI-README.md ----------
        public static string Readme(string folder) =>
$@"# AI Console — read me first (schema v{SchemaVersion})
Utility Tools {UtilityToolsInfo.PackageVersion} · AI Console {UtilityToolsInfo.Features.AIConsole} · ULog {UtilityToolsInfo.Features.ULog}
Live data from the Unity Editor. Cheapest first:

1. `{folder}/status.txt` — one line: state (ok|errors|compiling|compile-failed|closed), mode, compile,
   compile_errors, errors, warnings, last_id, updated. Check this before anything else. When something is wrong,
   up to 5 compile errors and the 3 newest error groups follow on short lines (`- Assets/Grid.cs:12:5 error CS0103: …`),
   then `- … N more … in errors.md` if there are more. Every command answer ends with the same status and
   lines, so after `refresh` you see what broke without opening another file. When all is well the answer is short: it
   starts with just `state=done` and ends `status: state=ok mode=edit`, plus warnings, queue, lease, keys, waiting or
   agents only when there are any; the other fields (last_id, compiled_at, …) are in status.txt.
2. `{folder}/errors.md` — the full list: every compile error, then error/warning groups
   (newest first). `#id` = entry id, `×N` = repeats, `at` lines are frames in project code only.
3. `{folder}/session.jsonl` — one JSON object per entry, for details: search for `""id"":812` or read
   lines after a known last_id. Keys: id, t (UTC), k (log|warning|error|exception|assert|
   compile-error|compile-warning|marker), sys (system/channel), tags, msg, fp (same fp = same issue),
   mode, scene, frame, ctx (object path), f (fields), at (project frames), engine_frames, file/line/col.
   `session.prev.jsonl` holds the previous editor session.

Ids are shared with the AI Console window: the user may say ""look at #812"".
`ask=pending` in status: you asked the user something and they have not answered yet.

## Driving the Editor — commands.txt → results.txt (one agent only; with several agents use queue/ below)
Write commands, one per line, to `{folder}/commands.txt`. Unity takes the file (it disappears), runs the
commands in order and rewrites `{folder}/results.txt`: line 1 `state=running|done batch=N picked_up=…`,
then `#k <command> -> queued|running|done|failed: <result>`, and when done a final `status:` line.
Your batch is finished when commands.txt is gone and results.txt starts with `state=done`.

| command | does | result |
|---|---|---|
| `refresh` | imports changed assets, compiles changed scripts | `compiled` / `compile failed: N error(s)` / `imported; no script changes` |
| `compile` | requests a script compile | as refresh |
| `compile all` | clean rebuild of every assembly (slow): all compile warnings are reported again | as refresh |
| `clear` | clears the console like the Clear button (compile errors stay) | `cleared` |
| `play` / `stop` | enters / leaves Play Mode | `mode=play` / `mode=edit`, or why not. Scripts saved while the game runs load after `stop`; `refresh` is refused until then |
| `pause` / `resume` | pauses Play Mode | |
| `wait <s>` | waits (≤ 300 s), e.g. between play and stop | |
| `mark <label>` | adds a marker entry to bracket a test run | `#id` of the marker |
| `show <id>` | opens the AI Console on that entry for the user | |
| `ask <text>` | shows a request card with Done / Can't do it; waits for the user | `user=done note=""…"" logs=#a..#b (…)` |
| `lease take <min> <task>` | reserves the Editor for you (≤ {AgentLease.MaxMinutes} min) | `taken until …`; while another agent holds it, the request waits in line |
| `lease renew <min>` / `release` / `break` / `status` | extend, free, force-free a stuck lease, show it | |
| `scene` / `scene open <path> [force]` | lists open scenes / opens one (`force` discards unsaved changes) | `opened …` |
| `packages resolve` | re-reads Packages/manifest.json, waits for any compile | `resolved; compiled` / `…nothing to compile` |
| `run` / `run <id> [args]` | lists / calls the project's `[UtilityTools.AgentCommand(""id"")]` static methods | the method's return value, plus any warning or error it logged; if it throws, `failed: <error> (Assets/X.cs:12 X.Method)`, and errors.md has all its frames |
| `test editmode\|playmode [filter]` | runs Unity tests; filter = regex on the full test name | `passed=N failed=N … results=tests/….xml failing: …` |
| `reach <button>` | in the running game: waits until a finger on that button would hit it, for 3 s without a break | `… can be tapped`, or `failed: covered by <what lies over it>` |
| `screenshot game\|scene [file.png] [w h]` | saves a PNG; `game` without a size is the Game view at its own resolution with UI, in Edit Mode too; with a size, or `scene`: camera only, no UI | `saved shots/….png` |
| `inspect <path> [component]` | a GameObject's components and serialized fields | summary + `out/` file |
| `status` | nothing; the batch ends with the status line | |
| `times [today\|<N>h\|<N>d\|all] [agent]` | where the time went: by area, command and agent, the slowest, possible loops | the report, also in `time-report.md` |
| `menu <path>` | runs a menu item — only if allowed in Project Settings | |
| `call <Type.Method>` | calls a static method without parameters in the project's own code — only if allowed in Project Settings; prefer `run` | the return value, or `ok` |

Output longer than a line (inspect, run) is written to `{folder}/out/<request>_<n>.txt` and the result names the
file. Screenshots default to `{folder}/shots/`, test results to `{folder}/tests/`.

Wait for a batch (bash):
`f={folder}; printf 'refresh\n' > $f/commands.txt; for i in $(seq 600); do [ ! -e $f/commands.txt ] && grep -q '^state=done' $f/results.txt && break; sleep 0.2; done; cat $f/results.txt`

PowerShell:
`$f='{folder}'; Set-Content $f/commands.txt 'refresh'; for($i=0;$i -lt 600;$i++){{ if(!(Test-Path $f/commands.txt) -and (Get-Content $f/results.txt -TotalCount 1) -like 'state=done*'){{break}}; Start-Sleep -Milliseconds 200 }}; Get-Content $f/results.txt`

## Several agents — queue/ → results/
Agents working at the same time must not share commands.txt. Each agent writes its own request file
`{folder}/queue/<agent>_<anything>.txt` (write `<name>.tmp`, then rename; `.tmp` files are ignored).
The agent id is the text before the first `_`: pick one no other session uses (`ui-4821`), and a random session code
(`s7f3k`) you put on a line `session <code>` in every request. Two sessions using one name would share keys, messages and
a board row; with the code, Unity refuses the second (`refused: the agent name … is in use by another session`), and a
name whose session has been gone 30 minutes is taken over. Unity runs one batch at a time, oldest file first, and writes the
answer to `{folder}/results/<same name>`: same format as results.txt; when something is
wrong, line 1 also has `batch=… picked_up=… agent=… request=…`.
Your batch is finished when your request file is gone and your answer starts with `state=done`. Answers older
than a day are deleted. `{folder}/trace/` has one text file per Unity session: every request with why it waited and what
Unity did meanwhile. Asked why something was slow? Read it there instead of guessing (search your request's name; a cause
is explained at the top of the file). If it can't answer, write the question and the missing data in
`{folder}/trace/missing-data.txt`. `{folder}/history.jsonl` keeps one line per finished batch: when it was
written, picked up and answered, and the seconds each command took.
Wait for your answer (bash, polls 5 times a second):
`f={folder}; r=ui-4821_$(date +%s).txt; mkdir -p $f/queue; printf 'session s7f3k\nrefresh\n' > $f/queue/$r.tmp && mv $f/queue/$r.tmp $f/queue/$r; for i in $(seq 600); do grep -q '^state=done' $f/results/$r 2>/dev/null && break; grep -q '^state=blocked' $f/status.txt && break; sleep 0.2; done; cat $f/results/$r 2>/dev/null; grep -h '^state=b' $f/status.txt`
Several commands in one request file cost one round trip instead of one per command.
While Unity works for others or is reserved, your answer file says `state=waiting place=2 of=3` and why. You keep your
place, first come, first served: don't send the request again, read the same file later. Deleting your file in queue/ leaves the line.

## Agents board — who is working on what
Agents in separate sessions can't see each other's chats; the board shows them to each other.
- Start with `hello <your task>` (`hello fixing the merge animation in Grid.cs`). The answer lists the other active
  agents with their tasks and keys. Send it again when your task changes.
- `{folder}/agents.md` (or the `agents` command): one row per active agent — what it does now (`working: refresh`,
  `in line for the Editor`, `waiting for keys: …`, `idle 3m`), its task, keys, last command and the files it saved in
  Unity — then the latest messages. status shows `agents=N` when more than one is active: read the board before
  claiming or starting a big change.
- `tell <agent> <text>` or `tell all <text>`: they get it with their next command's result (`message from A: …`), and it
  stays on the board. Warn before touching shared code, hand work over, or ask who is changing a file.
- Use a name no other session uses, with a session code (see above). An agent with no command for 30 minutes and no
  keys is shown as gone.
- **Before you stop**, `handover <what is done; what is left>` (`handover menu sounds done; game-over sounds left, see
  AudioManager.cs`). A later session that says `hello` with a similar task, or takes over your name, gets it with your
  saved files and how your last command ended (`ended with 2 compile errors`). `agents.md` lists recent handovers; they
  are kept 7 days.

## Editor lease
Exclusive use for multi-step work (play → test → stop). `lease take <minutes> <task>` (max
{AgentLease.MaxMinutes}); `lease release` when done. While another agent holds it, a batch runs only if every command in it is one of
{AgentLease.FreeCommands()}; any other batch, `lease take` too, stays in line until the lease is released or expires. So send `tell`
or `claim` in a file of its own, not together with a `refresh`. With no lease, every batch runs. Put `lease take` and the
work it is for in one request: both start the moment it is your turn. While others wait, a lease ends {AgentLease.MaxMinutes} minutes after it was taken, renewed or not.
`status.txt` shows `queue=N` and `lease=free` or `lease=<agent> lease_until=<time>`; `{folder}/lease.json` holds
the details. `lease break` frees a stuck lease (logged in the console).

## Logging in new code
`using UtilityTools.Logging;`, stripped from release builds: `static readonly LogChannel Log = new LogChannel(""Spawner"", ""#4FC3F7"");` then `Log.Info(""Spawned"", (""count"", n));`.
Tags are defined once with their colour in the project's static class of `LogTag`s (`public static readonly LogTag UI = new LogTag(""UI"", ""#4FC3F7"");`). Reuse them (`Debug.Log($""{{Tags.UI}} Opened"")` or `Log.Tagged(Tags.UI).Info(""…"")`) and add new tags to that class instead of typing ad-hoc `[Tag]` strings.

## Keys — several agents changing one project
Before changing a scene, a prefab, a part of one, a script or a folder that another agent may also change, take its key;
reading never needs one. `claim <resource> [<resource> …] [for <minutes>] [why <task>]` (default 10 min, max 30):
- Resources: an asset path (`Assets/Scenes/Home.unity`), a folder ending in `/` (`Assets/Scripts/UI/`), a part of a prefab
  or scene (`Assets/UI/Screens.prefab#Main_Canvas/WinScreen`), or a shared one (`@play`, `@compile`, `@settings`). Put a
  path with spaces in double quotes. A file and its parts, and a folder and what is in it, are the same key.
- `granted …`: change it, then `release` (all your keys) or `release <resource>`.
- `waiting: number 2 in line — … held by B (task) until 10:42:05 UTC`: you get the keys by yourself when it is your
  turn (first come, first served; all keys of a claim come together). Send the same claim (or `keys`) every ~10 s to
  see `granted`; an agent quiet for 3 minutes leaves the line.
- `refused: you hold …`: an agent holding keys never waits for more (that is how two agents end up waiting on each
  other forever). `release`, then claim everything the task needs in one go.
- Keys run out: every command you send renews yours, never past 30 minutes after they were given.
- `keys` lists who holds what and who waits; `{folder}/keys.json` holds the same, and status shows `keys=N waiting=N`.
- Unity enforces keys: a save of what another agent holds is refused (your command fails and says by whom); so is
  the user's File › Save. Two agents holding two parts of one prefab may both save it. A save made from an old copy
  (opened before the other agent saved) is merged: your changes in your part and theirs in theirs are both kept, and
  the result says `merged`. It is undone only when it can't be merged safely (you changed their part, both of you
  changed the same object, or your change points at something they removed); best: load, change and save in one command.
- Look before you write: while you hold a file, a save over a change you have not seen (another tool, git, the user)
  is refused. `changes <file>` lists what changed since you last looked (added, removed, moved, changed objects by
  hierarchy path) and marks it seen; then save again.
- Notes for you arrive with your next command's result (`note: …`): a prefab used in a scene you hold was changed (and
  what changed), or a file you hold was changed outside Unity (another program, git).
- A failed compile names whose files broke it: `errors in Grid.cs (held by B); none in files you hold`.
- A scene or prefab the user has unsaved changes in can't be claimed: `ask` the user to save or discard first.

## When Unity stops answering — status.txt says why
A dialog box (`EditorUtility.DisplayDialog`, a package asking to restart, …) stops the whole Editor until someone
answers it, and nobody sees it while Unity is in the background. A watchdog thread notices within about a second:
`state=blocked for=12s dialog=""Warning"" text=""…"" buttons=""Yes|No"" answer=""…""`. Nothing in the queue runs until it is answered.
Tell the user the dialog's text and buttons. Press a button only when they chose it: write its label (`No`) to
`{folder}/dialog.txt`; the outcome is in `{folder}/dialog-result.txt` (`pressed`, `failed: …`, or `refused` when
Project Settings › Utility Tools › AI Console › Let agents answer dialogs is off). An answer written while no
dialog is open is discarded. Reading dialogs works on Windows; elsewhere `state=busy` is reported instead.
A dialog that keeps coming back (`seen=2` or more, counted across sessions in `{folder}/dialogs-seen.txt`): suggest
fixing its cause for good (`fix=""…""` gives the fix for dialogs known to repeat). If the user would rather not, add a
second line `remember` to dialog.txt (`No` then `remember`): from then on Unity gives that answer by itself and logs it.
Remembered while your command ran, it counts only for agents' commands, and in a build only for that kind of build
(development or release). A build the user starts by hand still asks.
Remembered answers are listed, and can be forgotten, in Project Settings › Utility Tools › AI Console.
`state=busy` (no dialog, still for 10 s or more): a long import, build or command; wait.
`state=closed`, or nothing picked up within ~10 s without `blocked`/`busy`: Unity is closed — ask the user to open it.
Commands can be turned off in Project Settings › Utility Tools › AI Console.
";
    }
}
#endif

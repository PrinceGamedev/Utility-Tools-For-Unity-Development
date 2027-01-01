#if UNITY_EDITOR
using System;
using System.Collections.Generic;

namespace UtilityTools.AIConsole
{
    internal enum AgentFileState
    {
        /// <summary>The file does not exist.</summary>
        NoFile,
        /// <summary>The file exists without the managed section.</summary>
        NotInstalled,
        /// <summary>The managed section is there but differs from the current one.</summary>
        Outdated,
        Installed
    }

    /// <summary>
    /// The managed "how to use the AI Console" section written into agent instruction files
    /// (CLAUDE.md, AGENTS.md, …). Pure text logic; file IO lives in <see cref="AgentSetup"/>.
    /// Only the text between the markers is ever replaced or removed.
    /// </summary>
    internal static class AgentBlock
    {
        /// <summary>Bump when the section's wording changes; installed sections then show as outdated.</summary>
        internal const int Version = 15;

        internal const string BeginPrefix = "<!-- utilitytools:ai-console:begin";
        internal const string End = "<!-- utilitytools:ai-console:end -->";

        internal static string Begin =>
            BeginPrefix + " v" + Version + " — managed by Utility Tools (Project Settings › Utility Tools › AI Console); edits inside are replaced -->";

        /// <summary>Where the agent workflow's index is, once it is installed in a project.</summary>
        internal const string WorkflowIndex = ".claude/workflow/README.md";

        /// <summary>Mandatory wherever the workflow is installed: two ways of working side by side contradict each other.</summary>
        private const string OnlyWorkflow = @"
## How we work: only the Utility Tools workflow (mandatory)

Before every job read `.claude/workflow/README.md`, then only what it names for the job. Every session, every agent and every person's computer works this way here:

- Plan, build, design, animate, test and review **only** with its commands (`/ui-setup`, `/mockup`, `/animation-lab`, `/new-feature`, `/review-work`, …) and its `team-…` agents.
- No other skill, plugin or agent for that work, personal ones included, whatever their description says (""always use this skill for …""). Only when the person names one in this job.
- Something it lacks: say so, don't bring a second way of working.
";

        /// <summary>The section, '\n' line endings, markers included. <paramref name="workflow"/>: the agent workflow is installed in this project.</summary>
        internal static string Build(string folder, bool workflow = false)
        {
            string f = string.IsNullOrWhiteSpace(folder) ? "Logs/AIConsole" : folder.Trim().Replace('\\', '/').TrimEnd('/');
            // The verbatim text below takes this file's line endings, which are CRLF in an autocrlf checkout.
            return Normalize(Begin + "\n" +
$@"## Unity Editor console (Utility Tools AI Console)

Unity writes its console and compile state to `{f}/`; read it instead of asking the user for logs.

- `status.txt` — one line (`state=ok|errors|compiling|compile-failed|closed|blocked|busy`, counts, `last_id`, `queue`, `lease`) + short error lines when not ok. Read it first and after C# changes.
- `errors.md` — the full error list with stack frames.
- `session.jsonl` — every entry; search it (`""id"":812`), never read it whole.

Drive the Editor with your own request file, never a shared one: write `{f}/queue/<agent>_<n>.txt` (write `.tmp`, then rename), one command per line. Pick a unique name and session code once (`ui-4821`, `s7f3k`); use both always. The answer is `{f}/results/<same name>`; done when it starts with `state=done`. `state=waiting`: in line; never send it twice.

```
f={f}; r=ui-4821_$(date +%s).txt; mkdir -p $f/queue; printf 'session s7f3k\nrefresh\n' > $f/queue/$r.tmp && mv $f/queue/$r.tmp $f/queue/$r; for i in $(seq 600); do grep -q '^state=done' $f/results/$r 2>/dev/null && break; grep -q '^state=blocked' $f/status.txt && break; sleep 0.2; done; cat $f/results/$r 2>/dev/null; grep -h '^state=b' $f/status.txt
```

Commands: `refresh` (import+compile) · `compile` · `clear` · `play` · `stop` · `wait <s>` · `ask <text>` · `run [<id>]` · `test editmode|playmode` · `screenshot` · `inspect <path>` · `claim` · `release` · `changes <file>` · `help` (all). Several per file save round trips.

- Start with `hello <your task>` (who does what, earlier notes); `{f}/agents.md` shows everyone; `tell <agent|all> <text>` messages them; before you stop, `handover <done; left>`.
- Multi-step work (play → test → stop): `lease take <minutes> <task>` first, in the same request (max 15), `lease release` after.
- Before changing a scene, prefab, prefab part (`file#Path`) or script others may touch: `claim <path> … [for <min>] [why <task>]`; `release` after. `waiting` → repeat the claim every ~10 s. Holding keys, you can't wait for more: release, then claim all at once.
- Debug loop: edit → `refresh` → fix the errors listed under the answer's status.
- Need the user? `ask <instruction>` (Done / Can't in the AI Console).
- `state=blocked`: a Unity dialog stops everything. Tell the user its text and buttons; press one only if they choose it, by writing its label to `{f}/dialog.txt`. `seen=2`+: it keeps returning: suggest the permanent fix (`fix=`), or add a line `remember` to answer it so every time. `busy`: Unity is working; wait. `closed`: ask the user to open Unity.
- Logging, tags, every command: `{f}/AI-README.md`.

## Reading project docs

Read only what the task needs. For an `.md` over ~10 KB, list its headings (`grep -n '^#' <file>`), then read just the matching sections (`sed -n '40,90p' <file>`). A rule that says to read a doc first means the same: its general rules plus the sections for your job (UI rules: text, bars, …). Read it whole only when the doc itself is the task.
" + (workflow ? OnlyWorkflow : "") + End + "\n");
        }

        internal static bool Contains(string text) =>
            text != null && text.IndexOf(BeginPrefix, StringComparison.Ordinal) >= 0;

        /// <summary>State of a file's content (<c>null</c> = file missing) against the wanted section.</summary>
        internal static AgentFileState StateOf(string text, string block)
        {
            if (text == null) return AgentFileState.NoFile;
            if (!TryFind(text, out int start, out int end)) return AgentFileState.NotInstalled;
            string current = Normalize(text.Substring(start, end - start));
            return current == Normalize(block).TrimEnd('\n') ? AgentFileState.Installed : AgentFileState.Outdated;
        }

        /// <summary>
        /// Returns <paramref name="text"/> with the section replaced, or appended when absent.
        /// Keeps the file's line endings and everything outside the markers.
        /// </summary>
        internal static string Merge(string text, string block)
        {
            text = text ?? "";
            string eol = DetectEol(text);
            string body = Normalize(block).TrimEnd('\n').Replace("\n", eol);

            if (TryFind(text, out int start, out int end))
                return text.Substring(0, start) + body + text.Substring(end);

            if (text.Length == 0) return body + eol;
            string trimmed = text.TrimEnd('\r', '\n');
            return trimmed + eol + eol + body + eol;
        }

        /// <summary>Returns <paramref name="text"/> without the section (and the blank line before it).</summary>
        internal static string Remove(string text)
        {
            if (text == null || !TryFind(text, out int start, out int end)) return text;

            // Swallow the line break after the end marker and blank lines before the section.
            if (end < text.Length && text[end] == '\r') end++;
            if (end < text.Length && text[end] == '\n') end++;
            while (start > 0 && (text[start - 1] == '\n' || text[start - 1] == '\r')) start--;

            string before = text.Substring(0, start);
            string after = text.Substring(end);
            if (before.Length == 0) return after.TrimStart('\r', '\n');
            string eol = DetectEol(text);
            return after.Length == 0 ? before + eol : before + eol + eol + after.TrimStart('\r', '\n');
        }

        /// <summary>Span of the section: from the begin marker to just after the end marker.</summary>
        private static bool TryFind(string text, out int start, out int end)
        {
            start = text.IndexOf(BeginPrefix, StringComparison.Ordinal);
            end = -1;
            if (start < 0) return false;
            int e = text.IndexOf(End, start, StringComparison.Ordinal);
            if (e < 0)
            {
                start = -1;
                return false;
            }

            end = e + End.Length;
            return true;
        }

        private static string DetectEol(string text) => text.Contains("\r\n") ? "\r\n" : "\n";

        private static string Normalize(string s) => s.Replace("\r\n", "\n");
    }

    /// <summary>One line of commands.txt: a verb and the rest of the line.</summary>
    internal readonly struct CommandLine
    {
        public readonly string Verb;
        public readonly string Arg;
        public readonly string Text;

        public CommandLine(string verb, string arg, string text)
        {
            Verb = verb;
            Arg = arg;
            Text = text;
        }

        /// <summary>Verbs Unity understands; anything else fails with a hint to send <c>help</c>.</summary>
        internal static readonly string[] Verbs =
            { "refresh", "compile", "clear", "play", "stop", "pause", "resume", "wait", "mark", "show", "ask", "lease", "status", "menu", "help" };

        /// <summary>
        /// The session code from a <c>session &lt;code&gt;</c> line, or null. It tells two sessions that picked the same
        /// agent name apart; the line is not a command.
        /// </summary>
        internal static string SessionOf(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            foreach (string raw in text.Replace("\r\n", "\n").Split('\n'))
                if (IsSessionLine(raw.Trim().Trim('`').Trim(), out string code)) return code;
            return null;
        }

        private static bool IsSessionLine(string line, out string code)
        {
            code = null;
            if (!line.StartsWith("session", StringComparison.OrdinalIgnoreCase) || line.Length < 9) return false;
            char sep = line[7];
            if (sep != ' ' && sep != '=' && sep != '\t') return false;
            code = line.Substring(8).Trim();
            if (code.Length == 0 || code.Length > 64 || code.IndexOf(' ') >= 0) code = null;
            return code != null;
        }

        /// <summary>
        /// Splits commands.txt into commands. Blank lines and lines starting with <c>//</c> are skipped;
        /// a leading <c>/</c> or <c>-</c> and surrounding backticks are tolerated (agents add them).
        /// A <c>session &lt;code&gt;</c> line is read by <see cref="SessionOf"/>, not run.
        /// </summary>
        internal static List<CommandLine> Parse(string text)
        {
            var list = new List<CommandLine>();
            if (string.IsNullOrEmpty(text)) return list;

            foreach (string raw in text.Replace("\r\n", "\n").Split('\n'))
            {
                string line = raw.Trim().Trim('`').Trim();
                if (line.Length == 0 || line.StartsWith("//", StringComparison.Ordinal)) continue;
                if (IsSessionLine(line, out _)) continue;
                if (line[0] == '/' || line[0] == '-') line = line.Substring(1).TrimStart();
                if (line.Length == 0) continue;

                int space = line.IndexOfAny(new[] { ' ', '\t' });
                string verb = (space < 0 ? line : line.Substring(0, space)).ToLowerInvariant();
                string arg = space < 0 ? "" : line.Substring(space + 1).Trim();
                list.Add(new CommandLine(verb, arg, line));
            }

            return list;
        }

        /// <summary>Entry id from "812", "#812" or "id:812"; -1 when there is none.</summary>
        internal static int ParseId(string arg)
        {
            if (string.IsNullOrEmpty(arg)) return -1;
            string s = arg.Trim();
            if (s.StartsWith("id:", StringComparison.OrdinalIgnoreCase)) s = s.Substring(3);
            s = s.TrimStart('#');
            return int.TryParse(s, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int id)
                ? id
                : -1;
        }
    }
}
#endif

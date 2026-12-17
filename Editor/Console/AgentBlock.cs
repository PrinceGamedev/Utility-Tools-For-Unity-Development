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
        internal const int Version = 8;

        internal const string BeginPrefix = "<!-- utilitytools:ai-console:begin";
        internal const string End = "<!-- utilitytools:ai-console:end -->";

        internal static string Begin =>
            BeginPrefix + " v" + Version + " — managed by Utility Tools (Project Settings › Utility Tools › AI Console); edits inside are replaced -->";

        /// <summary>The section, '\n' line endings, markers included.</summary>
        internal static string Build(string folder)
        {
            string f = string.IsNullOrWhiteSpace(folder) ? "Logs/AIConsole" : folder.Trim().Replace('\\', '/').TrimEnd('/');
            // The verbatim text below takes this file's line endings, which are CRLF in an autocrlf checkout.
            return Normalize(Begin + "\n" +
$@"## Unity Editor console (Utility Tools AI Console)

Unity mirrors its console and compile state into `{f}/`. Read these instead of asking the user for logs.

- `status.txt` — one line (`state=ok|errors|compiling|compile-failed|closed|blocked|busy`, counts, `last_id`, `queue`, `lease`). Read it first and after every C# change.
- `errors.md` — only when status shows problems: compile errors, then grouped errors/warnings.
- `session.jsonl` — one JSON entry per line; search it (`""id"":812`), never read it whole. `#812` from the user is an entry id.

Drive the Editor with your own request file, never a shared one: write `{f}/queue/<agent>_<n>.txt` (write `.tmp`, then rename), one command per line. The answer is `{f}/results/<same name>`; it is finished when it starts with `state=done`.

```
f={f}; r=myagent_$(date +%s).txt; printf 'refresh\n' > $f/queue/$r.tmp && mv $f/queue/$r.tmp $f/queue/$r; for i in $(seq 600); do grep -q '^state=done' $f/results/$r 2>/dev/null && break; grep -q '^state=blocked' $f/status.txt && break; sleep 0.2; done; cat $f/results/$r 2>/dev/null; grep -h '^state=b' $f/status.txt
```

Commands: `refresh` (import+compile) · `compile` · `clear` · `play` · `stop` · `pause` · `resume` · `wait <s>` · `mark <label>` · `show <id>` · `ask <text>` · `scene` · `packages` · `run [<id>]` · `test editmode|playmode` · `screenshot` · `inspect <path>` · `claim` · `release` · `keys` · `changes <file>` · `help`. Several commands in one file save round trips.

- Multi-step work (play → test → stop): `lease take <minutes> <task>` first (max 15), `lease release` after. Others' changing commands wait meanwhile.
- Before changing a scene, prefab, prefab part (`file#Path`) or script others may touch: `claim <path> … [for <min>] [why <task>]`; `release` after. `waiting` → repeat the claim every ~10 s. Holding keys, you can't wait for more: release, then claim all at once. Saves of what others hold are refused.
- Debug loop: edit → `refresh` → `errors.md` if not ok → fix.
- Need the user? `ask <short instruction>` shows Done / Can't in the AI Console; wait again for the answer.
- `state=blocked`: a Unity dialog stops everything. Tell the user its text and buttons; press one only if they choose it, by writing its label to `{f}/dialog.txt`. `seen=2` or more: it keeps coming back: suggest the permanent fix (`fix=`); if they'd rather not, add a line `remember` to answer it so every time. `busy`: Unity is working; wait. `closed`: ask the user to open Unity.
- Logging, tags and each command's detail: `{f}/AI-README.md`.
" + End + "\n");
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
        /// Splits commands.txt into commands. Blank lines and lines starting with <c>//</c> are skipped;
        /// a leading <c>/</c> or <c>-</c> and surrounding backticks are tolerated (agents add them).
        /// </summary>
        internal static List<CommandLine> Parse(string text)
        {
            var list = new List<CommandLine>();
            if (string.IsNullOrEmpty(text)) return list;

            foreach (string raw in text.Replace("\r\n", "\n").Split('\n'))
            {
                string line = raw.Trim().Trim('`').Trim();
                if (line.Length == 0 || line.StartsWith("//", StringComparison.Ordinal)) continue;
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

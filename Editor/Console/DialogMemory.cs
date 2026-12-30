#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace UtilityTools.AIConsole
{
    /// <summary>
    /// An answer the user chose to give a dialog every time, instead of fixing what shows it. Saved in the
    /// project settings, so the team shares it. Matches on the dialog's title and the start of its text.
    /// </summary>
    [Serializable]
    internal sealed class DialogRule
    {
        public string title = "";
        public string textStartsWith = "";
        public string button = "";
        /// <summary>Only while an agent's command runs. An answer an agent was told must not decide a build the user makes by hand.</summary>
        public bool agentOnly;
        /// <summary>"development" or "release": only in that kind of build. Empty: always.</summary>
        public string build = "";

        /// <summary>When it is given, in words: " in development builds an agent starts", or "" for always.</summary>
        internal string Scope =>
            !string.IsNullOrEmpty(build) ? $" in {build} builds{(agentOnly ? " an agent starts" : "")}" : agentOnly ? " while an agent's command runs" : "";
    }

    /// <summary>
    /// What the watchdog knows about dialogs across sessions: how often each one came back, remembered
    /// answers, and permanent fixes for dialogs that are known to repeat. Pure logic; IO is in the watchdog.
    /// </summary>
    internal static class DialogMemory
    {
        internal const string SeenFile = "dialogs-seen.txt";
        internal const string RememberWord = "remember";
        private const int RuleTextLength = 120;
        private const int KeyTextLength = 200;

        /// <summary>One line, single spaces, trimmed.</summary>
        internal static string Normalize(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            bool space = false;
            foreach (char c in s)
            {
                if (char.IsWhiteSpace(c))
                {
                    space = sb.Length > 0;
                    continue;
                }

                if (space) sb.Append(' ');
                space = false;
                sb.Append(c);
            }

            return sb.ToString();
        }

        /// <summary>The same dialog has the same key in every session.</summary>
        internal static string Key(string title, string text)
        {
            string t = Normalize(text);
            if (t.Length > KeyTextLength) t = t.Substring(0, KeyTextLength);
            return Normalize(title) + "|" + t;
        }

        internal static DialogRule RuleFor(string title, string text, string button, bool byAgent = false, string build = "")
        {
            string t = Normalize(text);
            if (t.Length > RuleTextLength) t = t.Substring(0, RuleTextLength);
            return new DialogRule { title = Normalize(title), textStartsWith = t, button = NativeDialogs.Label(button), agentOnly = byAgent, build = build ?? "" };
        }

        /// <summary>The first rule for this dialog whose button the dialog has, or null.</summary>
        /// <param name="byAgent">An agent's command is running, so the dialog is its own.</param>
        /// <param name="build">The kind of build that runs, or "".</param>
        internal static DialogRule Match(IEnumerable<DialogRule> rules, string title, string text, IReadOnlyList<string> buttons, bool byAgent = false, string build = "")
        {
            if (rules == null) return null;
            string t = Normalize(text), n = Normalize(title);
            foreach (var rule in rules)
            {
                if (rule == null || string.IsNullOrEmpty(rule.button)) continue;
                if (rule.agentOnly && !byAgent) continue;
                if (!string.IsNullOrEmpty(rule.build) && !string.Equals(rule.build, build, StringComparison.OrdinalIgnoreCase)) continue;
                if (!string.Equals(Normalize(rule.title), n, StringComparison.OrdinalIgnoreCase)) continue;
                if (!t.StartsWith(Normalize(rule.textStartsWith), StringComparison.OrdinalIgnoreCase)) continue;
                if (NativeDialogs.FindButton(buttons, rule.button) < 0) continue;
                return rule;
            }

            return null;
        }

        internal static bool SameDialog(DialogRule a, DialogRule b) =>
            string.Equals(Normalize(a.title), Normalize(b.title), StringComparison.OrdinalIgnoreCase) &&
            string.Equals(Normalize(a.textStartsWith), Normalize(b.textStartsWith), StringComparison.OrdinalIgnoreCase) &&
            a.agentOnly == b.agentOnly && string.Equals(a.build ?? "", b.build ?? "", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// dialog.txt: the button's label on the first line; a line "remember" asks to give that answer every
        /// time from now on.
        /// </summary>
        internal static void ParseAnswer(string content, out string label, out bool remember)
        {
            label = "";
            remember = false;
            if (string.IsNullOrEmpty(content)) return;
            var lines = content.Replace("\r", "").Split('\n');
            bool first = true;
            foreach (var raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                if (first)
                {
                    label = line;
                    first = false;
                }
                else if (string.Equals(line, RememberWord, StringComparison.OrdinalIgnoreCase))
                {
                    remember = true;
                }
            }
        }

        // ---------- Dialogs that come back, and how to stop them ----------

        private static readonly (string textContains, string fix)[] s_KnownFixes =
        {
            ("native platform backends for the new input system are not enabled",
             "Unity asks this at every start: the Input System package is installed but Player Settings › Active Input Handling is the old Input Manager. " +
             "Fix for good: set Active Input Handling to Both (or Input System Package), or remove the Input System package if the game does not use it."),
        };

        /// <summary>A permanent fix for a dialog known to repeat, or null.</summary>
        internal static string KnownFix(string text)
        {
            string t = Normalize(text);
            foreach (var known in s_KnownFixes)
                if (t.IndexOf(known.textContains, StringComparison.OrdinalIgnoreCase) >= 0) return known.fix;
            return null;
        }

        // ---------- dialogs-seen.txt: "<count>\t<key>" per line ----------

        internal static Dictionary<string, int> ParseSeen(string content)
        {
            var seen = new Dictionary<string, int>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(content)) return seen;
            foreach (var raw in content.Replace("\r", "").Split('\n'))
            {
                int tab = raw.IndexOf('\t');
                if (tab <= 0) continue;
                if (!int.TryParse(raw.Substring(0, tab), NumberStyles.Integer, CultureInfo.InvariantCulture, out int count)) continue;
                seen[raw.Substring(tab + 1)] = count;
            }

            return seen;
        }

        internal static string FormatSeen(Dictionary<string, int> seen)
        {
            var sb = new StringBuilder();
            foreach (var pair in seen)
                sb.Append(pair.Value.ToString(CultureInfo.InvariantCulture)).Append('\t').Append(pair.Key).Append('\n');
            return sb.ToString();
        }
    }
}
#endif

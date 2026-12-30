#if UNITY_EDITOR
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using UnityEditor;

namespace UtilityTools.AIConsole
{
    /// <summary>
    /// Notices when the Editor's main thread stops ticking and says why in status.txt, so agents stop waiting
    /// in silence. A dialog box blocks the main thread until someone answers it, and nobody sees it while Unity
    /// is in the background; the watchdog reports its title, text and buttons (<c>state=blocked</c>), how often
    /// it came back, and a permanent fix when one is known. Without a dialog the Editor is busy (<c>state=busy</c>).
    /// A dialog the user chose to answer the same way every time is answered at once (a remembered answer).
    /// When allowed in Project Settings, an agent answers a dialog by writing a button's label to dialog.txt.
    /// Runs on its own thread because nothing on the main thread runs while it is blocked.
    /// </summary>
    [InitializeOnLoad]
    internal static class EditorWatchdog
    {
        /// <summary>A dialog is reported once the main thread has been still this long.</summary>
        internal const double DialogAfterSeconds = 1;
        /// <summary>Without a dialog, the Editor counts as busy only after this long (it ticks rarely when idle in the background).</summary>
        internal const double BusyAfterSeconds = 10;
        internal const string AnswerFile = "dialog.txt";
        internal const string AnswerResultFile = "dialog-result.txt";
        internal const string RulesLocation = "Project Settings › Utility Tools › AI Console › Remembered dialog answers";

        private const int CheckIntervalMs = 500;
        private const double RewriteEverySeconds = 2;
        private const int MaxTextLength = 400;

        private static long s_LastTickUtcTicks;
        private static volatile bool s_Stop;
        private static volatile string s_FullFolder; // null while the AI files are off
        private static volatile string s_Folder;
        private static volatile bool s_AllowAnswers;
        private static volatile DialogRule[] s_Rules = new DialogRule[0]; // a copy; the settings object is main-thread only
        private static volatile bool s_StatusOverwritten;
        private static volatile string s_Build = "";

        /// <summary>Set by <see cref="AICommands"/> around each call into Unity: a dialog that opens inside one was caused by an agent.</summary>
        internal static volatile bool AgentWorks;

        /// <summary>A build begins; before the project's own build steps, which may ask something.</summary>
        internal static void BuildStarts(bool development) => s_Build = development ? "development" : "release";
        private static readonly int s_ProcessId;
        private static double s_NextSettingsRead;

        // Handed from the watchdog thread to the main thread, which owns the settings and the console.
        private static readonly ConcurrentQueue<DialogRule> s_RulesToSave = new ConcurrentQueue<DialogRule>();
        private static readonly ConcurrentQueue<string> s_ToLog = new ConcurrentQueue<string>();

        // Watchdog thread only.
        private static DateTime s_LastWriteUtc;
        private static string s_LastKind;
        private static IntPtr s_LastDialog;
        private static int s_Seen;
        private static IntPtr s_AutoAnswered;

        static EditorWatchdog()
        {
            if (UnityEngine.Application.isBatchMode) return; // dialogs answer themselves in batch mode

            s_ProcessId = Process.GetCurrentProcess().Id;
            Interlocked.Exchange(ref s_LastTickUtcTicks, DateTime.UtcNow.Ticks);
            ReadSettings();

            UnityActivity.EnsureReady();
            EditorApplication.update += OnUpdate;
            AssemblyReloadEvents.beforeAssemblyReload += Stop; // the next domain starts its own thread
            EditorApplication.quitting += Stop;
            new Thread(Run) { IsBackground = true, Name = "UtilityTools AI Console watchdog" }.Start();
        }

        // ---------- Main thread ----------

        private static void OnUpdate()
        {
            Interlocked.Exchange(ref s_LastTickUtcTicks, DateTime.UtcNow.Ticks);

            if (s_StatusOverwritten)
            {
                s_StatusOverwritten = false;
                AIBridge.Flush(true); // put the real status back
            }

            while (s_ToLog.TryDequeue(out string message)) UnityEngine.Debug.Log("[AI Console] " + message);
            SaveNewRules();

            if (s_Build.Length > 0 && !BuildPipeline.isBuildingPlayer) s_Build = ""; // also after a build that failed
            double now = EditorApplication.timeSinceStartup;
            if (now < s_NextSettingsRead) return;
            s_NextSettingsRead = now + 1;
            ReadSettings();
            DiscardStaleAnswer();
        }

        private static void ReadSettings()
        {
            var settings = ConsoleProjectSettings.instance;
            s_FullFolder = AIBridge.Enabled ? AIBridge.FullFolder : null;
            s_Folder = AIBridge.Folder;
            s_AllowAnswers = settings.aiAllowDialogAnswers;
            s_Rules = settings.dialogRules
                .Where(r => r != null)
                .Select(r => new DialogRule { title = r.title, textStartsWith = r.textStartsWith, button = r.button, agentOnly = r.agentOnly, build = r.build })
                .ToArray();
        }

        private static void SaveNewRules()
        {
            if (s_RulesToSave.IsEmpty) return;
            var settings = ConsoleProjectSettings.instance;
            while (s_RulesToSave.TryDequeue(out var rule))
            {
                settings.dialogRules.RemoveAll(r => r != null && DialogMemory.SameDialog(r, rule));
                settings.dialogRules.Add(rule);
            }

            settings.SaveAndNotify();
            ReadSettings();
        }

        /// <summary>
        /// An answer is only for the dialog that was open when it was written. While the main thread ticks no
        /// dialog is open, so an answer left behind is removed before it can press a later dialog's button.
        /// </summary>
        private static void DiscardStaleAnswer()
        {
            string folder = s_FullFolder;
            if (folder == null) return;
            string path = Path.Combine(folder, AnswerFile);
            if (!File.Exists(path)) return;
            try
            {
                File.Delete(path);
                AIBridge.WriteAtomic(Path.Combine(folder, AnswerResultFile), "ignored: no dialog was open\n");
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private static void Stop() => s_Stop = true;

        // ---------- Watchdog thread ----------

        private static void Run()
        {
            while (!s_Stop)
            {
                Thread.Sleep(CheckIntervalMs);
                try
                {
                    Check();
                }
                catch (Exception)
                {
                    // Never let the watchdog take the Editor down; the next check tries again.
                }
            }
        }

        private static void Check()
        {
            string folder = s_FullFolder;
            if (folder == null || s_Stop) return;

            var lastTick = new DateTime(Interlocked.Read(ref s_LastTickUtcTicks), DateTimeKind.Utc);
            var now = DateTime.UtcNow;
            double still = (now - lastTick).TotalSeconds;
            if (still < DialogAfterSeconds) return;

            OpenDialog dialog = NativeDialogs.FindOpen(s_ProcessId);
            if (IsProgress(dialog))
            {
                // Unity's own progress window ("Hold on…", "Compiling Scripts"): it closes by itself.
                // That is busy, not blocked: nobody has to answer it, and agents should keep waiting.
                WriteIfChanged(folder, "progress:" + dialog.Title, FormatBusy(still, now, dialog.Title + ": " + dialog.Text), now);
                return;
            }

            if (dialog == null && still < BusyAfterSeconds) return;

            string fix = null;
            if (dialog != null)
            {
                UnityActivity.DialogOpen(now, $"title={Quote(dialog.Title)} text={Quote(dialog.Text)} buttons={Quote(string.Join("|", dialog.Buttons))}");
                NoteSeen(folder, dialog);
                if (TryRememberedAnswer(folder, dialog)) return;
                if (TryAnswer(folder, dialog)) return;
                fix = DialogMemory.KnownFix(dialog.Text);
            }

            string kind = dialog == null ? "busy" : "blocked:" + dialog.Title + "|" + dialog.Text;
            string line = dialog == null
                ? FormatBusy(still, now)
                : FormatBlocked(dialog.Title, dialog.Text, dialog.Buttons, still, s_AllowAnswers, s_Folder, now, s_Seen, fix, AgentWorks ? s_Build : "");
            WriteIfChanged(folder, kind, line, now);
        }

        /// <summary>
        /// Unity is working, not asking. A window without buttons can't be a question, and one with a progress bar isn't
        /// one either: "Compiling Scripts" has a Cancel button.
        /// </summary>
        internal static bool IsProgress(OpenDialog dialog) => dialog != null && (dialog.HasProgressBar || dialog.Buttons.Count == 0);

        private static void WriteIfChanged(string folder, string kind, string line, DateTime now)
        {
            if (kind == s_LastKind && (now - s_LastWriteUtc).TotalSeconds < RewriteEverySeconds) return;
            AIBridge.WriteAtomic(Path.Combine(folder, "status.txt"), line + "\n");
            s_LastKind = kind;
            s_LastWriteUtc = now;
            s_StatusOverwritten = true; // set after writing: the main thread then always restores after us
        }

        /// <summary>Counts each opening of a dialog once, across sessions, in dialogs-seen.txt.</summary>
        private static void NoteSeen(string folder, OpenDialog dialog)
        {
            if (dialog.Handle == s_LastDialog) return;
            s_LastDialog = dialog.Handle;

            string path = Path.Combine(folder, DialogMemory.SeenFile);
            var seen = DialogMemory.ParseSeen(File.Exists(path) ? File.ReadAllText(path) : "");
            string key = DialogMemory.Key(dialog.Title, dialog.Text);
            seen.TryGetValue(key, out int count);
            seen[key] = s_Seen = count + 1;
            AIBridge.WriteAtomic(path, DialogMemory.FormatSeen(seen));
        }

        /// <summary>Gives the answer the user chose to give this dialog every time. Tried once per opening.</summary>
        private static bool TryRememberedAnswer(string folder, OpenDialog dialog)
        {
            if (dialog.Handle == s_AutoAnswered) return false;
            var rule = DialogMemory.Match(s_Rules, dialog.Title, dialog.Text, dialog.Buttons, AgentWorks, s_Build);
            if (rule == null) return false;

            s_AutoAnswered = dialog.Handle;
            if (!NativeDialogs.Press(dialog, rule.button)) return false;

            UnityActivity.DialogAnswered(Quote(rule.button), "remembered-answer");
            string message = $"Answered the dialog {Quote(dialog.Title)} with {Quote(rule.button)} (a remembered answer{rule.Scope}; " +
                             $"seen {s_Seen} times; forget it in {RulesLocation}).";
            AIBridge.WriteAtomic(Path.Combine(folder, AnswerResultFile), "auto-" + message + "\n");
            s_ToLog.Enqueue(message);
            return true;
        }

        /// <summary>Presses the button an agent asked for in dialog.txt. True when a button was pressed.</summary>
        private static bool TryAnswer(string folder, OpenDialog dialog)
        {
            string path = Path.Combine(folder, AnswerFile);
            if (!File.Exists(path)) return false;

            string content;
            try
            {
                content = File.ReadAllText(path);
                File.Delete(path);
            }
            catch (IOException)
            {
                return false; // still being written; next check
            }

            DialogMemory.ParseAnswer(content, out string label, out bool remember);
            string result = Answer(dialog, label, s_AllowAnswers, NativeDialogs.Press);
            bool pressed = result.StartsWith("pressed", StringComparison.Ordinal);
            if (pressed) UnityActivity.DialogAnswered(Quote(NativeDialogs.Label(label)), "agent");
            if (pressed && remember)
            {
                var rule = DialogMemory.RuleFor(dialog.Title, dialog.Text, label, AgentWorks, s_Build);
                s_RulesToSave.Enqueue(rule);
                result += $"; remembered: this dialog is answered {Quote(rule.button)}{rule.Scope} from now on ({RulesLocation})";
            }

            AIBridge.WriteAtomic(Path.Combine(folder, AnswerResultFile), result + "\n");
            return pressed;
        }

        /// <summary>The line for dialog-result.txt; presses the button through <paramref name="press"/> when allowed.</summary>
        internal static string Answer(OpenDialog dialog, string answer, bool allowed, Func<OpenDialog, string, bool> press)
        {
            string name = Quote(dialog.Title);
            if (!allowed)
                return $"refused: answering dialogs is off (Project Settings › Utility Tools › AI Console › Let agents answer dialogs); ask the user to click it. dialog={name}";
            if (NativeDialogs.FindButton(dialog.Buttons, answer) < 0)
                return $"failed: no button {Quote(answer)} in dialog={name}; buttons={Quote(string.Join("|", dialog.Buttons))}";
            return press(dialog, answer)
                ? $"pressed {Quote(NativeDialogs.Label(answer))} in dialog={name}"
                : $"failed: could not press {Quote(answer)} in dialog={name}";
        }

        // ---------- Status lines (pure, tested) ----------

        internal static string FormatBlocked(string title, string text, IReadOnlyList<string> buttons, double seconds,
                                             bool allowAnswers, string folder, DateTime nowUtc, int seen = 1, string fix = null, string agentBuild = "")
        {
            string how = buttons.Count == 0
                ? "ask the user to answer it in Unity"
                : allowAnswers
                    ? $"tell the user; to press a button they chose, write its label to {folder}/{AnswerFile}"
                    : "tell the user and ask them to click it in Unity";
            if (agentBuild.Length > 0 && allowAnswers && buttons.Count > 0)
                how += $"; in the same question ask if you may always give this answer in {agentBuild} builds you start (yes: a second line 'remember'; the user's own builds still ask)";
            else if (seen >= 2)
                how += allowAnswers
                    ? "; it keeps coming back: suggest the fix, or if they would rather not, remember their answer (a second line 'remember')"
                    : "; it keeps coming back: suggest the fix, or a remembered answer in Project Settings";

            var line = new StringBuilder();
            line.Append($"state=blocked for={Seconds(seconds)} seen={seen.ToString(CultureInfo.InvariantCulture)} ");
            line.Append($"dialog={Quote(title)} text={Quote(text)} buttons={Quote(string.Join("|", buttons))} ");
            if (!string.IsNullOrEmpty(fix)) line.Append($"fix={Quote(fix)} ");
            line.Append($"answer={Quote(how)} updated={Stamp(nowUtc)}");
            return line.ToString();
        }

        internal static string FormatBusy(double seconds, DateTime nowUtc, string progress = null) =>
            progress == null
                ? $"state=busy for={Seconds(seconds)} note={Quote("Unity is not responding: a long import, build or command; no dialog is open")} updated={Stamp(nowUtc)}"
                : $"state=busy for={Seconds(seconds)} progress={Quote(progress)} note={Quote("Unity is working; this closes by itself — keep waiting")} updated={Stamp(nowUtc)}";

        private static string Seconds(double seconds) => ((int)Math.Floor(seconds)).ToString(CultureInfo.InvariantCulture) + "s";

        private static string Stamp(DateTime utc) => utc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);

        /// <summary>One line, double quotes inside become single, long text is cut.</summary>
        internal static string Quote(string value)
        {
            string s = DialogMemory.Normalize((value ?? "").Replace('"', '\''));
            if (s.Length > MaxTextLength) s = s.Substring(0, MaxTextLength - 1) + "…";
            return "\"" + s + "\"";
        }
    }
}
#endif

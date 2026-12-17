#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using UnityEditor;

namespace UtilityTools.AIConsole
{
    /// <summary>
    /// Notices when the Editor's main thread stops ticking and says why in status.txt, so agents stop waiting
    /// in silence. A dialog box blocks the main thread until someone answers it, and nobody sees it while Unity
    /// is in the background; the watchdog reports its title, text and buttons (<c>state=blocked</c>). Without a
    /// dialog the Editor is busy with a long import, build or command (<c>state=busy</c>).
    /// When allowed in Project Settings, an agent answers the dialog by writing a button's label to dialog.txt.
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

        private const int CheckIntervalMs = 500;
        private const double RewriteEverySeconds = 2;
        private const int MaxTextLength = 400;

        private static long s_LastTickUtcTicks;
        private static volatile bool s_Stop;
        private static volatile string s_FullFolder; // null while the AI files are off
        private static volatile string s_Folder;
        private static volatile bool s_AllowAnswers;
        private static volatile bool s_StatusOverwritten;
        private static readonly int s_ProcessId;
        private static double s_NextSettingsRead;

        // Watchdog thread only.
        private static DateTime s_LastWriteUtc;
        private static string s_LastKind;

        static EditorWatchdog()
        {
            if (UnityEngine.Application.isBatchMode) return; // dialogs answer themselves in batch mode

            s_ProcessId = Process.GetCurrentProcess().Id;
            Interlocked.Exchange(ref s_LastTickUtcTicks, DateTime.UtcNow.Ticks);
            ReadSettings();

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

            double now = EditorApplication.timeSinceStartup;
            if (now < s_NextSettingsRead) return;
            s_NextSettingsRead = now + 1;
            ReadSettings();
            DiscardStaleAnswer();
        }

        private static void ReadSettings()
        {
            s_FullFolder = AIBridge.Enabled ? AIBridge.FullFolder : null;
            s_Folder = AIBridge.Folder;
            s_AllowAnswers = ConsoleProjectSettings.instance.aiAllowDialogAnswers;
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
            if (dialog == null && still < BusyAfterSeconds) return;

            if (dialog != null && TryAnswer(folder, dialog)) return;

            string kind = dialog == null ? "busy" : "blocked:" + dialog.Title + "|" + dialog.Text;
            if (kind == s_LastKind && (now - s_LastWriteUtc).TotalSeconds < RewriteEverySeconds) return;

            string line = dialog == null
                ? FormatBusy(still, now)
                : FormatBlocked(dialog.Title, dialog.Text, dialog.Buttons, still, s_AllowAnswers, s_Folder, now);
            AIBridge.WriteAtomic(Path.Combine(folder, "status.txt"), line + "\n");
            s_LastKind = kind;
            s_LastWriteUtc = now;
            s_StatusOverwritten = true; // set after writing: the main thread then always restores after us
        }

        /// <summary>Presses the button an agent asked for in dialog.txt. True when a button was pressed.</summary>
        private static bool TryAnswer(string folder, OpenDialog dialog)
        {
            string path = Path.Combine(folder, AnswerFile);
            if (!File.Exists(path)) return false;

            string answer;
            try
            {
                answer = File.ReadAllText(path).Trim();
                File.Delete(path);
            }
            catch (IOException)
            {
                return false; // still being written; next check
            }

            string result = Answer(dialog, answer, s_AllowAnswers, NativeDialogs.Press);
            AIBridge.WriteAtomic(Path.Combine(folder, AnswerResultFile), result + "\n");
            return result.StartsWith("pressed", StringComparison.Ordinal);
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
                                             bool allowAnswers, string folder, DateTime nowUtc)
        {
            string how = buttons.Count == 0
                ? "ask the user to answer it in Unity"
                : allowAnswers
                    ? $"tell the user; to press a button they chose, write its label to {folder}/{AnswerFile}"
                    : "tell the user and ask them to click it in Unity";
            return $"state=blocked for={Seconds(seconds)} dialog={Quote(title)} text={Quote(text)} " +
                   $"buttons={Quote(string.Join("|", buttons))} answer={Quote(how)} updated={Stamp(nowUtc)}";
        }

        internal static string FormatBusy(double seconds, DateTime nowUtc) =>
            $"state=busy for={Seconds(seconds)} note={Quote("Unity is not responding: a long import, build or command; no dialog is open")} updated={Stamp(nowUtc)}";

        private static string Seconds(double seconds) => ((int)Math.Floor(seconds)).ToString(CultureInfo.InvariantCulture) + "s";

        private static string Stamp(DateTime utc) => utc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);

        /// <summary>One line, double quotes inside become single, long text is cut.</summary>
        internal static string Quote(string value)
        {
            var sb = new StringBuilder(value ?? "");
            sb.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ').Replace('"', '\'');
            string s = sb.ToString().Trim();
            while (s.Contains("  ")) s = s.Replace("  ", " ");
            if (s.Length > MaxTextLength) s = s.Substring(0, MaxTextLength - 1) + "…";
            return "\"" + s + "\"";
        }
    }
}
#endif

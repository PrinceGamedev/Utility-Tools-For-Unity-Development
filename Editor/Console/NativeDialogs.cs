#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace UtilityTools.AIConsole
{
    /// <summary>A dialog box the Editor has open, such as one from <c>EditorUtility.DisplayDialog</c>.</summary>
    internal sealed class OpenDialog
    {
        public string Title = "";
        public string Text = "";
        public readonly List<string> Buttons = new List<string>();
        /// <summary>It shows a progress bar: Unity is working, and a button on it (Cancel) stops that work instead of answering a question.</summary>
        public bool HasProgressBar;
        /// <summary>The window; a new handle means the dialog was opened again.</summary>
        internal IntPtr Handle;
        internal readonly List<IntPtr> ButtonHandles = new List<IntPtr>();
    }

    /// <summary>
    /// Reads and answers the Editor's own dialog boxes. A dialog blocks the main thread, so this is called from
    /// <see cref="EditorWatchdog"/>'s thread and uses no Unity API. Windows only: elsewhere nothing is found.
    /// </summary>
    internal static class NativeDialogs
    {
        /// <summary>A button's label as people say it: "&amp;Yes" → "Yes", "Don&amp;&amp;t" → "Don&amp;t".</summary>
        internal static string Label(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            return raw.Replace("&&", "\u0001").Replace("&", "").Replace("\u0001", "&").Trim();
        }

        /// <summary>Index of the button whose label matches <paramref name="answer"/> (case and '&amp;' ignored), or -1.</summary>
        internal static int FindButton(IReadOnlyList<string> buttons, string answer)
        {
            string wanted = Label(answer);
            if (wanted.Length == 0) return -1;
            for (int i = 0; i < buttons.Count; i++)
                if (string.Equals(Label(buttons[i]), wanted, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }

#if UNITY_EDITOR_WIN
        internal static bool Supported => true;

        private const uint WM_GETTEXT = 0x000D;
        private const uint BM_CLICK = 0x00F5;
        private const uint SMTO_ABORTIFHUNG = 0x0002;
        private const int GWL_STYLE = -16;
        private const int BS_TYPEMASK = 0x0F;
        private const int BS_PUSHBUTTON = 0x00;
        private const int BS_DEFPUSHBUTTON = 0x01;
        private const int TextTimeoutMs = 200;
        private const string ProgressBarClass = "msctls_progress32"; // the Windows control in every Unity progress window

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, EnumWindowsProc callback, IntPtr lParam);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hWnd, int index);
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd, StringBuilder name, int max);
        // Reads a window's title without sending it a message, so it never waits on a busy thread.
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int InternalGetWindowText(IntPtr hWnd, StringBuilder text, int max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wParam, StringBuilder lParam,
                                                        uint flags, uint timeoutMs, out IntPtr result);

        // Callbacks are static (not closures) and only this class's single caller thread uses the lists.
        private static readonly object s_Lock = new object();
        private static readonly List<IntPtr> s_Found = new List<IntPtr>();
        private static uint s_ProcessId;
        private static readonly EnumWindowsProc s_TopLevel = OnTopLevel;
        private static readonly EnumWindowsProc s_Child = OnChild;

        /// <summary>The visible dialog boxes owned by <paramref name="processId"/>, topmost first.</summary>
        internal static List<OpenDialog> FindAll(int processId)
        {
            var dialogs = new List<OpenDialog>();
            lock (s_Lock)
            {
                s_Found.Clear();
                s_ProcessId = (uint)processId;
                EnumWindows(s_TopLevel, IntPtr.Zero);
                var windows = new List<IntPtr>(s_Found);
                foreach (var window in windows) dialogs.Add(Read(window));
            }

            return dialogs;
        }

        internal static OpenDialog FindOpen(int processId)
        {
            var all = FindAll(processId);
            return all.Count > 0 ? all[0] : null;
        }

        /// <summary>Presses the button labelled <paramref name="answer"/>. False when the dialog has no such button.</summary>
        internal static bool Press(OpenDialog dialog, string answer)
        {
            int index = FindButton(dialog.Buttons, answer);
            if (index < 0) return false;
            return PostMessage(dialog.ButtonHandles[index], BM_CLICK, IntPtr.Zero, IntPtr.Zero);
        }

        private static bool OnTopLevel(IntPtr hWnd, IntPtr lParam)
        {
            GetWindowThreadProcessId(hWnd, out uint owner);
            if (owner == s_ProcessId && IsWindowVisible(hWnd) && ClassOf(hWnd) == "#32770") s_Found.Add(hWnd);
            return true;
        }

        private static bool OnChild(IntPtr hWnd, IntPtr lParam)
        {
            s_Found.Add(hWnd);
            return true;
        }

        private static OpenDialog Read(IntPtr window)
        {
            var dialog = new OpenDialog { Title = TitleOf(window), Handle = window };
            s_Found.Clear();
            EnumChildWindows(window, s_Child, IntPtr.Zero);

            var text = new StringBuilder();
            foreach (var child in s_Found)
            {
                if (!IsWindowVisible(child)) continue;
                string cls = ClassOf(child);
                if (cls == "Button")
                {
                    int type = GetWindowLong(child, GWL_STYLE) & BS_TYPEMASK;
                    if (type != BS_PUSHBUTTON && type != BS_DEFPUSHBUTTON) continue; // a "don't ask again" box is not an answer
                    dialog.Buttons.Add(Label(TextOf(child)));
                    dialog.ButtonHandles.Add(child);
                }
                else if (cls == ProgressBarClass)
                {
                    dialog.HasProgressBar = true;
                }
                else if (cls == "Static" || cls == "Edit")
                {
                    string t = TextOf(child).Trim();
                    if (t.Length == 0) continue;
                    if (text.Length > 0) text.Append(' ');
                    text.Append(t);
                }
            }

            dialog.Text = text.ToString();
            return dialog;
        }

        private static string ClassOf(IntPtr hWnd)
        {
            var name = new StringBuilder(64);
            GetClassName(hWnd, name, name.Capacity);
            return name.ToString();
        }

        private static string TitleOf(IntPtr hWnd)
        {
            var title = new StringBuilder(256);
            InternalGetWindowText(hWnd, title, title.Capacity);
            return title.ToString();
        }

        // An Edit control's content is only available through WM_GETTEXT. The timeout keeps a hung thread from
        // stopping the watchdog; a modal dialog's thread runs the dialog's message loop and answers at once.
        private static string TextOf(IntPtr hWnd)
        {
            var text = new StringBuilder(4096);
            SendMessageTimeout(hWnd, WM_GETTEXT, (IntPtr)text.Capacity, text, SMTO_ABORTIFHUNG, TextTimeoutMs, out _);
            return text.ToString();
        }
#else
        internal static bool Supported => false;
        internal static List<OpenDialog> FindAll(int processId) => new List<OpenDialog>();
        internal static OpenDialog FindOpen(int processId) => null;
        internal static bool Press(OpenDialog dialog, string answer) => false;
#endif
    }
}
#endif

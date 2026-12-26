using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using NUnit.Framework;
using UtilityTools.AIConsole;

namespace UtilityTools.Tests
{
    public class EditorWatchdogTests
    {
        private static readonly DateTime Now = new DateTime(2026, 12, 17, 7, 0, 0, DateTimeKind.Utc);

        [Test]
        public void Label_DropsAccessKeyMarks()
        {
            Assert.AreEqual("Yes", NativeDialogs.Label("&Yes"));
            Assert.AreEqual("Don&t", NativeDialogs.Label("Don&&t"));
            Assert.AreEqual("No", NativeDialogs.Label("  &No "));
        }

        [Test]
        public void FindButton_IgnoresCaseAndAccessKeys()
        {
            var buttons = new[] { "Save", "Cancel", "Don't Save" };
            Assert.AreEqual(0, NativeDialogs.FindButton(buttons, "save"));
            Assert.AreEqual(2, NativeDialogs.FindButton(buttons, "&Don't Save"));
            Assert.AreEqual(-1, NativeDialogs.FindButton(buttons, "Maybe"));
            Assert.AreEqual(-1, NativeDialogs.FindButton(buttons, "  "));
        }

        [Test]
        public void Blocked_StatusNamesTheDialogOnOneLine()
        {
            string line = EditorWatchdog.FormatBlocked("Warning", "Enable the \"backends\"?\n\nThis will RESTART the editor.",
                new[] { "Yes", "No" }, 12.7, allowAnswers: true, folder: "Logs/AIConsole", nowUtc: Now);

            StringAssert.StartsWith("state=blocked for=12s seen=1 dialog=\"Warning\"", line);
            StringAssert.Contains("text=\"Enable the 'backends'? This will RESTART the editor.\"", line);
            StringAssert.Contains("buttons=\"Yes|No\"", line);
            StringAssert.Contains("Logs/AIConsole/dialog.txt", line);
            StringAssert.Contains("updated=2026-12-17T07:00:00.000Z", line);
            Assert.IsFalse(line.Contains("\n"));
        }

        [Test]
        public void Blocked_WhenAnsweringIsOff_SendsTheAgentToTheUser()
        {
            string line = EditorWatchdog.FormatBlocked("Warning", "Text", new[] { "OK" }, 3, allowAnswers: false, folder: "Logs/AIConsole", nowUtc: Now);
            StringAssert.Contains("ask them to click it in Unity", line);
            Assert.IsFalse(line.Contains("dialog.txt"));
        }

        [Test]
        public void Blocked_CutsVeryLongText()
        {
            string line = EditorWatchdog.FormatBlocked("Warning", new string('x', 5000), new[] { "OK" }, 3, true, "Logs/AIConsole", Now);
            Assert.Less(line.Length, 1000);
            StringAssert.Contains("…\"", line);
        }

        [Test]
        public void Busy_SaysNoDialogIsOpen()
        {
            string line = EditorWatchdog.FormatBusy(14.2, Now);
            StringAssert.StartsWith("state=busy for=14s", line);
            StringAssert.Contains("no dialog is open", line);
        }

        [Test]
        public void AWindowWithoutButtons_IsUnitysProgressBar_NotAQuestion()
        {
            var progress = new OpenDialog { Title = "Hold on...", Text = "Importing assets" };
            Assert.IsTrue(EditorWatchdog.IsProgress(progress));
            var question = new OpenDialog { Title = "Warning", Text = "Restart?" };
            question.Buttons.Add("Yes");
            Assert.IsFalse(EditorWatchdog.IsProgress(question));
            Assert.IsFalse(EditorWatchdog.IsProgress(null));

            string line = EditorWatchdog.FormatBusy(3, Now, "Hold on...: Importing assets");
            StringAssert.StartsWith("state=busy for=3s progress=\"Hold on...: Importing assets\"", line);
            StringAssert.Contains("keep waiting", line);
        }

        [Test]
        public void AProgressWindowWithACancelButton_IsStillProgress()
        {
            var compiling = new OpenDialog { Title = "Compiling Scripts", Text = "Running Backend", HasProgressBar = true };
            compiling.Buttons.Add("Cancel");
            Assert.IsTrue(EditorWatchdog.IsProgress(compiling), "an agent told `blocked, buttons=Cancel` could cancel a compile");
        }

        [Test]
        public void Answer_IsRefusedWhileTheSettingIsOff()
        {
            bool pressed = false;
            string result = EditorWatchdog.Answer(Dialog("Yes", "No"), "No", allowed: false, press: (d, a) => pressed = true);
            StringAssert.StartsWith("refused:", result);
            Assert.IsFalse(pressed);
        }

        [Test]
        public void Answer_NamesTheButtonsWhenTheLabelIsUnknown()
        {
            string result = EditorWatchdog.Answer(Dialog("Yes", "No"), "Maybe", allowed: true, press: (d, a) => true);
            StringAssert.StartsWith("failed: no button \"Maybe\"", result);
            StringAssert.Contains("buttons=\"Yes|No\"", result);
        }

        [Test]
        public void Answer_PressesTheChosenButton()
        {
            string pressedLabel = null;
            string result = EditorWatchdog.Answer(Dialog("Yes", "No"), "no", allowed: true, press: (d, a) => { pressedLabel = a; return true; });
            Assert.AreEqual("no", pressedLabel);
            StringAssert.StartsWith("pressed \"no\" in dialog=\"Warning\"", result);
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int MessageBoxW(IntPtr owner, string text, string caption, uint type);

        [Test]
        public void ReadsAndPressesARealDialogBox()
        {
            if (!NativeDialogs.Supported) Assert.Ignore("Reading dialog boxes is Windows only.");

            const string title = "UtilityTools watchdog test";
            int answer = 0;
            var thread = new Thread(() => answer = MessageBoxW(IntPtr.Zero, "Is this a test?\n\nSecond line.", title, 0x4 /* MB_YESNO */));
            thread.Start();

            OpenDialog dialog = null;
            var clock = Stopwatch.StartNew();
            while (dialog == null && clock.ElapsedMilliseconds < 5000)
            {
                foreach (var open in NativeDialogs.FindAll(Process.GetCurrentProcess().Id))
                    if (open.Title == title) dialog = open;
                if (dialog == null) Thread.Sleep(50);
            }

            Assert.IsNotNull(dialog, "the test's dialog box was not found");
            StringAssert.Contains("Is this a test?", dialog.Text);
            CollectionAssert.AreEqual(new[] { "Yes", "No" }, dialog.Buttons);

            Assert.IsTrue(NativeDialogs.Press(dialog, "No"));
            Assert.IsTrue(thread.Join(5000), "the dialog box did not close");
            Assert.AreEqual(7, answer, "MessageBox should return IDNO");
        }

        private static OpenDialog Dialog(params string[] buttons)
        {
            var d = new OpenDialog { Title = "Warning", Text = "Text" };
            d.Buttons.AddRange(buttons);
            return d;
        }
    }
}

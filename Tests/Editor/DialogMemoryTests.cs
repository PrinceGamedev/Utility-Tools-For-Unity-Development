using System;
using System.Collections.Generic;
using NUnit.Framework;
using UtilityTools.AIConsole;

namespace UtilityTools.Tests
{
    public class DialogMemoryTests
    {
        private const string InputSystemText =
            "This project is using the new input system package but the native platform backends for the new input system " +
            "are not enabled in the player settings. This means that no input from native devices will come through.\n\n" +
            "Do you want to enable the backends? Doing so will *RESTART* the editor.";

        private static readonly string[] YesNo = { "Yes", "No" };

        [Test]
        public void ParseAnswer_ReadsTheLabelAndTheRememberLine()
        {
            DialogMemory.ParseAnswer("No\r\nremember\r\n", out string label, out bool remember);
            Assert.AreEqual("No", label);
            Assert.IsTrue(remember);

            DialogMemory.ParseAnswer("  Yes \n", out label, out remember);
            Assert.AreEqual("Yes", label);
            Assert.IsFalse(remember);

            DialogMemory.ParseAnswer("", out label, out remember);
            Assert.AreEqual("", label);
        }

        [Test]
        public void ARememberedAnswer_MatchesTheSameDialogEvenWithDifferentLineBreaks()
        {
            var rule = DialogMemory.RuleFor("Warning", InputSystemText, "&No");
            Assert.AreEqual("No", rule.button);

            var match = DialogMemory.Match(new[] { rule }, "warning", InputSystemText.Replace("\n\n", "\r\n\r\n"), YesNo);
            Assert.AreSame(rule, match);
        }

        [Test]
        public void ARememberedAnswer_DoesNotMatchAnotherDialog()
        {
            var rule = DialogMemory.RuleFor("Warning", InputSystemText, "No");
            Assert.IsNull(DialogMemory.Match(new[] { rule }, "Warning", "Save changes to the scene?", YesNo), "other text");
            Assert.IsNull(DialogMemory.Match(new[] { rule }, "Save scene", InputSystemText, YesNo), "other title");
            Assert.IsNull(DialogMemory.Match(new[] { rule }, "Warning", InputSystemText, new[] { "OK" }), "button missing");
        }

        [Test]
        public void SameDialog_IsDecidedByTitleAndText_NotByTheAnswer()
        {
            var no = DialogMemory.RuleFor("Warning", InputSystemText, "No");
            var yes = DialogMemory.RuleFor("Warning", InputSystemText, "Yes");
            Assert.IsTrue(DialogMemory.SameDialog(no, yes));
            Assert.IsFalse(DialogMemory.SameDialog(no, DialogMemory.RuleFor("Warning", "Other", "No")));
        }

        private static readonly string[] Panels = { "Development", "Debug", "Release" };
        private const string Panel = "Which panel do you want to use for this build?";

        [Test]
        public void AnAnswerForAnAgentsBuild_NeverDecidesAnotherBuild()
        {
            var rules = new[] { DialogMemory.RuleFor("Build Checklist", Panel, "Development", byAgent: true, build: "development") };
            Assert.AreSame(rules[0], DialogMemory.Match(rules, "Build Checklist", Panel, Panels, byAgent: true, build: "development"));
            Assert.IsNull(DialogMemory.Match(rules, "Build Checklist", Panel, Panels, byAgent: false, build: "development"), "the user's own build");
            Assert.IsNull(DialogMemory.Match(rules, "Build Checklist", Panel, Panels, byAgent: true, build: "release"), "an agent's release build");
            Assert.IsNull(DialogMemory.Match(rules, "Build Checklist", Panel, Panels, byAgent: true, build: ""), "no build");
            StringAssert.Contains("in development builds an agent starts", rules[0].Scope);
        }

        [Test]
        public void AReleaseAnswer_StandsBesideTheDevelopmentOne()
        {
            var development = DialogMemory.RuleFor("Build Checklist", Panel, "Development", true, "development");
            var release = DialogMemory.RuleFor("Build Checklist", Panel, "Release", true, "release");
            Assert.IsFalse(DialogMemory.SameDialog(development, release));
            Assert.AreSame(release, DialogMemory.Match(new[] { development, release }, "Build Checklist", Panel, Panels, true, "release"));
        }

        [Test]
        public void ARuleSavedByAnOlderVersion_StillAlwaysCounts()
        {
            var old = UnityEngine.JsonUtility.FromJson<DialogRule>("{\"title\":\"Warning\",\"textStartsWith\":\"Save?\",\"button\":\"No\"}");
            Assert.AreSame(old, DialogMemory.Match(new[] { old }, "Warning", "Save?", YesNo));
            Assert.AreEqual("", old.Scope);
        }

        [Test]
        public void Status_InAnAgentsBuild_OffersToRememberTheFirstTime()
        {
            string line = EditorWatchdog.FormatBlocked("Build Checklist", Panel, Panels, 2, true, "Logs/AIConsole",
                new DateTime(2026, 12, 30, 0, 0, 0, DateTimeKind.Utc), agentBuild: "development");
            StringAssert.Contains("always give this answer in development builds you start", line);
        }

        [Test]
        public void KnownFix_ExplainsTheInputSystemRestartPrompt()
        {
            StringAssert.Contains("Active Input Handling", DialogMemory.KnownFix(InputSystemText));
            Assert.IsNull(DialogMemory.KnownFix("Save changes to the scene?"));
        }

        [Test]
        public void SeenCounts_SurviveAWriteAndRead()
        {
            var seen = new Dictionary<string, int>
            {
                [DialogMemory.Key("Warning", InputSystemText)] = 3,
                [DialogMemory.Key("Save", "Save changes?")] = 1,
            };
            var back = DialogMemory.ParseSeen(DialogMemory.FormatSeen(seen));
            CollectionAssert.AreEquivalent(seen, back);
            Assert.AreEqual(0, DialogMemory.ParseSeen("garbage\nno-tab\n").Count);
        }

        [Test]
        public void Status_ForADialogThatKeepsComingBack_OffersTheFixAndRemembering()
        {
            string line = EditorWatchdog.FormatBlocked("Warning", InputSystemText, YesNo, 2, allowAnswers: true,
                folder: "Logs/AIConsole", nowUtc: new DateTime(2026, 12, 17, 0, 0, 0, DateTimeKind.Utc),
                seen: 3, fix: DialogMemory.KnownFix(InputSystemText));

            StringAssert.Contains("seen=3", line);
            StringAssert.Contains("fix=\"Unity asks this at every start", line);
            StringAssert.Contains("remember their answer", line);
        }

        [Test]
        public void Status_ForAFirstDialog_DoesNotTalkAboutRemembering()
        {
            string line = EditorWatchdog.FormatBlocked("Warning", "Text", YesNo, 2, true, "Logs/AIConsole",
                new DateTime(2026, 12, 17, 0, 0, 0, DateTimeKind.Utc));
            StringAssert.Contains("seen=1", line);
            Assert.IsFalse(line.Contains("remember"));
            Assert.IsFalse(line.Contains("fix="));
        }
    }
}

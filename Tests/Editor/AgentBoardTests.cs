using System;
using System.Collections.Generic;
using NUnit.Framework;
using UtilityTools.AIConsole;

namespace UtilityTools.Tests
{
    public class AgentBoardTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 12, 18, 10, 0, 0, DateTimeKind.Utc);
        private static readonly KeyState NoKeys = new KeyState();

        private static KeyState Holding(string agent, string resource, DateTime until) => new KeyState
        {
            held = new List<KeyHold> { new KeyHold { agent = agent, resource = resource, expiresTicks = until.Ticks } }
        };

        [Test]
        public void Hello_SetsTask_AndListsTheOtherActiveAgents()
        {
            var s = new BoardState();
            AgentBoard.Hello(s, "A", "fix grid merge", T0, NoKeys);
            var keys = Holding("A", "Assets/Grid.cs", T0.AddMinutes(10));

            string answer = AgentBoard.Hello(s, "B", "add sounds", T0.AddMinutes(1), keys);

            StringAssert.Contains("hello B: \"add sounds\"", answer);
            StringAssert.Contains("A (fix grid merge, holds Assets/Grid.cs)", answer);
            Assert.AreEqual("add sounds", AgentBoard.Find(s, "B").task);
        }

        [Test]
        public void Hello_AloneSaysNoOtherAgents()
        {
            StringAssert.Contains("no other agents are active", AgentBoard.Hello(new BoardState(), "A", "x", T0, NoKeys));
        }

        [Test]
        public void Hello_WarnsWhenTheNameWasJustUsedForAnotherTask()
        {
            var s = new BoardState();
            AgentBoard.Hello(s, "A", "fix grid", T0, NoKeys);
            StringAssert.Contains("pick another agent name", AgentBoard.Hello(s, "A", "add sounds", T0.AddMinutes(2), NoKeys));
            StringAssert.DoesNotContain("pick another", AgentBoard.Hello(s, "A", "add sounds", T0.AddMinutes(3), NoKeys), "same task again");
            StringAssert.DoesNotContain("pick another", AgentBoard.Hello(s, "A", "polish", T0.AddMinutes(30), NoKeys), "long after");
        }

        [Test]
        public void TellAll_ReachesEveryOtherActiveAgent_NotTheSenderOrGoneOnes()
        {
            var s = new BoardState();
            AgentBoard.Seen(s, "Old", "status", T0);
            AgentBoard.Seen(s, "A", "status", T0.AddMinutes(40));
            AgentBoard.Seen(s, "B", "status", T0.AddMinutes(41));

            string answer = AgentBoard.Tell(s, "A", "all don't touch GameManager", T0.AddMinutes(42), NoKeys);

            Assert.AreEqual("sent to B", answer);
            CollectionAssert.AreEqual(new[] { "message from A: don't touch GameManager" }, AgentBoard.TakeNotes(s, "B"));
            Assert.IsEmpty(AgentBoard.TakeNotes(s, "A"));
            Assert.IsEmpty(AgentBoard.TakeNotes(s, "Old"), "gone for 42 minutes");
            Assert.IsEmpty(AgentBoard.TakeNotes(s, "B"), "taken once");
            Assert.AreEqual(1, s.messages.Count);
        }

        [Test]
        public void Tell_ToAnUnknownAgent_WaitsForIt()
        {
            var s = new BoardState();
            StringAssert.Contains("no agent called C has been seen yet", AgentBoard.Tell(s, "A", "C hi", T0, NoKeys));
            CollectionAssert.AreEqual(new[] { "message from A: hi" }, AgentBoard.TakeNotes(s, "C"));
        }

        [TestCase("")]
        [TestCase("B")]
        [TestCase("B   ")]
        public void Tell_WithoutText_IsRejected(string arg) => Assert.IsNull(AgentBoard.Tell(new BoardState(), "A", arg, T0, NoKeys));

        [Test]
        public void Messages_KeepOnlyTheNewest()
        {
            var s = new BoardState();
            for (int i = 0; i < AgentBoard.MaxMessages + 5; i++) AgentBoard.Tell(s, "A", "B m" + i, T0.AddSeconds(i), NoKeys);
            Assert.AreEqual(AgentBoard.MaxMessages, s.messages.Count);
            Assert.AreEqual("m" + (AgentBoard.MaxMessages + 4), s.messages[s.messages.Count - 1].text);
        }

        [Test]
        public void StateOf_WorkingWaitingInLineIdleGone()
        {
            var s = new BoardState();
            foreach (var n in new[] { "W", "K", "Q", "I", "G" }) AgentBoard.Seen(s, n, "status", T0);
            AgentBoard.Seen(s, "G", "status", T0.AddHours(-1));
            var keys = new KeyState { waiting = new List<KeyRequest> { new KeyRequest { agent = "K", resources = new List<string> { "Assets/A.unity" } } } };
            var live = new BoardLive("W", "refresh", new[] { "Q" }, keys);
            var now = T0.AddMinutes(3);

            Assert.AreEqual("working: refresh", AgentBoard.StateOf(AgentBoard.Find(s, "W"), live, now));
            Assert.AreEqual("waiting for keys: Assets/A.unity", AgentBoard.StateOf(AgentBoard.Find(s, "K"), live, now));
            Assert.AreEqual("in line for the Editor", AgentBoard.StateOf(AgentBoard.Find(s, "Q"), live, now));
            Assert.AreEqual("idle 3m", AgentBoard.StateOf(AgentBoard.Find(s, "I"), live, now));
            StringAssert.StartsWith("gone", AgentBoard.StateOf(AgentBoard.Find(s, "G"), live, now));
        }

        [Test]
        public void AnAgentHoldingKeys_StaysActive_EvenWhenQuiet()
        {
            var s = new BoardState();
            AgentBoard.Seen(s, "A", "claim", T0);
            var now = T0.AddMinutes(45);
            Assert.IsTrue(AgentBoard.IsActive(AgentBoard.Find(s, "A"), now, Holding("A", "Assets/A.unity", now.AddMinutes(5))));
            Assert.IsFalse(AgentBoard.IsActive(AgentBoard.Find(s, "A"), now, NoKeys));
        }

        [Test]
        public void Render_ShowsActiveAgents_GoneOnes_AndMessages()
        {
            var s = new BoardState();
            AgentBoard.Hello(s, "A", "fix grid", T0, NoKeys);
            AgentBoard.Saved(s, "A", "Assets/Scenes/Home.unity", T0);
            AgentBoard.Seen(s, "Old", "status", T0.AddHours(-2));
            AgentBoard.Tell(s, "A", "all careful with Home.unity", T0, NoKeys);
            var keys = Holding("A", "Assets/Scenes/Home.unity", T0.AddMinutes(10));

            string md = AgentBoard.Render(s, new BoardLive("A", "refresh", null, keys), T0.AddSeconds(5));

            StringAssert.Contains("| A | working: refresh | fix grid | Assets/Scenes/Home.unity |", md);
            StringAssert.Contains("| Home.unity |", md);
            StringAssert.Contains("Recently gone: Old (2h ago)", md);
            StringAssert.Contains("A → all: careful with Home.unity", md);
            StringAssert.DoesNotContain("| Old |", md);
        }

        [Test]
        public void Render_WithNobody_SaysSo()
        {
            StringAssert.Contains("No agents are active.", AgentBoard.Render(new BoardState(), new BoardLive(null, null, null, null), T0));
        }

        [Test]
        public void Saved_KeepsTheLastFewFiles_NewestLast()
        {
            var s = new BoardState();
            for (int i = 0; i < AgentBoard.MaxSaved + 2; i++) AgentBoard.Saved(s, "A", "Assets/F" + i + ".prefab", T0);
            AgentBoard.Saved(s, "A", "Assets/F3.prefab", T0);
            var saved = AgentBoard.Find(s, "A").saved;
            Assert.AreEqual(AgentBoard.MaxSaved, saved.Count);
            Assert.AreEqual("Assets/F3.prefab", saved[saved.Count - 1]);
        }

        [Test]
        public void Prune_ForgetsAgentsGoneForHours_AndTheirNotes()
        {
            var s = new BoardState();
            AgentBoard.Seen(s, "A", "status", T0);
            AgentBoard.Seen(s, "B", "status", T0.AddDays(7));
            AgentBoard.AddNote(s, "A", "x");

            Assert.IsFalse(AgentBoard.Prune(s, T0.AddDays(6), NoKeys), "handovers are kept for days");
            Assert.IsTrue(AgentBoard.Prune(s, T0.AddDays(7).AddMinutes(30), NoKeys));
            Assert.IsNull(AgentBoard.Find(s, "A"));
            Assert.IsNotNull(AgentBoard.Find(s, "B"));
            Assert.IsEmpty(s.inbox);
        }

        // ---------- Several sessions, one name ----------

        [Test]
        public void SessionLine_IsReadAndNotRun()
        {
            const string request = "session s7f3k\nrefresh\n";
            Assert.AreEqual("s7f3k", CommandLine.SessionOf(request));
            var lines = CommandLine.Parse(request);
            Assert.AreEqual(1, lines.Count);
            Assert.AreEqual("refresh", lines[0].Verb);
            Assert.AreEqual("abc", CommandLine.SessionOf("refresh\nsession=abc"));
            Assert.IsNull(CommandLine.SessionOf("refresh\nsessions are fun"));
        }

        [Test]
        public void SecondSessionWithTheSameName_IsRefused_WhileTheFirstIsActive()
        {
            var s = new BoardState();
            Assert.IsNull(AgentBoard.CheckSession(s, "ui", "one", T0, NoKeys, out _));
            AgentBoard.Hello(s, "ui", "fix grid", T0, NoKeys);
            Assert.IsNull(AgentBoard.CheckSession(s, "ui", "one", T0.AddMinutes(1), NoKeys, out _), "same session again");

            string refusal = AgentBoard.CheckSession(s, "ui", "two", T0.AddMinutes(2), NoKeys, out string note);

            StringAssert.StartsWith("refused: the agent name `ui` is in use by another session", refusal);
            StringAssert.Contains("fix grid", refusal);
            Assert.IsNull(note);
            Assert.AreEqual("one", AgentBoard.Find(s, "ui").session, "the first session keeps the name");
        }

        [Test]
        public void HoldingKeys_KeepsTheNameEvenWhenQuiet()
        {
            var s = new BoardState();
            AgentBoard.CheckSession(s, "ui", "one", T0, NoKeys, out _);
            var later = T0.AddMinutes(45);
            Assert.IsNotNull(AgentBoard.CheckSession(s, "ui", "two", later, Holding("ui", "Assets/A.unity", later.AddMinutes(5)), out _));
        }

        [Test]
        public void AGoneSessionsName_IsTakenOver_WithItsHandover()
        {
            var s = new BoardState();
            AgentBoard.CheckSession(s, "ui", "one", T0, NoKeys, out _);
            AgentBoard.Handover(s, "ui", "menu done; undo left", T0);

            Assert.IsNull(AgentBoard.CheckSession(s, "ui", "two", T0.AddMinutes(31), NoKeys, out string note));

            StringAssert.Contains("took over the name `ui`", note);
            StringAssert.Contains("menu done; undo left", note);
            Assert.AreEqual("two", AgentBoard.Find(s, "ui").session);
        }

        [Test]
        public void NoSessionCode_IsNotChecked()
        {
            var s = new BoardState();
            AgentBoard.CheckSession(s, "ui", "one", T0, NoKeys, out _);
            Assert.IsNull(AgentBoard.CheckSession(s, "ui", null, T0.AddMinutes(1), NoKeys, out _));
        }

        // ---------- One session after another ----------

        [Test]
        public void Hello_ShowsEarlierWorkOnASimilarTask()
        {
            var s = new BoardState();
            AgentBoard.Hello(s, "old", "fix the grid merge animation", T0, NoKeys);
            AgentBoard.Saved(s, "old", "Assets/Prefabs/Grid.prefab", T0);
            AgentBoard.Finished(s, "old", false, "no errors");
            AgentBoard.Handover(s, "old", "merge animation done; undo still broken", T0);

            string answer = AgentBoard.Hello(s, "new", "grid merge undo", T0.AddHours(2), NoKeys);

            StringAssert.Contains("earlier work on this: old (fix the grid merge animation, 2h ago)", answer);
            StringAssert.Contains("left: \"merge animation done; undo still broken\"", answer);
            StringAssert.Contains("saved Grid.prefab", answer);
            StringAssert.Contains("ended with no errors", answer);
        }

        [Test]
        public void Hello_DoesNotShowUnrelatedOrActiveWork()
        {
            var s = new BoardState();
            AgentBoard.Hello(s, "old", "add menu sounds", T0, NoKeys);
            AgentBoard.Handover(s, "old", "sounds done", T0);
            StringAssert.DoesNotContain("earlier work", AgentBoard.Hello(s, "new", "fix grid merge", T0.AddHours(2), NoKeys));

            AgentBoard.Hello(s, "busy", "game over screen", T0.AddHours(2), NoKeys);
            string answer = AgentBoard.Hello(s, "third", "game over screen polish", T0.AddHours(2).AddMinutes(5), NoKeys);
            StringAssert.DoesNotContain("earlier work", answer, "an active agent without a handover is listed with the others only");
        }

        [Test]
        public void Hello_ShowsAHandoverWrittenJustBeforeClosing()
        {
            var s = new BoardState();
            AgentBoard.Hello(s, "ui7", "fix the grid merge animation", T0, NoKeys);
            AgentBoard.Handover(s, "ui7", "undo still broken", T0.AddMinutes(1));
            string answer = AgentBoard.Hello(s, "grd5", "grid merge undo", T0.AddMinutes(2), NoKeys);
            StringAssert.Contains("earlier work on this: ui7", answer);
            StringAssert.Contains("undo still broken", answer);
        }

        [Test]
        public void Handover_WithoutText_IsRejected() => Assert.IsNull(AgentBoard.Handover(new BoardState(), "A", "  ", T0));

        [Test]
        public void Render_ListsHandoversOfGoneSessions()
        {
            var s = new BoardState();
            AgentBoard.Hello(s, "old", "fix grid", T0, NoKeys);
            AgentBoard.Handover(s, "old", "undo left", T0);
            string md = AgentBoard.Render(s, new BoardLive(null, null, null, null), T0.AddHours(3));
            StringAssert.Contains("## Handovers (newest first)", md);
            StringAssert.Contains("old (fix grid, 3h ago): left: \"undo left\"", md);
        }

        [TestCase("fix the grid merge animation", "grid merge undo", true)]
        [TestCase("add menu sounds", "fix grid merge", false)]
        [TestCase("", "anything", false)]
        public void TaskMatches_NeedsSharedWords(string a, string b, bool expected) =>
            Assert.AreEqual(expected, AgentBoard.TaskMatches(AgentBoard.Words(a), AgentBoard.Words(b)));

        [TestCase("")]
        [TestCase("\0\0\0")]
        [TestCase("{not json")]
        public void Parse_BadFile_GivesAnEmptyBoard(string text)
        {
            var s = AgentBoardService.Parse(text);
            Assert.IsEmpty(s.agents);
            Assert.IsEmpty(s.messages);
            Assert.IsEmpty(s.inbox);
        }

        [Test]
        public void Parse_RoundTrips()
        {
            var s = new BoardState();
            AgentBoard.Hello(s, "A", "fix grid", T0, NoKeys);
            AgentBoard.Tell(s, "A", "B hi", T0, NoKeys);
            var back = AgentBoardService.Parse(UnityEngine.JsonUtility.ToJson(s));
            Assert.AreEqual("fix grid", AgentBoard.Find(back, "A").task);
            Assert.AreEqual(1, back.messages.Count);
            Assert.AreEqual("B", back.inbox[0].agent);
        }
    }
}

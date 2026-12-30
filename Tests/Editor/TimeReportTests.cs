using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UtilityTools.AIConsole;

namespace UtilityTools.Tests
{
    public class TimeReportTests
    {
        private static readonly DateTime Start = new DateTime(2026, 12, 26, 8, 0, 0, DateTimeKind.Utc);
        private readonly List<string> m_Lines = new List<string>();
        private int m_Batch;
        private DateTime m_Start;

        [SetUp]
        public void SetUp()
        {
            m_Lines.Clear();
            m_Batch = 0;
            m_Start = Start;
        }

        private void Add(string agent, float waited, params (string text, float seconds, bool ok)[] commands)
        {
            m_Batch++;
            long picked = m_Start.AddMinutes(m_Lines.Count).Ticks;
            m_Lines.Add(RequestHistory.Line(m_Batch, agent, agent + "_1.txt", picked - TimeSpan.FromSeconds(waited).Ticks, picked,
                picked + TimeSpan.FromSeconds(commands.Sum(c => c.seconds)).Ticks,
                commands.Select(c => new RequestHistory.Entry(c.text, c.ok, TimeSpan.FromSeconds(c.seconds).Ticks)).ToList()));
        }

        private string Report(string agent = null) =>
            TimeReport.Build(TimeReport.Read(m_Lines, DateTime.MinValue, agent, out int untimed), "test", untimed);

        [Test]
        public void ShowsSmallCommandsAndLongTestSessions()
        {
            Add("ui-1", 0, ("refresh", 8, true), ("status", 0, true));
            Add("qa-2", 90, ("test editmode Grid", 300, true));
            Add("qa-2", 0, ("test editmode Wallet", 60, false));
            string report = Report();
            StringAssert.Contains("Where the time went, test: 3 requests, 4 commands. Unity worked 6.1 min; requests waited 90.0 s in line.", report);
            StringAssert.Contains("| Testing | 6.0 min | 98% | 2 | 1 |", report);
            StringAssert.Contains("| `test editmode` | 6.0 min | 2 | 3.0 min | 5.0 min | 1 |", report);
            StringAssert.Contains("| qa-2 | 6.0 min | 90.0 s | 2 | 1 |", report);
            StringAssert.Contains("Longest wait in line: 90.0 s, qa-2", report);
        }

        [Test]
        public void ACommandFailingAgainAndAgain_IsAPossibleLoop()
        {
            for (int i = 0; i < 4; i++) Add("dev-1", 0, ("run level.check", 1, false));
            StringAssert.Contains("Possible loop: dev-1 got a failure from `run level.check` 4 times in a row", Report());
        }

        [Test]
        public void FailuresWithASuccessBetweenThem_AreNotALoop()
        {
            foreach (bool ok in new[] { false, false, true, false, false }) Add("dev-1", 0, ("run level.check", 1, ok));
            StringAssert.DoesNotContain("Possible loop", Report());
        }

        [Test]
        public void SlowerCompiles_AreMeasuredInTheLatestUnitySessionOnly()
        {
            for (int i = 0; i < 10; i++) Add("dev-1", 0, ("refresh", i < 5 ? 7 : 30, true));
            StringAssert.Contains("usually 7.0 s at first, 30.0 s lately", Report());
            m_Batch = 0; // Unity restarted
            m_Start = Start.AddHours(5);
            for (int i = 0; i < 10; i++) Add("dev-1", 0, ("refresh", 7, true));
            StringAssert.DoesNotContain("got slower", Report());
        }

        [Test]
        public void AQuickRequestThatFinishedFirst_IsNotARestart()
        {
            for (int i = 0; i < 10; i++) Add("dev-1", 0, ("refresh", i < 5 ? 7 : 30, true));
            (m_Lines[8], m_Lines[9]) = (m_Lines[9], m_Lines[8]);
            StringAssert.Contains("got slower", Report());
        }

        [Test]
        public void ARestartIsSeen_WhenOnlyOneAgentIsShown()
        {
            for (int i = 0; i < 5; i++) Add("dev-1", 0, ("refresh", 7, true));
            m_Batch = 0;
            for (int i = 0; i < 20; i++) Add("ui-1", 0, ("status", 0, true));
            for (int i = 0; i < 5; i++) Add("dev-1", 0, ("refresh", 30, true));
            StringAssert.DoesNotContain("got slower", Report("dev-1"));
        }

        [Test]
        public void WaitingForAPerson_IsNotUnityWorking()
        {
            Add("ui-1", 0, ("ask Look at the shop", 1200, true), ("refresh", 8, true));
            StringAssert.Contains("Unity worked 8.0 s; requests waited 0.0 s in line and 20.0 min for a person.", Report());
        }

        [Test]
        public void LongCommandsThatWereCutOff_AreNotALoop()
        {
            for (int i = 0; i < 3; i++) Add("dev-1", 0, ("run level.check " + new string('x', 90) + i, 1, false));
            StringAssert.DoesNotContain("Possible loop", Report());
        }

        [Test]
        public void LinesWithoutTimesAndBrokenLines_AreLeftOut()
        {
            m_Lines.Add("{\"t\":\"2026-12-01T09:11:32.402Z\",\"batch\":1,\"agent\":\"a\",\"request\":\"a_1.txt\",\"commands\":2,\"failed\":0}");
            m_Lines.Add("{\"t\":\"2026-12-01T09:1");
            StringAssert.Contains("no timed requests in test (1 older ones have no times)", Report());
        }

        [Test]
        public void CanShowOneAgent()
        {
            Add("ui-1", 0, ("refresh", 8, true));
            Add("qa-2", 0, ("refresh", 9, true));
            StringAssert.DoesNotContain("ui-1", Report("qa-2"));
        }

        [TestCase("", "last 24 hours", null)]
        [TestCase("today", "today", null)]
        [TestCase("Today", "today", null)]
        [TestCase("2d", "last 48 hours", null)]
        [TestCase("8h ui-1", "last 8 hours, ui-1", "ui-1")]
        [TestCase("all", "everything recorded", null)]
        [TestCase("ui-1", "last 24 hours, ui-1", "ui-1")]
        public void ReadsThePeriodAndTheAgent(string arg, string period, string agent)
        {
            Assert.IsTrue(TimesVerb.TryParse(arg, new DateTime(2026, 12, 26, 15, 0, 0), out _, out string p, out string a));
            Assert.AreEqual(period, p);
            Assert.AreEqual(agent, a);
        }

        [Test]
        public void TooManyWords_AreRefused() => Assert.IsFalse(TimesVerb.TryParse("today ui-1 x", DateTime.Now, out _, out _, out _));
    }
}

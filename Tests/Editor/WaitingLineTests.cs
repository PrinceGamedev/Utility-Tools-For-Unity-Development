using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UtilityTools.AIConsole;

namespace UtilityTools.Tests
{
    /// <summary>What an agent reads in its answer file while its request waits.</summary>
    public class WaitingLineTests
    {
        private static readonly DateTime Now = new DateTime(2026, 12, 29, 12, 0, 0, DateTimeKind.Utc);
        private string _folder;

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "waiting-line-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(_folder, "queue"));
            Directory.CreateDirectory(Path.Combine(_folder, "results"));
        }

        [TearDown]
        public void TearDown()
        {
            Update(); // the class remembers what it told; nothing waits any more
            Directory.Delete(_folder, true);
        }

        private void Update(params AgentRequest[] pending) => WaitingLine.Update(_folder, pending, "alpha", null, Now);

        private AgentRequest Request(string agent, int secondsAgo) =>
            new AgentRequest(Path.Combine(_folder, "queue", agent + "_1.txt"), agent + "_1.txt", agent, false, Now.AddSeconds(-secondsAgo));

        private string Answer(string agent) => Path.Combine(_folder, "results", agent + "_1.txt");

        [Test]
        public void EveryWaitingAgentReadsItsPlace()
        {
            Update(Request("beta", 9), Request("gamma", 5));
            StringAssert.StartsWith("state=waiting place=1 of=2\n", File.ReadAllText(Answer("beta")));
            StringAssert.StartsWith("state=waiting place=2 of=2\n", File.ReadAllText(Answer("gamma")));
            StringAssert.Contains("working for alpha", File.ReadAllText(Answer("gamma")));

            Update(Request("gamma", 7));
            StringAssert.StartsWith("state=waiting place=1 of=1\n", File.ReadAllText(Answer("gamma")));
        }

        [Test]
        public void AShortWaitWritesNothing()
        {
            Update(Request("beta", 1));
            Assert.IsFalse(File.Exists(Answer("beta")));
        }

        [Test]
        public void ARequestTakenBackLeavesNoAnswerFile()
        {
            Update(Request("beta", 9));
            Update();
            Assert.IsFalse(File.Exists(Answer("beta")));
        }

        [Test]
        public void ARealAnswerIsNeverTouched()
        {
            Update(Request("beta", 9), Request("gamma", 9));
            WaitingLine.Taken("beta_1.txt");
            File.WriteAllText(Answer("beta"), "state=running batch=4\n");
            File.WriteAllText(Answer("gamma"), "state=done\n"); // even if nobody said it was taken
            Update();
            StringAssert.StartsWith("state=running", File.ReadAllText(Answer("beta")));
            StringAssert.StartsWith("state=done", File.ReadAllText(Answer("gamma")));
        }

        [Test]
        public void TheReasonNamesWhoHoldsUnity()
        {
            var lease = new LeaseInfo { agent = "alpha", task = "shop test", expires = "2026-12-29T12:05:00Z" };
            StringAssert.Contains("reserved by alpha until 2026-12-29T12:05:00Z task=\"shop test\"", WaitingLine.Text(2, 3, "beta", null, lease));
            StringAssert.Contains("working for gamma", WaitingLine.Text(1, 1, "alpha", "gamma", lease), "its own lease is not why it waits");
        }

        [Test]
        public void NobodyIsToldToStopAGameThatIsNotTheirs()
        {
            StringAssert.Contains("`stop` first", PlayModeScripts.NotNow("beta", "beta"));
            foreach (string starter in new[] { "alpha", "" })
            {
                string text = PlayModeScripts.NotNow("beta", starter);
                StringAssert.Contains("don't stop it", text);
                StringAssert.Contains(starter.Length > 0 ? "alpha started" : "the user started", text);
            }
        }

        [Test]
        public void TheWaitLoopInTheGuidesDoesNotTakeItForAnAnswer()
        {
            string text = WaitingLine.Text(1, 1, "beta", null, null);
            foreach (string end in new[] { "state=done", "state=blocked", "state=b" })
                foreach (string line in text.Split('\n')) StringAssert.DoesNotStartWith(end, line);
        }
    }
}

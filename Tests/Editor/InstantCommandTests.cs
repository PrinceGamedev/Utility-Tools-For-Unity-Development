using System;
using System.Linq;
using NUnit.Framework;
using UtilityTools.AIConsole;

namespace UtilityTools.Tests
{
    /// <summary>Requests that are answered while another agent's request runs, or while it holds the lease.</summary>
    public class InstantCommandTests
    {
        private static bool Instant(string text) => AgentVerbs.AllInstant(CommandLine.Parse(text));

        [TestCase("tell daily-dev1 please release the Editor")]
        [TestCase("claim Assets/A.cs\nrelease\nkeys")]
        [TestCase("hello build the shop\nagents")]
        [TestCase("lease renew 15")]
        [TestCase("lease release\nhandover done")]
        [TestCase("status")]
        public void BoardKeysAndLeaseUpkeep_NeedNotWait(string text) => Assert.IsTrue(Instant(text));

        [TestCase("tell all hi\nrefresh")]
        [TestCase("run level.build")]
        [TestCase("wait 5")]
        [TestCase("inspect A")]
        [TestCase("lease take 5 play check")]
        [TestCase("lease break")]
        [TestCase("")]
        public void AnythingElse_WaitsItsTurn(string text) => Assert.IsFalse(Instant(text));

        [Test]
        public void InstantCommands_NeverStayRunning()
        {
            // The queue answers them inside another request, so one that isn't finished at once would stall that request.
            foreach (var verb in AgentVerbs.All.OfType<IInstantVerb>())
                Assert.IsTrue(verb.ReadOnly, verb.Name + " would also have to run while another agent holds the lease");
        }

        [Test]
        public void TheGuideListsEveryCommandThatRunsDuringALease()
        {
            string guide = AIFormat.Readme("Logs/AIConsole");
            StringAssert.Contains(AgentLease.FreeCommands(), guide);
            foreach (string name in new[] { "tell", "claim", "agents", "keys", "changes", "handover", "hello", "release", "status" })
            {
                StringAssert.Contains("`" + name + "`", AgentLease.FreeCommands());
                Assert.IsFalse(AgentLease.NeedsLease(name), name);
            }
            StringAssert.DoesNotContain("`refresh`", AgentLease.FreeCommands());
            StringAssert.DoesNotContain("`run`", AgentLease.FreeCommands());
        }
    }
}

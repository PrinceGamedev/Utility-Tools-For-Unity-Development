using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UtilityTools.AIConsole;

namespace UtilityTools.Tests
{
    public class QueueModelTests
    {
        private const double Now = 1000000;

        private static TestRunPlan Plan(string agent, params (string name, string state)[] tests) => new TestRunPlan
        {
            agent = agent, beat = Now, moved = Now,
            tests = tests.Select(t => new PlannedTest { name = t.name, state = t.state, expected = 100, started = t.state == "running" ? Now - 30 : 0, ended = t.state == "passed" || t.state == "failed" || t.state == "blocked" ? Now - 200 : 0, note = "UI/Gift_Screen" }).ToArray()
        };

        private static LeaseInfo Lease(string agent, string task) => new LeaseInfo { agent = agent, task = task };

        [Test]
        public void NobodyThere_UnityIsFree()
        {
            var view = QueueModel.Build(new QueueFacts { Now = Now });
            Assert.AreEqual("Unity is free", view.Status);
            Assert.AreEqual(QueueColor.Free, view.Color);
            Assert.IsNull(view.Now);
        }

        [Test]
        public void OneAgent_ItsOwnTestsAreTheLine()
        {
            var view = QueueModel.Build(new QueueFacts
            {
                Now = Now, Lease = Lease("ui-1", "game tests: shop"), LeaseSince = Now - 60,
                Plans = new[] { Plan("ui-1", ("mail", "passed"), ("shop", "running"), ("bank", "waiting"), ("area", "waiting")) }
            });
            Assert.AreEqual("Testing shop (2 of 4)", view.Now.What);
            Assert.AreEqual("0:30 of about 1:40", view.Now.Note);
            Assert.AreEqual(0.3f, view.Now.Done, 0.01f);
            CollectionAssert.AreEqual(new[] { "Test bank", "Test area" }, view.Next.Select(r => r.What));
            Assert.AreEqual("in about 1 min", view.Next[0].Note);
            Assert.AreEqual("Passed", view.Finished.Single().Note);
            Assert.AreEqual(QueueColor.Good, view.Finished.Single().Color);
        }

        [Test]
        public void SeveralAgents_StandInTheOrderUnityTakesThem()
        {
            var view = QueueModel.Build(new QueueFacts
            {
                Now = Now, Lease = Lease("ui-1", "game tests: shop"),
                Plans = new[] { Plan("ui-1", ("shop", "running"), ("bank", "waiting")), Plan("ui-2", ("area", "waiting"), ("mail", "waiting")) },
                Waiting = new List<(string, IReadOnlyList<string>)>
                {
                    ("ui-3", new[] { "lease renew 15" }),
                    ("ui-2", new[] { "lease take 15 game tests: area", "refresh", "play" }),
                    ("ui-3", new[] { "refresh", "run shop.build", "run shop.capture" })
                }
            });
            CollectionAssert.AreEqual(new[] { "ui-2 Test area", "ui-3 Run shop.build and 1 more", "ui-1 Test bank", "ui-2 Test mail" }, view.Next.Select(r => r.Agent + " " + r.What));
            Assert.AreEqual("", view.Next[2].Note, "after work of unknown length nobody knows when");
        }

        [Test]
        public void ABlockedTest_SaysByWhat()
        {
            var row = QueueModel.Build(new QueueFacts { Now = Now, Plans = new[] { Plan("ui-1", ("shop", "blocked")) } }).Finished.Single();
            Assert.AreEqual("Blocked by Gift_Screen", row.Note);
            Assert.AreEqual(QueueColor.Waiting, row.Color);
        }

        [Test]
        public void ARunThatStandsStill_IsRed()
        {
            var plan = Plan("ui-1", ("shop", "running"));
            plan.moved = Now - 400;
            var view = QueueModel.Build(new QueueFacts { Now = Now, Lease = Lease("ui-1", "game tests: shop"), Plans = new[] { plan } });
            Assert.AreEqual("No progress for 6 min", view.Status);
            Assert.AreEqual(QueueColor.Bad, view.Now.Color);
        }

        [Test]
        public void AKilledRun_IsNotShownAsRunning()
        {
            var plan = Plan("ui-1", ("shop", "running"), ("bank", "waiting"));
            plan.beat = Now - 100;
            var view = QueueModel.Build(new QueueFacts { Now = Now, Plans = new[] { plan } });
            Assert.IsNull(view.Now);
            Assert.IsEmpty(view.Next);
            Assert.AreEqual("Stopped in the middle", view.Finished.Single().Note);
        }

        [Test]
        public void TheUsersAnswerComesFirst_ThenBrokenScripts()
        {
            Assert.AreEqual("Your answer is needed", QueueModel.Build(new QueueFacts { Now = Now, AsksUser = true, CompileErrors = 2 }).Status);
            Assert.AreEqual(QueueColor.Bad, QueueModel.Build(new QueueFacts { Now = Now, CompileErrors = 2 }).Color);
        }

        [Test]
        public void AgentsShownTogether_HaveDifferentColours()
        {
            var colors = QueuePanel.Colors(new[] { "bow-5120", "gold-6143", "areatask-7316", "review-3907", "ui-1", "ui-2", "ui-3", "ui-4" });
            Assert.AreEqual(8, colors.Values.Distinct().Count());
        }
    }
}

using NUnit.Framework;
using UtilityTools.AIConsole;

namespace UtilityTools.Tests
{
    public class ReachVerbTests
    {
        private static readonly ReachVerb.Order s_Order = new ReachVerb.Order("Play | 3 | Gift, Offer | Loading");
        private string _data;

        [SetUp] public void Begin() => _data = "";

        private AgentVerbResult Look(double at, string cover, bool there = true) => ReachVerb.Judge(s_Order, there, cover, at, ref _data);

        [Test]
        public void TheOrderIsRead()
        {
            Assert.AreEqual("Play", s_Order.Button);
            CollectionAssert.AreEqual(new[] { "Gift", "Offer" }, s_Order.Known);
            Assert.AreEqual(3, new ReachVerb.Order("Play").Quiet);
        }

        [Test]
        public void FreeForAWhile_IsFree()
        {
            Assert.IsFalse(Look(1, null).Done);
            Assert.IsFalse(Look(3.9, null).Done);
            Assert.IsTrue(Look(4, null).Ok);
        }

        [Test]
        public void APopupThatOpensLater_IsStillFound()
        {
            Look(1, null);
            Assert.IsFalse(Look(3, "UI/Gift_Screen").Done);
            var result = Look(4.1, "UI/Gift_Screen");
            Assert.IsTrue(result.Done && !result.Ok);
            Assert.AreEqual("covered by UI/Gift_Screen", result.Text);
        }

        [Test]
        public void SomethingUnknown_GetsTimeToGoByItself()
        {
            Look(1, "UI/Intro");
            Assert.IsFalse(Look(10, "UI/Intro").Done);
            Assert.IsTrue(Look(11, "UI/Intro").Done);
        }

        [Test]
        public void ALoadingScreen_IsWaitedFor()
        {
            Look(1, "Loading/Bar");
            Assert.IsFalse(Look(60, "Loading/Bar").Done);
            Look(61, null);
            Assert.IsTrue(Look(64, null).Ok);
        }

        [Test]
        public void AButtonThatNeverComes_IsNamed()
        {
            Look(1, null, there: false);
            StringAssert.Contains("no active object named Play", Look(181, null, there: false).Text);
        }
    }
}

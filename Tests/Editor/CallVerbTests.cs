using System.Reflection;
using NUnit.Framework;
using UtilityTools.AIConsole;

namespace UtilityTools.Tests
{
    public static class CallVerbFixture
    {
        public static string Hello() => "hi";
        public static void Quiet() { }
        public static void NeedsArgument(int value) { }
    }

    public class CallVerbTests
    {
        private static readonly Assembly[] Here = { typeof(CallVerbFixture).Assembly };

        [Test]
        public void ResolvesAStaticMethodWithoutParameters()
        {
            var method = CallVerb.Resolve(Here, "UtilityTools.Tests.CallVerbFixture.Hello", out string problem);
            Assert.IsNotNull(method, problem);
            Assert.AreEqual("hi", method.Invoke(null, null));
            Assert.IsNotNull(CallVerb.Resolve(Here, "UtilityTools.Tests.CallVerbFixture.Quiet", out _));
        }

        [Test]
        public void RefusesAMethodThatNeedsParameters()
        {
            Assert.IsNull(CallVerb.Resolve(Here, "UtilityTools.Tests.CallVerbFixture.NeedsArgument", out string problem));
            StringAssert.Contains("without parameters", problem);
        }

        [TestCase("")]
        [TestCase("NoDot")]
        [TestCase(".Method")]
        [TestCase("Type.")]
        public void ExplainsTheUsageForMalformedTargets(string target)
        {
            Assert.IsNull(CallVerb.Resolve(Here, target, out string problem));
            StringAssert.Contains("usage: call", problem);
        }

        [Test]
        public void RefusesTypesOutsideTheGivenAssemblies()
        {
            Assert.IsNull(CallVerb.Resolve(Here, "System.GC.Collect", out string problem));
            StringAssert.Contains("no type", problem);
        }

        [Test]
        public void NeedsTheLeaseBecauseItChangesTheEditor()
        {
            Assert.IsFalse(new CallVerb().ReadOnly);
            Assert.IsTrue(AgentLease.NeedsLease("call") || !AgentVerbs.TryGet("call", out _));
        }
    }
}

#if !(UTILITYTOOLS_UGUI && DOTWEEN)
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UtilityTools.AIConsole;
using UtilityTools.Workflow;

namespace UtilityTools.Tests
{
    public class MotionNeedsTests
    {
        [TestCase("ui.build a b")]
        [TestCase("motion.build a b")]
        [TestCase("ui.shot a b")]
        public void TheAnimationCommandsSayWhatIsMissing(string command)
        {
            LogAssert.Expect(LogType.Exception, new Regex(Regex.Escape(MotionNeeds.Missing().Split('.')[0])));
            var result = new RunVerb().Start(new AgentVerbCall(command, "test", "test", 1, System.DateTime.UtcNow, null));
            Assert.IsFalse(result.Ok);
            StringAssert.Contains(MotionNeeds.Missing().Split('.')[0], result.Text);
#if !UTILITYTOOLS_UGUI
            StringAssert.Contains("com.unity.ugui", MotionNeeds.Missing());
#else
            StringAssert.Contains("Setup DOTween", MotionNeeds.Missing());
#endif
        }
    }
}
#endif

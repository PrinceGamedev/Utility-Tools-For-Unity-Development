using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UtilityTools.AIConsole;

namespace UtilityTools.Tests
{
    /// <summary>history.jsonl is what a look back at a day uses: the answers themselves are short and deleted after a day.</summary>
    public class RequestHistoryTests
    {
        private static readonly DateTime Written = new DateTime(2026, 12, 25, 10, 12, 1, DateTimeKind.Utc);

        [Serializable] private class Row
        {
            public int batch, commands, failed;
            public string t, agent, request, written, picked_up;
            public float wait_s, run_s;
            public List<Cmd> cmds;
        }

        [Serializable] private class Cmd { public string c; public float s; public bool failed; }

        private static Row Parse(params RequestHistory.Entry[] commands) => JsonUtility.FromJson<Row>(RequestHistory.Line(
            70, "daily-lead", "daily-lead_1.txt", Written.Ticks, Written.AddSeconds(450.6).Ticks, Written.AddSeconds(458.8).Ticks, commands));

        [Test]
        public void KeepsWhenARequestWasWrittenPickedUpAndAnswered()
        {
            var row = Parse(new RequestHistory.Entry("refresh", true, TimeSpan.FromSeconds(2.5).Ticks));
            Assert.AreEqual(70, row.batch);
            Assert.AreEqual("daily-lead", row.agent);
            StringAssert.StartsWith("2026-12-25T10:12:01", row.written);
            StringAssert.StartsWith("2026-12-25T10:19:31", row.picked_up);
            StringAssert.StartsWith("2026-12-25T10:19:39", row.t);
            Assert.AreEqual(450.6f, row.wait_s, 0.01f);
            Assert.AreEqual(8.2f, row.run_s, 0.01f);
        }

        [Test]
        public void KeepsEachCommandsTimeAndFailure()
        {
            var row = Parse(new RequestHistory.Entry("refresh", true, TimeSpan.FromSeconds(2.5).Ticks),
                new RequestHistory.Entry("tell all \"hi\" C:\\a\n", false, 0));
            Assert.AreEqual(2, row.commands);
            Assert.AreEqual(1, row.failed);
            Assert.AreEqual(2.5f, row.cmds[0].s, 0.01f);
            Assert.IsFalse(row.cmds[0].failed);
            Assert.AreEqual("tell all \"hi\" C:\\a ", row.cmds[1].c);
            Assert.IsTrue(row.cmds[1].failed);
        }

        [Test]
        public void IsAlwaysOneLine() =>
            Assert.AreEqual(-1, RequestHistory.Line(1, "a", "a_1.txt", 0, 0, 0, new[] { new RequestHistory.Entry("x\ny", true, 0) }).IndexOf('\n'));
    }
}

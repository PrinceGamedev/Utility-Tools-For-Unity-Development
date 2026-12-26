using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UtilityTools.AIConsole;

namespace UtilityTools.Tests
{
    /// <summary>What an agent reads when the project method it called with <c>run</c> or <c>call</c> throws.</summary>
    public class ProjectMethodTests
    {
        private sealed class Thrown : Exception
        {
            public Thrown(string message, string stack, Exception inner = null) : base(message, inner) => StackTrace = stack;
            public override string StackTrace { get; }
        }

        // Takes the log instead of Unity's console, so a passing run leaves no error behind for agents to read.
        private sealed class LogCatcher : ILogHandler, IDisposable
        {
            private readonly ILogHandler _before = Debug.unityLogger.logHandler;
            public Exception Logged;
            public LogCatcher() => Debug.unityLogger.logHandler = this;
            public void LogException(Exception exception, UnityEngine.Object context) => Logged = exception;
            public void LogFormat(LogType type, UnityEngine.Object context, string format, params object[] args) =>
                _before.LogFormat(type, context, format, args);
            public void Dispose() => Debug.unityLogger.logHandler = _before;
        }

        private static string Fail() => throw new InvalidOperationException("level data missing");
        private static string Echo(string text) => text;
        private static void Quiet() { }

        private static MethodInfo Method(string name) =>
            typeof(ProjectMethodTests).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic);

        [Test]
        public void TheRealExceptionIsReportedAndLogged()
        {
            using var log = new LogCatcher();
            var result = ProjectMethod.Call(Method(nameof(Fail)));
            Assert.IsInstanceOf<InvalidOperationException>(log.Logged);
            Assert.IsTrue(result.Done);
            Assert.IsFalse(result.Ok);
            StringAssert.StartsWith("InvalidOperationException: level data missing", result.Text);
        }

        [Test]
        public void ReturnValuesAreTheResult_OkWhenThereIsNone()
        {
            Assert.AreEqual("a b", ProjectMethod.Call(Method(nameof(Echo)), "a b").Text);
            Assert.AreEqual("ok", ProjectMethod.Call(Method(nameof(Quiet))).Text);
        }

        [Test]
        public void SaysWhatTheMethodLogged_BecauseOkAloneHidesARefusal()
        {
            var entries = new[]
            {
                new ConsoleEntry { id = 4, kind = EntryKind.Warning, message = "from before" },
                new ConsoleEntry { id = 5, kind = EntryKind.Log, message = "info" },
                new ConsoleEntry { id = 6, kind = EntryKind.Warning, message = "stop Play Mode first\nsecond line" },
                new ConsoleEntry { id = 7, kind = EntryKind.Error, message = "no scene" }
            };
            Assert.AreEqual(" — logged warning: stop Play Mode first; error: no scene", ProjectMethod.Problems(entries, 4));
            Assert.AreEqual("", ProjectMethod.Problems(entries, 7));
        }

        [Test]
        public void NamesTheFirstProjectFrame_NotTheEngineOne()
        {
            var e = new Thrown("no name",
                "  at UnityEngine.Object.get_name () [0x00001] in /build/Object.cs:9\n" +
                "  at Game.Grid.Build (System.Int32 n) [0x00001] in Assets/Game/Grid.cs:42\n" +
                "  at Game.Menu.Open () [0x00001] in Assets/Game/Menu.cs:7");
            Assert.AreEqual("Thrown: no name (Assets/Game/Grid.cs:42 Grid.Build)", ProjectMethod.Describe(e));
        }

        [Test]
        public void AWrappedException_NamesTheCauseAndItsLine()
        {
            var cause = new Thrown("no name", "  at Game.Grid.Build () [0x00001] in Assets/Game/Grid.cs:42");
            var e = new Thrown("building failed", "  at Game.Menu.Open () [0x00001] in Assets/Game/Menu.cs:7", cause);
            Assert.AreEqual("Thrown: building failed — caused by Thrown: no name (Assets/Game/Grid.cs:42 Grid.Build)",
                ProjectMethod.Describe(e));
        }

        [Test]
        public void WithoutAProjectFrame_OnlyTheMessage()
        {
            Assert.AreEqual("Thrown: odd", ProjectMethod.Describe(new Thrown("odd", null)));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void LongMultiLineMessages_LeaveRoomForTheLine(bool wrapped)
        {
            string message = new string('x', 900) + "\nmore";
            Exception e = new Thrown(message, "  at Game.Grid.Build () [0x00001] in Assets/Game/Grid.cs:42");
            if (wrapped) e = new Thrown(message, null, e);
            string text = ProjectMethod.Describe(e);
            StringAssert.EndsWith("(Assets/Game/Grid.cs:42 Grid.Build)", text);
            Assert.IsFalse(AgentQueue.NeedsOutputFile(text));
        }
    }

    /// <summary>The status at the end of a command answer when nothing is wrong.</summary>
    public class ShortStatusTests
    {
        [Test]
        public void NothingToReport_OnlyStateAndMode()
        {
            Assert.AreEqual("state=ok mode=edit\n", AIFormat.ShortStatus("edit", 0, 0, null, ""));
        }

        [Test]
        public void WhatAnAgentActsOn_IsAdded()
        {
            var lease = new LeaseInfo { agent = "ui-4821", expires = "2026-10-28T12:10:00.000Z" };
            Assert.AreEqual(
                "state=ok mode=play warnings=3 queue=2 lease=ui-4821 lease_until=2026-10-28T12:10:00.000Z keys=1 agents=2\n",
                AIFormat.ShortStatus("play", 3, 2, lease, " keys=1 agents=2"));
        }
    }
}

using System.Collections.Generic;
using NUnit.Framework;
using UtilityTools.AIConsole;

namespace UtilityTools.Tests
{
    public class CompileIssueTests
    {
        private static ConsoleEntry Warning(string file, string assembly) => new ConsoleEntry
        {
            kind = EntryKind.CompileWarning,
            file = file,
            line = 1,
            message = file + "(1,1): warning CS0162: Unreachable code detected",
            assembly = assembly
        };

        [Test]
        public void Keep_OnlyMessagesOfAssembliesThatWereNotRebuilt()
        {
            var game = Warning("Assets/Game.cs", "Assembly-CSharp");
            var tool = Warning("Packages/x/Tool.cs", "UtilityTools.Editor");
            var kept = ConsoleStore.KeepCompileIssues(new[] { game, tool }, new HashSet<string> { "UtilityTools.Editor" }, null, null);

            Assert.AreEqual(1, kept.Count);
            Assert.AreEqual("Assets/Game.cs", kept[0].file);
        }

        [Test]
        public void Keep_UsesTheLookupForMessagesWithoutAnAssembly_AndDropsUnknownOnes()
        {
            var known = Warning("Assets/Game.cs", null);
            var unknown = Warning("Assets/Gone.cs", null);
            var kept = ConsoleStore.KeepCompileIssues(new[] { known, unknown }, new HashSet<string>(),
                e => e.file == "Assets/Game.cs" ? "Assembly-CSharp" : null, null);

            Assert.AreEqual(1, kept.Count);
            Assert.AreEqual("Assembly-CSharp", kept[0].assembly, "the looked-up assembly is remembered");
        }

        [Test]
        public void Keep_DropsMessagesWhoseFileIsGone()
        {
            var deleted = Warning("Assets/Deleted.cs", "Assembly-CSharp");
            var kept = ConsoleStore.KeepCompileIssues(new[] { deleted }, new HashSet<string>(), null, f => false);
            Assert.AreEqual(0, kept.Count);
        }

        [Test]
        public void UnityConsole_CanBeRead()
        {
            // Recovering compile errors at Editor start reads Unity's Console through an internal API.
            Assert.IsTrue(ConsoleCapture.TryReadUnityConsole(out var lines),
                "UnityEditor.LogEntries changed in this Unity version");
            Assert.IsNotNull(lines);
        }

        [Test]
        public void AddCompilerLines_AddsOnlyCompilerMessages_Once()
        {
            var saved = new List<ConsoleEntry>(ConsoleStore.CompileIssues);
            ConsoleStore.ClearCompileIssues();
            ConsoleStore.ForgetDismissedCompileIssues();
            try
            {
                var lines = new[]
                {
                    @"Assets\Editor\Tool.cs(122,58): error CS1010: Newline in constant",
                    "Assets/Game.cs(3,1): warning CS0162: Unreachable code detected",
                    "Hello from a plain log",
                    "",
                    null
                };

                Assert.AreEqual(2, ConsoleCapture.AddCompilerLines(lines));
                Assert.AreEqual(1, ConsoleStore.CompileErrorCount);
                var error = ConsoleStore.CompileIssues[0];
                Assert.AreEqual(EntryKind.CompileError, error.kind);
                Assert.AreEqual("Assets/Editor/Tool.cs", error.file);
                Assert.AreEqual(122, error.line);
                Assert.AreEqual(58, error.column);
                StringAssert.Contains("Newline in constant", error.message);

                Assert.AreEqual(0, ConsoleCapture.AddCompilerLines(lines), "known messages aren't added again");
                Assert.AreEqual(2, ConsoleStore.CompileIssues.Count);
            }
            finally
            {
                ConsoleStore.SetCompileIssues(saved);
                ConsoleStore.ForgetDismissedCompileIssues();
            }
        }

        private static List<ConsoleEntry> CompileErrors(int count)
        {
            var list = new List<ConsoleEntry>();
            for (int i = 0; i < count; i++)
                list.Add(new ConsoleEntry
                {
                    kind = EntryKind.CompileError, file = "Assets/Broken.cs", line = i + 1, column = 5,
                    message = $"Assets/Broken.cs({i + 1},5): error CS0103: The name 'Missing{i}' does not exist"
                });
            return list;
        }

        // Found by the token benchmark: with 20 compile errors errors.md listed only the first 10 ("Groups in errors.md").
        [Test]
        public void IssuesDigest_ListsEveryCompileError_NotOnlyTheGroupLimit()
        {
            var saved = new List<ConsoleEntry>(ConsoleStore.CompileIssues);
            try
            {
                ConsoleStore.SetCompileIssues(CompileErrors(25));
                string digest = AIFormat.IssuesDigest(topGroups: 10, userFrames: 3);

                StringAssert.Contains("## Compile errors (25)", digest);
                for (int i = 0; i < 25; i++) StringAssert.Contains($"'Missing{i}'", digest);
                StringAssert.DoesNotContain(" more: search session.jsonl", digest);
            }
            finally
            {
                ConsoleStore.SetCompileIssues(saved);
                ConsoleStore.ForgetDismissedCompileIssues();
            }
        }

        [Test]
        public void IssuesDigest_CapsAFloodOfCompileErrors_AndSaysHowManyMore()
        {
            var saved = new List<ConsoleEntry>(ConsoleStore.CompileIssues);
            try
            {
                int total = AIFormat.MaxCompileErrorsListed + 5;
                ConsoleStore.SetCompileIssues(CompileErrors(total));
                string digest = AIFormat.IssuesDigest(topGroups: 10, userFrames: 3);

                StringAssert.Contains($"## Compile errors ({total})", digest);
                StringAssert.Contains($"'Missing{AIFormat.MaxCompileErrorsListed - 1}'", digest);
                StringAssert.DoesNotContain($"'Missing{AIFormat.MaxCompileErrorsListed}'", digest);
                StringAssert.Contains("- … 5 more: search session.jsonl for \"k\":\"compile-error\"", digest);
            }
            finally
            {
                ConsoleStore.SetCompileIssues(saved);
                ConsoleStore.ForgetDismissedCompileIssues();
            }
        }

        [TestCase("Library/ScriptAssemblies/Assembly-CSharp.dll", "Assembly-CSharp")]
        [TestCase("UtilityTools.Editor.dll", "UtilityTools.Editor")]
        [TestCase("Game", "Game")]
        [TestCase("", null)]
        public void AssemblyKey(string input, string expected) => Assert.AreEqual(expected, StackTraceParser.AssemblyKey(input));
    }
}

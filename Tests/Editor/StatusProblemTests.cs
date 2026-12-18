using System.Collections.Generic;
using NUnit.Framework;
using UtilityTools.AIConsole;

namespace UtilityTools.Tests
{
    /// <summary>The short error lines under the status line (and so under every command answer).</summary>
    public class StatusProblemTests
    {
        private static ConsoleEntry Compile(int line) => new ConsoleEntry
        {
            kind = EntryKind.CompileError, file = "Assets/Grid.cs", line = line, column = 5,
            message = $"Assets/Grid.cs({line},5): error CS0103: The name 'Missing{line}' does not exist in the current context"
        };

        private static EntryGroup Group(int id, int count, string message, string stack = null) => new EntryGroup
        {
            Count = count,
            Latest = new ConsoleEntry { id = id, kind = EntryKind.Error, message = message, stackTrace = stack ?? "" }
        };

        [Test]
        public void NothingWrong_NoLines()
        {
            Assert.AreEqual("", AIFormat.ProblemLines(new List<ConsoleEntry>(), new List<EntryGroup>()));
        }

        [Test]
        public void CompileErrors_OneShortLineEach_WithFileLineColumn()
        {
            string lines = AIFormat.ProblemLines(new List<ConsoleEntry> { Compile(12) }, new List<EntryGroup>());
            Assert.AreEqual("- Assets/Grid.cs:12:5 error CS0103: The name 'Missing12' does not exist in the current context\n", lines);
        }

        [Test]
        public void ErrorGroups_NewestFirst_WithRepeatsAndProjectFrame()
        {
            var groups = new List<EntryGroup>
            {
                Group(5, 1, "old problem"),
                Group(9, 3, "LevelLoader: level data missing\nsecond line",
                    "LevelLoader:Load (int) (at Assets/Game/LevelLoader.cs:33)\nUnityEngine.Debug:LogError (object)")
            };

            string lines = AIFormat.ProblemLines(new List<ConsoleEntry>(), groups);

            var split = lines.TrimEnd('\n').Split('\n');
            Assert.AreEqual(2, split.Length);
            StringAssert.StartsWith("- error ×3 LevelLoader: level data missing", split[0]);
            StringAssert.Contains("Assets/Game/LevelLoader.cs:33", split[0]);
            StringAssert.DoesNotContain("second line", lines);
            Assert.AreEqual("- error old problem", split[1]);
        }

        [Test]
        public void TooMany_AreCapped_AndTheLastLineSaysHowManyMore()
        {
            var compile = new List<ConsoleEntry>();
            for (int i = 1; i <= AIFormat.StatusCompileLines + 4; i++) compile.Add(Compile(i));
            var groups = new List<EntryGroup>();
            for (int i = 1; i <= AIFormat.StatusGroupLines + 1; i++) groups.Add(Group(100 + i, 1, "problem " + i));

            string lines = AIFormat.ProblemLines(compile, groups);

            Assert.AreEqual(AIFormat.StatusCompileLines + AIFormat.StatusGroupLines + 1, lines.TrimEnd('\n').Split('\n').Length);
            StringAssert.EndsWith("- … 4 more compile errors, 1 more error group in errors.md\n", lines);
            StringAssert.DoesNotContain("problem 1\n", lines, "the oldest group is the one left out");
        }

        [Test]
        public void LongMessages_AreClipped()
        {
            string lines = AIFormat.ProblemLines(new List<ConsoleEntry>(), new List<EntryGroup> { Group(1, 1, new string('x', 500)) });
            Assert.Less(lines.Length, 200);
            StringAssert.Contains("…", lines);
        }
    }
}

using NUnit.Framework;
using UtilityTools.AIConsole;

namespace UtilityTools.Tests
{
    public class AgentBlockTests
    {
        private static readonly string Block = AgentBlock.Build("Logs/AIConsole");

        [Test]
        public void Build_HasMarkersAndFolder()
        {
            StringAssert.StartsWith(AgentBlock.BeginPrefix, Block);
            StringAssert.EndsWith(AgentBlock.End + "\n", Block);
            StringAssert.Contains("`Logs/AIConsole/queue/<agent>_<n>.txt`", Block);
            StringAssert.DoesNotContain("\r", Block);
        }

        [Test]
        public void Build_SaysOnlyThisWorkflow_WhereItIsInstalled()
        {
            string with = AgentBlock.Build("Logs/AIConsole", workflow: true);
            StringAssert.Contains("only the Utility Tools workflow (mandatory)", with);
            StringAssert.Contains(AgentBlock.WorkflowIndex, with);
            StringAssert.DoesNotContain("\r", with);
            StringAssert.DoesNotContain("mandatory", Block);
            Assert.AreEqual(AgentFileState.Outdated, AgentBlock.StateOf(AgentBlock.Merge("# P\n", Block), with), "a project that gets the workflow gets the rule");
        }

        [Test]
        public void Build_UsesConfiguredFolder()
        {
            StringAssert.Contains("`Temp/Agent/queue/<agent>_<n>.txt`", AgentBlock.Build("Temp\\Agent\\"));
            StringAssert.Contains("f=Temp/Agent;", AgentBlock.Build("Temp/Agent"));
        }

        [Test]
        public void Build_SendsAgentsToTheirOwnQueueFile_NotTheSharedCommandsFile()
        {
            StringAssert.DoesNotContain("commands.txt", Block);
            StringAssert.Contains("never a shared one", Block);
        }

        [Test]
        public void Build_PollsFasterThanOncePerSecond()
        {
            StringAssert.Contains("sleep 0.2", Block);
            StringAssert.DoesNotContain("sleep 1;", Block);
        }

        [Test]
        public void Build_StaysWithinTheTokenBudget()
        {
            // Every agent session pays for this section. ~4 characters per token: keep it under ~800 tokens.
            Assert.Less(Block.Length, 3250, "the managed section grew; move detail to AI-README.md instead");
        }

        [Test]
        public void Build_TellsAgentsToReadOnlyTheSectionsTheyNeed()
        {
            StringAssert.Contains("## Reading project docs", Block);
            StringAssert.Contains("list its headings (`grep -n '^#' <file>`)", Block);
            StringAssert.Contains("its general rules plus the sections for your job", Block);
        }

        [Test]
        public void Readme_HasHeadings_SoAgentsCanReadOneSection()
        {
            string readme = AIFormat.Readme("Logs/AIConsole").Replace("\r\n", "\n");
            foreach (string title in new[] { "Driving the Editor", "Several agents", "Agents board", "Editor lease", "Logging in new code", "Keys", "When Unity stops answering" })
                StringAssert.Contains("\n## " + title, readme);
        }

        [Test]
        public void Merge_AppendsAfterExistingText_WithOneBlankLine()
        {
            string merged = AgentBlock.Merge("# Project\n\nRules.\n\n\n", Block);
            StringAssert.StartsWith("# Project\n\nRules.\n\n" + AgentBlock.BeginPrefix, merged);
            Assert.AreEqual(AgentFileState.Installed, AgentBlock.StateOf(merged, Block));
        }

        [Test]
        public void Merge_EmptyOrMissingFile_IsJustTheSection()
        {
            Assert.AreEqual(Block, AgentBlock.Merge("", Block));
            Assert.AreEqual(Block, AgentBlock.Merge(null, Block));
        }

        [Test]
        public void Merge_ReplacesOnlyTheSection_AndKeepsCrlf()
        {
            string old = AgentBlock.BeginPrefix + " v0 -->\r\nold text\r\n" + AgentBlock.End;
            string file = "# Top\r\n\r\n" + old + "\r\n\r\n## After\r\nkeep me\r\n";
            Assert.AreEqual(AgentFileState.Outdated, AgentBlock.StateOf(file, Block));

            string merged = AgentBlock.Merge(file, Block);
            StringAssert.StartsWith("# Top\r\n\r\n" + AgentBlock.BeginPrefix, merged);
            StringAssert.EndsWith(AgentBlock.End + "\r\n\r\n## After\r\nkeep me\r\n", merged);
            StringAssert.DoesNotContain("old text", merged);
            Assert.IsFalse(merged.Replace("\r\n", "").Contains("\n"), "mixed line endings");
            Assert.AreEqual(AgentFileState.Installed, AgentBlock.StateOf(merged, Block));
            Assert.AreEqual(merged, AgentBlock.Merge(merged, Block), "merging twice changes nothing");
        }

        [Test]
        public void StateOf_NoFileAndNotInstalled()
        {
            Assert.AreEqual(AgentFileState.NoFile, AgentBlock.StateOf(null, Block));
            Assert.AreEqual(AgentFileState.NotInstalled, AgentBlock.StateOf("# Notes\n", Block));
            Assert.AreEqual(AgentFileState.NotInstalled, AgentBlock.StateOf(AgentBlock.BeginPrefix + " but no end", Block),
                "a begin marker without an end is not treated as a section");
        }

        [Test]
        public void Remove_RestoresTheOriginalFile()
        {
            const string original = "# Project\n\nRules.\n";
            Assert.AreEqual(original, AgentBlock.Remove(AgentBlock.Merge(original, Block)));

            const string middle = "# Top\r\n\r\n## After\r\nkeep\r\n";
            string withSection = "# Top\r\n\r\n" + Block.Replace("\n", "\r\n") + "\r\n## After\r\nkeep\r\n";
            Assert.AreEqual(middle, AgentBlock.Remove(withSection));

            Assert.AreEqual("", AgentBlock.Remove(Block));
            Assert.AreEqual("no section\n", AgentBlock.Remove("no section\n"));
        }
    }

    public class CommandLineTests
    {
        [Test]
        public void Parse_VerbsArgsAndNoise()
        {
            var c = CommandLine.Parse("refresh\r\n\r\n// comment\n  `play`  \n/wait 5\n- mark Run 2: spawn\nASK Start level 3, then press Done\n");
            Assert.AreEqual(5, c.Count);
            Assert.AreEqual("refresh", c[0].Verb);
            Assert.AreEqual("play", c[1].Verb);
            Assert.AreEqual("wait", c[2].Verb);
            Assert.AreEqual("5", c[2].Arg);
            Assert.AreEqual("mark", c[3].Verb);
            Assert.AreEqual("Run 2: spawn", c[3].Arg);
            Assert.AreEqual("ask", c[4].Verb);
            Assert.AreEqual("Start level 3, then press Done", c[4].Arg);
        }

        [Test]
        public void Parse_EmptyInput()
        {
            Assert.AreEqual(0, CommandLine.Parse(null).Count);
            Assert.AreEqual(0, CommandLine.Parse("\n \n// only a comment\n").Count);
        }

        [TestCase("812", 812)]
        [TestCase("#812", 812)]
        [TestCase("id:7", 7)]
        [TestCase(" #12 ", 12)]
        [TestCase("abc", -1)]
        [TestCase("-3", -1)]
        [TestCase("", -1)]
        public void ParseId(string arg, int expected) => Assert.AreEqual(expected, CommandLine.ParseId(arg));

        [Test]
        public void Build_TellsAgentsToClaimBeforeChangingSharedFiles()
        {
            string block = AgentBlock.Build("Logs/AIConsole");
            StringAssert.Contains("`claim <path> … [for <min>] [why <task>]`", block);
            StringAssert.Contains("Holding keys, you can't wait for more", block);
        }

        [Test]
        public void Build_StopsWaitingWhenADialogBlocksUnity()
        {
            string Block = AgentBlock.Build("Logs/AIConsole");
            StringAssert.Contains("grep -q '^state=blocked' $f/status.txt && break", Block);
            StringAssert.Contains("`Logs/AIConsole/dialog.txt`", Block);
            StringAssert.Contains("press one only if they choose it", Block);
            StringAssert.Contains("suggest the permanent fix", Block);
            StringAssert.Contains("add a line `remember`", Block);
        }
    }
}

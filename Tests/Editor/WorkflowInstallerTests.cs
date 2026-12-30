using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UtilityTools.Workflow;

namespace UtilityTools.Tests
{
    public class WorkflowInstallerTests
    {
        private string m_Root, m_Source, m_Target;
        private WorkflowInstaller m_Installer;

        [SetUp]
        public void SetUp()
        {
            m_Root = Path.Combine(Path.GetTempPath(), "ut-workflow-" + System.Guid.NewGuid().ToString("N"));
            m_Source = Path.Combine(m_Root, "package");
            m_Target = Path.Combine(m_Root, "project", ".claude");
            Package("workflow/team.md", "team 1\n");
            Package("skills/a/SKILL.md", "skill 1\n");
            m_Installer = new WorkflowInstaller(m_Source, m_Target, "1.0.0");
        }

        [TearDown]
        public void TearDown() => Directory.Delete(m_Root, true);

        private void Package(string path, string text) => Write(m_Source, path, text);
        private void Project(string path, string text) => Write(m_Target, path, text);
        private string Read(string path) => File.ReadAllText(Path.Combine(m_Target, path));
        private bool Exists(string path) => File.Exists(Path.Combine(m_Target, path));

        private static void Write(string root, string path, string text)
        {
            string file = Path.Combine(root, path);
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, text);
        }

        [Test]
        public void Install_WritesEverything_AndASecondTimeNothing()
        {
            Assert.IsFalse(m_Installer.IsInstalled);
            CollectionAssert.AreEqual(new[] { "skills/a/SKILL.md", "workflow/team.md" }, m_Installer.Install(true).Written);
            Assert.IsTrue(m_Installer.IsInstalled);
            Assert.AreEqual("team 1\n", Read("workflow/team.md"));
            Assert.IsFalse(m_Installer.Install(true).Changed);
        }

        [Test]
        public void Update_ReplacesUneditedFiles_AndKeepsEditedOnes()
        {
            m_Installer.Install(true);
            Project("workflow/team.md", "my own team rules\n");
            Package("workflow/team.md", "team 2\n");
            Package("skills/a/SKILL.md", "skill 2\n");

            var report = m_Installer.Install(false);
            CollectionAssert.AreEqual(new[] { "skills/a/SKILL.md" }, report.Written);
            CollectionAssert.AreEqual(new[] { "workflow/team.md" }, report.Kept);
            Assert.AreEqual("my own team rules\n", Read("workflow/team.md"));
            Assert.AreEqual("skill 2\n", Read("skills/a/SKILL.md"));
        }

        [Test]
        public void AFileTheProjectAlreadyHad_IsNeverOverwrittenOrDeleted()
        {
            Project("skills/a/SKILL.md", "the project's own\n");
            CollectionAssert.Contains(m_Installer.Install(true).Kept, "skills/a/SKILL.md");
            m_Installer.Uninstall();
            Assert.AreEqual("the project's own\n", Read("skills/a/SKILL.md"));
        }

        [Test]
        public void AnIdenticalFileTheProjectAlreadyHad_StaysTheProjects()
        {
            Project("workflow/team.md", "team 1\n");
            m_Installer.Install(true);
            Package("workflow/team.md", "team 2\n");
            CollectionAssert.AreEqual(new[] { "workflow/team.md" }, m_Installer.Install(false).Kept);
            m_Installer.Uninstall();
            Assert.AreEqual("team 1\n", Read("workflow/team.md"));
        }

        [Test]
        public void LineEndingsChangedByGit_AreNotAnEdit()
        {
            m_Installer.Install(true);
            Project("workflow/team.md", "team 1\r\n");
            Package("workflow/team.md", "team 2\n");
            CollectionAssert.AreEqual(new[] { "workflow/team.md" }, m_Installer.Install(false).Written);
        }

        [Test]
        public void ADeletedFile_StaysDeletedOnAutoUpdate_AndComesBackOnRequest()
        {
            m_Installer.Install(true);
            File.Delete(Path.Combine(m_Target, "workflow/team.md"));
            m_Installer.Install(false);
            Assert.IsFalse(Exists("workflow/team.md"));
            m_Installer.Install(true);
            Assert.IsTrue(Exists("workflow/team.md"));
        }

        [Test]
        public void AFileThePackageDropped_IsRemovedUnlessEdited()
        {
            Package("agents/old.md", "old\n");
            Package("agents/edited.md", "old\n");
            m_Installer.Install(true);
            Project("agents/edited.md", "changed\n");
            File.Delete(Path.Combine(m_Source, "agents/old.md"));
            File.Delete(Path.Combine(m_Source, "agents/edited.md"));

            CollectionAssert.AreEqual(new[] { "agents/old.md" }, m_Installer.Install(false).Removed);
            Assert.IsFalse(Exists("agents/old.md"));
            Assert.AreEqual("changed\n", Read("agents/edited.md"));
        }

        [Test]
        public void Uninstall_LeavesTheGamesOwnFiles()
        {
            m_Installer.Install(true);
            Project("workflow/project.md", "facts\n");
            m_Installer.Uninstall();
            Assert.IsFalse(m_Installer.IsInstalled);
            Assert.IsFalse(Directory.Exists(Path.Combine(m_Target, "skills")), "empty folders are removed");
            Assert.AreEqual("facts\n", Read("workflow/project.md"));
        }

        [Test]
        public void ARecordThatPointsOutsideTheFolder_DeletesNothingThere()
        {
            m_Installer.Install(true);
            string outside = Path.Combine(m_Root, "project", "precious.txt");
            File.WriteAllText(outside, "team 1\n");
            string record = Path.Combine(m_Target, WorkflowInstaller.RecordPath);
            File.WriteAllText(record, File.ReadAllText(record).Replace("workflow/team.md", "../precious.txt"));
            m_Installer.Uninstall();
            Assert.IsTrue(File.Exists(outside));
        }

        [Test]
        public void ADamagedRecord_KeepsEveryFileThatDiffers()
        {
            m_Installer.Install(true);
            Project(WorkflowInstaller.RecordPath, "<<<<<<< HEAD\n{");
            Package("workflow/team.md", "team 2\n");
            Assert.IsTrue(m_Installer.Uninstall().RecordWasDamaged);
            Assert.IsTrue(m_Installer.IsInstalled, "removing must not drop the record it could not read");

            var report = m_Installer.Install(true);
            Assert.IsTrue(report.RecordWasDamaged);
            CollectionAssert.AreEqual(new[] { "workflow/team.md" }, report.Kept);

            Package("skills/a/SKILL.md", "skill 2\n");
            CollectionAssert.AreEqual(new[] { "skills/a/SKILL.md" }, m_Installer.Install(false).Written, "unedited files are updated again");
        }
    }

    /// <summary>The files that ship in the package: every command and agent must load, and name only files that exist.</summary>
    public class WorkflowContentTests
    {
        private static string Folder()
        {
            var info = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(WorkflowInstaller).Assembly);
            if (info == null) Assert.Ignore("Package installed outside Packages/ (copied into Assets/).");
            return Path.Combine(info.resolvedPath, "Workflow~");
        }

        private static string[] Markdown() => Directory.GetFiles(Folder(), "*.md", SearchOption.AllDirectories);

        [Test]
        public void EveryCommandAndAgentHasItsNameAndDescription()
        {
            foreach (string file in Markdown().Where(f => f.Contains("agents") || f.EndsWith("SKILL.md")))
            {
                string text = File.ReadAllText(file).Replace("\r\n", "\n");
                string name = file.EndsWith("SKILL.md") ? new DirectoryInfo(Path.GetDirectoryName(file)).Name : Path.GetFileNameWithoutExtension(file);
                StringAssert.StartsWith("---\nname: " + name + "\ndescription: ", text, file);
                Assert.Less(Regex.Match(text, "description: (.*)").Groups[1].Length, 600, file + ": every session pays for descriptions");
            }
        }

        [Test]
        public void EveryAgentHasAHardLimit_AndTheReviewerHasNoEditTools()
        {
            foreach (string file in Directory.GetFiles(Path.Combine(Folder(), "agents")))
            {
                string text = File.ReadAllText(file);
                StringAssert.IsMatch(@"maxTurns: \d+", text, file);
                StringAssert.IsMatch("model: (sonnet|opus)", text, file);
            }

            string tools = Regex.Match(File.ReadAllText(Path.Combine(Folder(), "agents", "team-outside-reviewer.md")), "tools: (.*)").Groups[1].Value;
            StringAssert.DoesNotContain("Edit", tools);
            StringAssert.DoesNotContain("Write", tools);
        }

        [Test]
        public void EveryWorkflowFileThatIsNamedExists()
        {
            var ownedByTheGame = new[] { "project.md", "game-rules.md", "to-share.md" };
            foreach (string file in Markdown())
                foreach (Match m in Regex.Matches(File.ReadAllText(file), @"\.claude/((?:workflow|skills)/[\w./-]+\.(?:md|py))"))
                    if (!ownedByTheGame.Contains(Path.GetFileName(m.Groups[1].Value)) && !m.Value.Contains("/lessons/"))
                        Assert.IsTrue(File.Exists(Path.Combine(Folder(), m.Groups[1].Value)), file + " names " + m.Value);
        }
    }
}

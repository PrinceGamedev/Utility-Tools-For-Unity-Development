using System;
using System.IO;
using System.Threading;
using NUnit.Framework;
using UtilityTools.AIConsole;

namespace UtilityTools.Tests
{
    public class WriteAtomicTests
    {
        private string m_Dir;

        [SetUp]
        public void SetUp()
        {
            m_Dir = Path.Combine(Path.GetTempPath(), "utilitytools-atomic-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(m_Dir);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(m_Dir)) Directory.Delete(m_Dir, true);
        }

        [Test]
        public void ReplacesAnExistingFile_AndLeavesNoTempFile()
        {
            string path = Path.Combine(m_Dir, "results.txt");
            File.WriteAllText(path, "state=running");

            AIBridge.WriteAtomic(path, "state=done");

            Assert.AreEqual("state=done", File.ReadAllText(path));
            Assert.IsFalse(File.Exists(path + ".tmp"));
        }

        [Test]
        public void WaitsForAReaderInsteadOfLosingTheFinalAnswer()
        {
            // An agent polling results.txt holds it open for a moment. On Windows that blocks the swap, which used
            // to leave the answer stuck at "running" for good.
            string path = Path.Combine(m_Dir, "results.txt");
            File.WriteAllText(path, "state=running");

            var reader = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var release = new Thread(() =>
            {
                Thread.Sleep(80);
                reader.Dispose();
            });
            release.Start();

            AIBridge.WriteAtomic(path, "state=done");
            release.Join();

            Assert.AreEqual("state=done", File.ReadAllText(path));
        }
    }
}

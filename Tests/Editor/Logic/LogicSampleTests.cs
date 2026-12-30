using System.IO;
using System.Linq;
using NUnit.Framework;

namespace UtilityTools.Tests
{
    public class LogicSampleTests
    {
        /// <summary>The page is compared with the same file (Tests~/test_logic.py), so logic behaves the same in both.</summary>
        [Test]
        public void UnityStillAnswersAsThePageDoes()
        {
            string file = Path.Combine(UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(LogicSampleTests).Assembly).resolvedPath, "Tests~/logic/expected.txt");
            var made = LogicSample.Run().Select(l => l.Replace("\\", "\\\\").Replace("\n", "\\n")).ToArray();
            if (!File.Exists(file)) File.WriteAllText(file, string.Join("\n", made) + "\n");
            CollectionAssert.AreEqual(File.ReadAllText(file).TrimEnd().Replace("\r", "").Split('\n'), made);
        }
    }
}

using System;
using NUnit.Framework;
using UtilityTools.AIConsole;

namespace UtilityTools.Tests
{
    public class AssetMergeTests
    {
        private const string Base =
            "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n" +
            "--- !u!1 &100\nGameObject:\n  m_Name: Screens\n  m_IsActive: 1\n" +
            "--- !u!224 &101\nRectTransform:\n  m_GameObject: {fileID: 100}\n  m_Father: {fileID: 0}\n" +
            "--- !u!1 &200\nGameObject:\n  m_Name: Win\n  m_IsActive: 1\n" +
            "--- !u!224 &201\nRectTransform:\n  m_GameObject: {fileID: 200}\n  m_Father: {fileID: 101}\n" +
            "--- !u!114 &202\nMonoBehaviour:\n  m_GameObject: {fileID: 200}\n  m_Text: Win old\n  m_Target: {fileID: 0}\n" +
            "--- !u!1 &300\nGameObject:\n  m_Name: Lose\n  m_IsActive: 1\n" +
            "--- !u!224 &301\nRectTransform:\n  m_GameObject: {fileID: 300}\n  m_Father: {fileID: 101}\n" +
            "--- !u!114 &302\nMonoBehaviour:\n  m_GameObject: {fileID: 300}\n  m_Text: Lose old\n" +
            "--- !u!1 &310\nGameObject:\n  m_Name: Title\n  m_IsActive: 1\n" +
            "--- !u!224 &311\nRectTransform:\n  m_GameObject: {fileID: 310}\n  m_Father: {fileID: 301}\n";

        private static bool OthersOwn(string path) => path == "Screens/Lose" || path.StartsWith("Screens/Lose/");

        private Func<string, string> m_NameOf;
        [SetUp] public void SetUp() { m_NameOf = AssetDiff.NameOf; AssetDiff.NameOf = _ => null; }
        [TearDown] public void TearDown() => AssetDiff.NameOf = m_NameOf;

        private static string Current => Base.Replace("m_Text: Lose old", "m_Text: Lose by Y")
            + "--- !u!1 &400\nGameObject:\n  m_Name: Badge\n  m_IsActive: 1\n--- !u!224 &401\nRectTransform:\n  m_GameObject: {fileID: 400}\n  m_Father: {fileID: 301}\n";
        private static string SavedFromOldCopy => Base.Replace("m_Text: Win old", "m_Text: Win by X");

        [Test]
        public void AnOldCopy_IsMerged_KeepingBothAgentsChanges()
        {
            Assert.IsTrue(AssetDiff.TryMerge(Base, Current, SavedFromOldCopy, OthersOwn, out string merged, out string problem), problem);
            StringAssert.StartsWith("%YAML", merged);
            StringAssert.Contains("Win by X", merged);
            StringAssert.Contains("Lose by Y", merged);
            StringAssert.Contains("m_Name: Badge", merged);
            Assert.IsTrue(AssetDiff.Diff(Current, merged).TrueForAll(c => c.Path.StartsWith("Screens/Win")), "only the saver's part changed");
        }

        [Test]
        public void TheSameObjectChangedByBoth_IsNotMerged()
        {
            string both = Current.Replace("m_Text: Win old", "m_Text: Win by Y");
            Assert.IsFalse(AssetDiff.TryMerge(Base, both, SavedFromOldCopy, OthersOwn, out _, out string problem));
            StringAssert.Contains("both by you and by someone else", problem);
        }

        [Test]
        public void ChangingSomeoneElsesPart_IsNotMerged()
        {
            string intoLose = SavedFromOldCopy.Replace("m_Text: Lose old", "m_Text: Lose by X");
            Assert.IsFalse(AssetDiff.TryMerge(Base, Base, intoLose, OthersOwn, out _, out string problem));
            StringAssert.Contains("belongs to a part", problem);
        }

        [Test]
        public void PointingAtAnObjectSomeoneRemoved_IsNotMerged()
        {
            string removedTitle = Base.Replace("--- !u!1 &310\nGameObject:\n  m_Name: Title\n  m_IsActive: 1\n--- !u!224 &311\nRectTransform:\n  m_GameObject: {fileID: 310}\n  m_Father: {fileID: 301}\n", "");
            string pointsAtTitle = Base.Replace("m_Target: {fileID: 0}", "m_Target: {fileID: 310}");
            Assert.IsFalse(AssetDiff.TryMerge(Base, removedTitle, pointsAtTitle, OthersOwn, out _, out string problem));
            StringAssert.Contains("someone else removed", problem);
        }

        [Test]
        public void LineEndings_DoNotStopAMerge()
        {
            Assert.IsTrue(AssetDiff.TryMerge(Base, Current.Replace("\n", "\r\n"), SavedFromOldCopy, OthersOwn, out _, out string problem), problem);
        }
    }
}

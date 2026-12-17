using System;
using System.Linq;
using NUnit.Framework;
using UtilityTools.AIConsole;

namespace UtilityTools.Tests
{
    public class KeyEnforcementTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 12, 17, 10, 0, 0, DateTimeKind.Utc);
        private const string Scene = "Assets/Scenes/Home.unity";
        private const string Ui = "Assets/UI/Screens.prefab";

        private static KeyState Held(params (string agent, string resource)[] keys)
        {
            var s = new KeyState();
            foreach (var (agent, resource) in keys)
                Assert.AreEqual(ClaimOutcome.Granted, ResourceKeys.Claim(s, agent, new[] { resource }, 10, "task", T0, out string text), text);
            return s;
        }

        [Test]
        public void ASaveOfWhatAnotherAgentHolds_IsRefused()
        {
            var s = Held(("A", Scene));
            Assert.AreEqual(SaveVerdict.Refuse, KeyEnforcement.Decide(s, "B", Scene, null, null, T0, out string reason));
            StringAssert.Contains("held by A (task)", reason);
            Assert.AreEqual(SaveVerdict.Refuse, KeyEnforcement.Decide(s, KeyEnforcement.User, Scene, null, null, T0, out _), "the user too");
            Assert.AreEqual(SaveVerdict.Allow, KeyEnforcement.Decide(s, "A", Scene, null, null, T0, out _), "the holder may");
        }

        [Test]
        public void FoldersCoverTheirFiles_AndFreeFilesStayFree()
        {
            var s = Held(("A", "Assets/Scenes/"));
            Assert.AreEqual(SaveVerdict.Refuse, KeyEnforcement.Decide(s, "B", Scene, null, null, T0, out _));
            Assert.AreEqual(SaveVerdict.Allow, KeyEnforcement.Decide(s, "B", "Assets/Other/Menu.unity", null, null, T0, out _));
        }

        [Test]
        public void TwoAgentsWithTwoParts_MaySaveTheFile_WithAPartCheck()
        {
            var s = Held(("A", Ui + "#Main/Win"), ("B", Ui + "#Main/Lose"));
            Assert.AreEqual(SaveVerdict.AllowCheckParts, KeyEnforcement.Decide(s, "A", Ui, null, null, T0, out _));
            Assert.AreEqual(SaveVerdict.Refuse, KeyEnforcement.Decide(s, "C", Ui, null, null, T0, out string reason), "C holds no part");
            StringAssert.Contains("claim your own part", reason);
        }

        [Test]
        public void ASaveOverAnUnseenChange_IsRefused()
        {
            var s = Held(("A", Scene));
            Assert.AreEqual(SaveVerdict.Refuse, KeyEnforcement.Decide(s, "A", Scene, "new", "old", T0, out string reason));
            StringAssert.Contains("changes", reason);
            Assert.AreEqual(SaveVerdict.Allow, KeyEnforcement.Decide(s, "A", Scene, "same", "same", T0, out _));
        }

        [Test]
        public void ExpiredKeys_StopProtecting()
        {
            var s = Held(("A", Scene));
            Assert.AreEqual(SaveVerdict.Allow, KeyEnforcement.Decide(s, "B", Scene, null, null, T0.AddMinutes(11), out _));
        }

        [Test]
        public void PartCheck_FindsChangesInsideSomeoneElsesPart_Only()
        {
            var changes = new[]
            {
                new AssetChange { Kind = "added", Path = "Screens/Main/Win/Badge" },
                new AssetChange { Kind = "changed", Path = "Screens/Main/Lose/Title" },
                new AssetChange { Kind = "unity", Path = "Screens/Main/Lose" },
                new AssetChange { Kind = "changed", Path = "Screens/Main/Other" },
            };
            var hits = KeyEnforcement.IntoOthersParts(changes, Ui, new[] { "Main/Lose" }, new[] { "Main/Win" });
            Assert.AreEqual(1, hits.Count);
            Assert.AreEqual("Screens/Main/Lose/Title", hits[0].Path);
        }

        [Test]
        public void HashOf_IgnoresLineEndings()
        {
            Assert.AreEqual(KeyEnforcement.HashOf("a\nb\n"), KeyEnforcement.HashOf("a\r\nb\r\n"));
            Assert.AreNotEqual(KeyEnforcement.HashOf("a\nb\n"), KeyEnforcement.HashOf("a\nc\n"));
        }

        private const string Before =
            "%YAML 1.1\n" +
            "--- !u!1 &100\nGameObject:\n  m_Name: Screens\n  m_IsActive: 1\n" +
            "--- !u!224 &101\nRectTransform:\n  m_GameObject: {fileID: 100}\n  m_Children: []\n  m_Father: {fileID: 0}\n" +
            "--- !u!1 &200\nGameObject:\n  m_Name: Win\n  m_IsActive: 1\n" +
            "--- !u!224 &201\nRectTransform:\n  m_GameObject: {fileID: 200}\n  m_Father: {fileID: 101}\n  m_AnchoredPosition: {x: 0, y: 0}\n" +
            "--- !u!114 &202\nMonoBehaviour:\n  m_GameObject: {fileID: 200}\n  m_Enabled: 1\n  m_Text: Hi\n" +
            "--- !u!1 &300\nGameObject:\n  m_Name: Lose\n  m_IsActive: 1\n" +
            "--- !u!224 &301\nRectTransform:\n  m_GameObject: {fileID: 300}\n  m_Father: {fileID: 101}\n";

        [Test]
        public void Diff_ListsEachEdit_AndIgnoresLineEndings()
        {
            var nameOf = AssetDiff.NameOf;
            AssetDiff.NameOf = _ => null;
            try
            {
            string after = Before
                .Replace("m_Text: Hi", "m_Text: Hello\n  m_NewField: 3")
                .Replace("  m_Name: Lose\n  m_IsActive: 1", "  m_Name: Lose\n  m_IsActive: 0")
                + "--- !u!1 &400\nGameObject:\n  m_Name: Badge\n  m_IsActive: 1\n"
                + "--- !u!224 &401\nRectTransform:\n  m_GameObject: {fileID: 400}\n  m_Father: {fileID: 201}\n";

            var changes = AssetDiff.Diff(Before.Replace("\n", "\r\n"), after).Select(c => c.ToString()).ToList();
            CollectionAssert.Contains(changes, "added|Screens/Win/Badge");
            CollectionAssert.Contains(changes, "changed|Screens/Lose|turned off");
            CollectionAssert.Contains(changes, "changed|Screens/Win|MonoBehaviour: m_Text");
            CollectionAssert.Contains(changes, "unity|Screens/Win|MonoBehaviour fields written by Unity: m_NewField");
            Assert.AreEqual(4, changes.Count, string.Join("\n", changes));
            Assert.AreEqual(0, AssetDiff.Diff(Before.Replace("\n", "\r\n"), Before).Count, "line endings alone are no change");
            }
            finally
            {
                AssetDiff.NameOf = nameOf;
            }
        }

        [Test]
        public void Format_WritesASharedPathOnce()
        {
            var text = AssetDiff.Format(new[]
            {
                new AssetChange { Kind = "added", Path = "Screens/Main/Win/Badge" },
                new AssetChange { Kind = "changed", Path = "Screens/Main/Win/Title", Detail = "Text: m_Text" },
            });
            StringAssert.StartsWith("2 changes under Screens/Main/Win:", text);
            StringAssert.Contains("- added Badge", text);
            StringAssert.Contains("- changed Title — Text: m_Text", text);
        }
    }
}

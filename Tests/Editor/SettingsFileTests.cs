using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UtilityTools.AIConsole;

namespace UtilityTools.Tests
{
    /// <summary>
    /// In the first domain of a session Unity finds the class of a settings file only through its script link. Without it every
    /// setting had its default after Unity started, and dialogs open at startup were refused an answer.
    /// </summary>
    public class SettingsFileTests
    {
        private const string Guid = "0123456789abcdef0123456789abcdef";

        [Test]
        public void EverySettingsClassHasAScriptOfItsOwn()
        {
            foreach (var type in typeof(ConsoleProjectSettings).Assembly.GetTypes().Where(IsSettings))
            {
                var instance = (ScriptableObject)typeof(ScriptableSingleton<>).MakeGenericType(type).GetProperty("instance").GetValue(null);
                Assert.IsNotNull(MonoScript.FromScriptableObject(instance), type.Name + " must be in a file named " + type.Name + ".cs");
            }
        }

        private static bool IsSettings(Type type) => type.BaseType != null && type.BaseType.IsGenericType &&
                                                     type.BaseType.GetGenericTypeDefinition() == typeof(ScriptableSingleton<>);

        [Test]
        public void TheLinksPointToTheScripts()
        {
            Assert.AreEqual(ConsoleProjectSettings.ScriptGuid, GuidOf(ConsoleProjectSettings.instance));
            Assert.AreEqual(ConsoleUserSettings.ScriptGuid, GuidOf(ConsoleUserSettings.instance));
        }

        private static string GuidOf(ScriptableObject settings) =>
            AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(MonoScript.FromScriptableObject(settings)));

        [Test]
        public void AnOldFileGetsTheLink_AndKeepsEverythingElse()
        {
            const string old = "MonoBehaviour:\n  m_Script: {fileID: 0}\n  m_Name: \n  aiAllowDialogAnswers: 1\n";
            string linked = SettingsFile.WithLink(old, Guid);
            Assert.AreEqual("MonoBehaviour:\n  m_Script: {fileID: 11500000, guid: " + Guid + ", type: 3}\n  m_Name: \n  aiAllowDialogAnswers: 1\n", linked);
            Assert.AreEqual(linked, SettingsFile.WithLink(linked, Guid), "a linked file is left alone");
        }

        [Test]
        public void ALinkThatLeadsNowhereIsNotWritten()
        {
            string file = Path.Combine(Path.GetTempPath(), "UtilityToolsSettingsFileTest.asset");
            try
            {
                File.WriteAllText(file, "m_Script: {fileID: 0}");
                SettingsFile.LinkScript(file, Guid);
                Assert.AreEqual("m_Script: {fileID: 0}", File.ReadAllText(file));
                SettingsFile.LinkScript(file, ConsoleProjectSettings.ScriptGuid);
                StringAssert.Contains(ConsoleProjectSettings.ScriptGuid, File.ReadAllText(file));
            }
            finally
            {
                File.Delete(file);
            }
        }
    }
}

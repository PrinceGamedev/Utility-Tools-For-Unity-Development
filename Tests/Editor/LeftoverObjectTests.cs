using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;
using UtilityTools.AIConsole;

namespace UtilityTools.Tests
{
    /// <summary>
    /// Objects the package creates and keeps in a static are left behind by every domain reload, because the static that
    /// could free them is gone. A day of work is hundreds of reloads.
    /// </summary>
    public class LeftoverObjectTests
    {
        [Test]
        public void TheConsoleFontIsTheEditorsOwn()
        {
            var font = EditorGUIUtility.Load(AIConsoleWindow.MonoFontPath) as Font;
            Assert.IsNotNull(font, "this Unity version has no " + AIConsoleWindow.MonoFontPath);
            Assert.IsTrue(EditorUtility.IsPersistent(font), "created in code: it would outlive the domain");
        }

        [Test]
        public void LoadingTheConsoleWindowsAssets_CreatesNoFont()
        {
            int before = Resources.FindObjectsOfTypeAll<Font>().Count(f => !EditorUtility.IsPersistent(f));
            var type = typeof(AIConsoleWindow);
            type.GetField("s_MonoFontLoaded", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, false);
            type.GetMethod("LoadAssets", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
            Assert.AreEqual(before, Resources.FindObjectsOfTypeAll<Font>().Count(f => !EditorUtility.IsPersistent(f)));
        }

        [Test]
        public void TheTestCommandLeavesNoApiObject()
        {
            int before = Resources.FindObjectsOfTypeAll<TestRunnerApi>().Length;
            int seen = 0;
            TestVerb.UseApi(api => seen = Resources.FindObjectsOfTypeAll<TestRunnerApi>().Length);
            Assert.AreEqual(before + 1, seen);
            Assert.AreEqual(before, Resources.FindObjectsOfTypeAll<TestRunnerApi>().Length);
        }

        [Test]
        public void KnowsWhenUnitysTestRunnerIsReallyFinished()
        {
            Assert.IsTrue(TestVerb.KnowsWhenARunIsOver, "TestRunnerApi.IsRunActive is gone: `test` would answer before Unity's clean-up");
            Assert.IsTrue(TestVerb.IsRunActive, "this test is part of a run");
        }
    }
}

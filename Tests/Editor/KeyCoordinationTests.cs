using System.Collections.Generic;
using NUnit.Framework;
using UtilityTools.AIConsole;

namespace UtilityTools.Tests
{
    public class KeyCoordinationTests
    {
        private static string Holder(string file) =>
            file == "Assets/Scripts/Grid.cs" ? "B" : file == "Assets/Scripts/Menu.cs" ? "A" : null;

        [Test]
        public void CompileErrors_NameTheAgentHoldingTheBrokenFile()
        {
            string text = KeyCoordination.WhoseErrors(new[] { "Assets/Scripts/Grid.cs", "Assets/Scripts/Grid.cs" }, "A", Holder);
            Assert.AreEqual(" — errors in Grid.cs (held by B); none in files you hold", text);
        }

        [Test]
        public void CompileErrors_InYourOwnFile_SaySo()
        {
            string text = KeyCoordination.WhoseErrors(new[] { "Assets/Scripts/Menu.cs", "Assets/Scripts/Free.cs" }, "A", Holder);
            Assert.AreEqual(" — errors in your Menu.cs, Free.cs", text);
        }

        [Test]
        public void TheUsersUnsavedScene_BlocksAClaimOnIt()
        {
            var unsaved = new List<string> { "Assets/Scenes/Home.unity" };
            Assert.AreEqual("Assets/Scenes/Home.unity", KeyCoordination.UserBusyWith(unsaved, new[] { "Assets/Scenes/Home.unity#Canvas/Menu" }));
            Assert.AreEqual("Assets/Scenes/Home.unity", KeyCoordination.UserBusyWith(unsaved, new[] { "Assets/Scenes/" }));
            Assert.IsNull(KeyCoordination.UserBusyWith(unsaved, new[] { "Assets/Scenes/Score.unity" }));
        }
    }
}

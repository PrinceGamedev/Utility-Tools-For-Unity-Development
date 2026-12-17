using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UtilityTools.AIConsole;

namespace UtilityTools.Tests
{
    public class ResourceKeysTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 12, 17, 10, 0, 0, DateTimeKind.Utc);
        private const string Home = "Assets/Scenes/Home.unity";
        private const string Score = "Assets/Scenes/Score.unity";

        [Test]
        public void Overlaps_FilesPartsFoldersAndSharedResources()
        {
            Assert.IsTrue(ResourceKeys.Overlaps("Assets/UI.prefab", "Assets/UI.prefab#Main/Win"));
            Assert.IsTrue(ResourceKeys.Overlaps("Assets/UI.prefab#Main", "Assets/UI.prefab#Main/Win"));
            Assert.IsFalse(ResourceKeys.Overlaps("Assets/UI.prefab#Main/Win", "Assets/UI.prefab#Main/Lose"));
            Assert.IsFalse(ResourceKeys.Overlaps("Assets/UI.prefab#Main/Win", "Assets/UI.prefab#Main/WinScreen"), "a longer name is not inside");
            Assert.IsTrue(ResourceKeys.Overlaps("Assets/Scenes/", Home));
            Assert.IsFalse(ResourceKeys.Overlaps("Assets/Scenes/", "Assets/ScenesOld/Home.unity"));
            Assert.IsTrue(ResourceKeys.Overlaps("assets/scenes/home.unity", Home), "paths ignore case");
            Assert.IsTrue(ResourceKeys.Overlaps("@play", "@play"));
            Assert.IsFalse(ResourceKeys.Overlaps("@play", "@compile"));
        }

        [Test]
        public void Normalize_CleansPathsAndRejectsOthers()
        {
            Assert.AreEqual("Assets/X.unity", ResourceKeys.Normalize(" .\\Assets\\X.unity "));
            Assert.AreEqual("Assets/UI.prefab#Main/Win", ResourceKeys.Normalize("Assets/UI.prefab#/Main/Win/"));
            Assert.IsNull(ResourceKeys.Normalize("Library/x"));
            Assert.IsNull(ResourceKeys.Normalize("@two words"));
        }

        [Test]
        public void ParseArgs_KeepsQuotedSpacesAndReadsForAndWhy()
        {
            ResourceKeys.ParseArgs("\"Assets/UI/----- UI SCREENS -----.prefab#Main_Canvas/WinScreen\" Assets/Scenes/Home.unity for 5 why win screen",
                out var resources, out int minutes, out string why);
            CollectionAssert.AreEqual(new[] { "Assets/UI/----- UI SCREENS -----.prefab#Main_Canvas/WinScreen", Home }, resources);
            Assert.AreEqual(5, minutes);
            Assert.AreEqual("win screen", why);
        }

        [Test]
        public void SecondAgent_WaitsAndGetsTheKeyWhenTheFirstReleases()
        {
            var s = new KeyState();
            Assert.AreEqual(ClaimOutcome.Granted, ResourceKeys.Claim(s, "A", new[] { Home }, 10, "menu", T0, out _));
            Assert.AreEqual(ClaimOutcome.Waiting, ResourceKeys.Claim(s, "B", new[] { Home }, 10, "", T0, out string text));
            StringAssert.Contains("held by A (menu)", text);

            string released = ResourceKeys.Release(s, "A", null, T0.AddSeconds(30));
            StringAssert.Contains("B got " + Home, released);
            Assert.AreEqual("B", ResourceKeys.HolderOf(s, Home, T0.AddSeconds(30)));
        }

        [Test]
        public void TheLine_IsFirstComeFirstServed()
        {
            var s = new KeyState();
            ResourceKeys.Claim(s, "A", new[] { Home }, 10, "", T0, out _);
            Assert.AreEqual(ClaimOutcome.Waiting, ResourceKeys.Claim(s, "B", new[] { Home, Score }, 10, "", T0, out _));
            Assert.AreEqual(ClaimOutcome.Waiting, ResourceKeys.Claim(s, "C", new[] { Score }, 10, "", T0, out string text),
                "Score is free, but B asked for it first");
            StringAssert.Contains("ahead of you", text);

            ResourceKeys.Release(s, "A", null, T0.AddSeconds(5));
            Assert.AreEqual("B", ResourceKeys.HolderOf(s, Home, T0.AddSeconds(5)));
            Assert.AreEqual("B", ResourceKeys.HolderOf(s, Score, T0.AddSeconds(5)), "all keys of a claim come together");
        }

        [Test]
        public void AnAgentHoldingKeys_IsRefusedInsteadOfWaiting()
        {
            var s = new KeyState();
            ResourceKeys.Claim(s, "A", new[] { Home }, 10, "", T0, out _);
            ResourceKeys.Claim(s, "B", new[] { Score }, 10, "", T0, out _);
            Assert.AreEqual(ClaimOutcome.Refused, ResourceKeys.Claim(s, "A", new[] { Score }, 10, "", T0, out string text));
            StringAssert.Contains("never waits", text);
            Assert.AreEqual(ClaimOutcome.Refused, ResourceKeys.Claim(s, "B", new[] { Home }, 10, "", T0, out _));
            Assert.AreEqual(0, s.waiting.Count, "nobody waits on anybody: no deadlock possible");
        }

        [Test]
        public void ClaimingAgain_AfterBeingGrantedWhileWaiting_KeepsTheKeys()
        {
            var s = new KeyState();
            ResourceKeys.Claim(s, "A", new[] { Home }, 10, "", T0, out _);
            ResourceKeys.Claim(s, "B", new[] { Home }, 10, "", T0, out _);
            ResourceKeys.Claim(s, "C", new[] { Home }, 10, "", T0, out _);
            ResourceKeys.Release(s, "A", null, T0.AddSeconds(5));
            Assert.AreEqual(ClaimOutcome.Granted, ResourceKeys.Claim(s, "B", new[] { Home }, 10, "", T0.AddSeconds(8), out _),
                "C waiting behind must not block what B already holds");
        }

        [Test]
        public void PartsOfOnePrefab_AreHeldInParallel_TheWholeFileWaits()
        {
            var s = new KeyState();
            Assert.AreEqual(ClaimOutcome.Granted, ResourceKeys.Claim(s, "A", new[] { "Assets/UI.prefab#Main/Win" }, 10, "", T0, out _));
            Assert.AreEqual(ClaimOutcome.Granted, ResourceKeys.Claim(s, "B", new[] { "Assets/UI.prefab#Main/Lose" }, 10, "", T0, out _));
            Assert.AreEqual(ClaimOutcome.Waiting, ResourceKeys.Claim(s, "C", new[] { "Assets/UI.prefab" }, 10, "", T0, out _));
        }

        [Test]
        public void KeysRunOut_AndGoToTheNextInLine()
        {
            var s = new KeyState();
            ResourceKeys.Claim(s, "A", new[] { Home }, 1, "", T0, out _);
            ResourceKeys.Claim(s, "B", new[] { Home }, 1, "", T0, out _);
            var events = ResourceKeys.Tick(s, T0.AddSeconds(61));
            Assert.IsTrue(events.Any(e => e.Contains("ran out")));
            Assert.AreEqual("B", ResourceKeys.HolderOf(s, Home, T0.AddSeconds(61)));
        }

        [Test]
        public void Renewing_NeverKeepsAKeyPastTheCap()
        {
            var s = new KeyState();
            ResourceKeys.Claim(s, "A", new[] { Home }, 30, "", T0, out _);
            for (int m = 1; m <= 40; m++) ResourceKeys.Renew(s, "A", T0.AddMinutes(m));
            ResourceKeys.Tick(s, T0.AddMinutes(ResourceKeys.MaxHoldMinutes).AddSeconds(1));
            Assert.AreEqual(0, s.held.Count);
        }

        [Test]
        public void AQuietWaiter_LeavesTheLine()
        {
            var s = new KeyState();
            ResourceKeys.Claim(s, "A", new[] { Home }, 30, "", T0, out _);
            ResourceKeys.Claim(s, "B", new[] { Home }, 30, "", T0, out _);
            ResourceKeys.Tick(s, T0.AddMinutes(ResourceKeys.WaitingTimeoutMinutes + 1));
            Assert.AreEqual(0, s.waiting.Count);
        }

        [Test]
        public void ManyAgentsForTwoHours_NeverOverlapNeverStick()
        {
            var pool = new[] { Home, Score, "Assets/Scenes/Obj.unity", "Assets/UI.prefab", "Assets/UI.prefab#C/Win", "Assets/UI.prefab#C/Lose", "Assets/Code/", "Assets/Code/Grid.cs", "@play" };
            var rnd = new Random(42);
            var s = new KeyState();
            var agents = Enumerable.Range(1, 6).Select(i => "a" + i).ToArray();
            var holdingUntil = new Dictionary<string, DateTime>();
            var wants = new Dictionary<string, string[]>();
            int grants = 0;
            for (var now = T0; now < T0.AddHours(2); now = now.AddSeconds(5))
            {
                ResourceKeys.Tick(s, now);
                foreach (var a in agents)
                {
                    if (holdingUntil.TryGetValue(a, out var until))
                    {
                        if (now >= until) { ResourceKeys.Release(s, a, null, now); holdingUntil.Remove(a); }
                        else ResourceKeys.Renew(s, a, now);
                        continue;
                    }

                    if (!wants.ContainsKey(a) && rnd.NextDouble() < 0.2) wants[a] = pool.OrderBy(_ => rnd.Next()).Take(rnd.Next(1, 4)).ToArray();
                    if (!wants.TryGetValue(a, out var want)) continue;
                    var outcome = ResourceKeys.Claim(s, a, want, rnd.Next(1, 8), "", now, out string text);
                    Assert.AreNotEqual(ClaimOutcome.Refused, outcome, text);
                    if (outcome == ClaimOutcome.Granted) { grants++; wants.Remove(a); holdingUntil[a] = now.AddSeconds(rnd.Next(10, 300)); }
                }

                for (int i = 0; i < s.held.Count; i++)
                for (int j = i + 1; j < s.held.Count; j++)
                    Assert.IsFalse(s.held[i].agent != s.held[j].agent && ResourceKeys.Overlaps(s.held[i].resource, s.held[j].resource),
                        $"two holders: {s.held[i].agent} {s.held[i].resource} / {s.held[j].agent} {s.held[j].resource}");
                foreach (var w in s.waiting) Assert.IsFalse(s.held.Any(h => h.agent == w.agent), "an agent holds and waits");
                Assert.IsFalse(s.held.Count == 0 && s.waiting.Count > 0, "someone waits while nothing is held");
            }

            Assert.Greater(grants, 50);
        }

        [Test]
        public void UnreadableKeyFiles_GiveNoKeys()
        {
            ResourceKeyService.Parse(new string('\0', 300), out string problem);
            StringAssert.Contains("power cut", problem);
            ResourceKeyService.Parse("{ not json", out problem);
            Assert.IsNotNull(problem);
            Assert.AreEqual(0, ResourceKeyService.Parse("{ not json", out _).held.Count);
        }

        [Test]
        public void KeyFiles_RoundTrip_AndDropBrokenEntries()
        {
            var s = new KeyState();
            ResourceKeys.Claim(s, "A", new[] { Home }, 10, "menu", T0, out _);
            ResourceKeys.Claim(s, "B", new[] { Home }, 10, "", T0, out _);
            s.held.Add(new KeyHold { resource = "Library/nope", agent = "X" });
            var back = ResourceKeyService.Parse(UnityEngine.JsonUtility.ToJson(s), out string problem);
            Assert.IsNull(problem);
            Assert.AreEqual(1, back.held.Count, "the broken entry is dropped");
            Assert.AreEqual("A", back.held[0].agent);
            Assert.AreEqual(1, back.waiting.Count);
            CollectionAssert.AreEqual(new[] { Home }, back.waiting[0].resources);
        }
    }
}

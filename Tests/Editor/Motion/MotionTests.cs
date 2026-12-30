using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DG.Tweening;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UtilityTools.Motion;

namespace UtilityTools.Tests
{
    /// <summary>The preview page and Unity must show the same. The expected values here were worked out by the page's own code; Unity's come from DOTween.</summary>
    public class MotionTests
    {
        private const string Folder = "Assets/MotionTest";
        private string m_Outside;
        private GameObject m_Made;

        [SetUp]
        public void SetUp()
        {
            m_Outside = Path.Combine(Path.GetTempPath(), "ut motion " + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(m_Outside, "art"));
            var picture = new Texture2D(20, 20);
            File.WriteAllBytes(Path.Combine(m_Outside, "art/coin.png"), picture.EncodeToPNG());
            File.WriteAllBytes(Path.Combine(m_Outside, "particle_dot.png"), picture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(picture);
        }

        [TearDown]
        public void TearDown()
        {
            if (m_Made != null) UnityEngine.Object.DestroyImmediate(m_Made);
            AssetDatabase.DeleteAsset(Folder);
            Directory.Delete(m_Outside, true);
        }

        [TestCase(Ease.Linear, 0.10000f, 0.35000f, 0.80000f)]
        [TestCase(Ease.InSine, 0.01231f, 0.14736f, 0.69098f)]
        [TestCase(Ease.OutSine, 0.15643f, 0.52250f, 0.95106f)]
        [TestCase(Ease.InOutSine, 0.02447f, 0.27300f, 0.90451f)]
        [TestCase(Ease.InQuad, 0.01000f, 0.12250f, 0.64000f)]
        [TestCase(Ease.OutQuad, 0.19000f, 0.57750f, 0.96000f)]
        [TestCase(Ease.InOutQuad, 0.02000f, 0.24500f, 0.92000f)]
        [TestCase(Ease.InCubic, 0.00100f, 0.04287f, 0.51200f)]
        [TestCase(Ease.OutCubic, 0.27100f, 0.72537f, 0.99200f)]
        [TestCase(Ease.InOutCubic, 0.00400f, 0.17150f, 0.96800f)]
        [TestCase(Ease.InQuart, 0.00010f, 0.01501f, 0.40960f)]
        [TestCase(Ease.OutQuart, 0.34390f, 0.82149f, 0.99840f)]
        [TestCase(Ease.InOutQuart, 0.00080f, 0.12005f, 0.98720f)]
        [TestCase(Ease.InExpo, 0.00195f, 0.01105f, 0.25000f)]
        [TestCase(Ease.OutExpo, 0.50000f, 0.91161f, 0.99609f)]
        [TestCase(Ease.InOutExpo, 0.00195f, 0.06250f, 0.99219f)]
        [TestCase(Ease.InCirc, 0.00501f, 0.06325f, 0.40000f)]
        [TestCase(Ease.OutCirc, 0.43589f, 0.75993f, 0.97980f)]
        [TestCase(Ease.InOutCirc, 0.01010f, 0.14293f, 0.95826f)]
        [TestCase(Ease.InBack, -0.01431f, -0.09261f, 0.29420f)]
        [TestCase(Ease.OutBack, 0.40883f, 0.97700f, 1.04645f)]
        [TestCase(Ease.InOutBack, -0.03752f, -0.01923f, 1.09256f)]
        [TestCase(Ease.OutElastic, 1.84614f, 1.06119f, 0.99730f)]
        [TestCase(Ease.OutBounce, 0.07563f, 0.92641f, 0.94000f)]
        public void EveryCurveIsThePages(Ease ease, float early, float middle, float late)
        {
            Assert.AreEqual(early, DOVirtual.EasedValue(0, 1, .1f, ease, 1.70158f), .0005f);
            Assert.AreEqual(middle, DOVirtual.EasedValue(0, 1, .35f, ease, 1.70158f), .0005f);
            Assert.AreEqual(late, DOVirtual.EasedValue(0, 1, .8f, ease, 1.70158f), .0005f);
        }

        private static MotionMove Move(float? from, float to, float at, float seconds, bool loop = false, MotionProperty property = MotionProperty.X) =>
            new MotionMove { property = property, ease = Ease.Linear, hasFrom = from.HasValue, from = from ?? 0, to = to, at = at, seconds = seconds, loop = loop };

        [Test]
        public void MovesFollowEachOther()
        {
            var moves = new List<MotionMove> { Move(10, 20, 1, 1), Move(null, 0, 1.5f, 1) };
            float At(float time) => MotionClip.Evaluate(moves, 0, time);
            Assert.AreEqual(10, At(0), .001f, "before its first move it is already at that move's start");
            Assert.AreEqual(12.5f, At(1.25f), .001f);
            Assert.AreEqual(15, At(1.5f), .001f);
            Assert.AreEqual(7.5f, At(2), .001f, "the second takes over from where the first one is");
            Assert.AreEqual(0, At(9), .001f);
            var loop = new List<MotionMove> { Move(0, 1, 0, 1, true) };
            Assert.AreEqual(new[] { .5f, 1, .5f, 0 }, new[] { .5f, 1, 1.5f, 2 }.Select(t => MotionClip.Evaluate(loop, 0, t)).ToArray());
            var arc = new List<MotionMove> { Move(0, 100, 0, 1, false, MotionProperty.Lift) };
            Assert.AreEqual(new[] { 75f, 100, 0 }, new[] { .25f, .5f, 1 }.Select(t => MotionClip.Evaluate(arc, 0, t)).ToArray());
        }

        [Test]
        public void AParticleHasThePagesRandomNumbers()
        {
            // The page's first numbers for seed 1097 are 0.885540 0.416940 0.505350 0.448678 0.426142 0.265744: direction, speed, life, size, turn, spin.
            var burst = new MotionBurst { count = 1, spread = 100, speed = new Vector2(0, 100), life = Vector2.one, size = new Vector2(0, 100), turn = Vector2.zero, fadeIn = 0, fadeOut = 0, grow = Vector3.one };
            var corners = new List<Vector3>();
            new MotionParticles(burst, new MotionBurstStart { seed = 1097 }, _ => new Vector2(7, 9)).Draw(.5f, corners, new List<Color>(), new List<Vector2>());
            var middle = (corners[0] + corners[2]) / 2;
            float angle = (.885540f - .5f) * 100 * Mathf.Deg2Rad, way = 41.6940f * .5f;
            Assert.AreEqual(7 + Mathf.Sin(angle) * way, middle.x, .01f);
            Assert.AreEqual(-9 + Mathf.Cos(angle) * way, middle.y, .01f);
            Assert.AreEqual(44.8678f, corners[2].x - corners[0].x, .01f);
        }

        // One screen as the page exports it: 400 x 800, two states, one moment.
        private string Export(string state, string more = "", string moves = null, string file = "art/coin.png")
        {
            string json = "{\"version\":\"A\",\"state\":\"" + state + "\",\"moment\":\"open\",\"seconds\":1,\"screen\":{\"w\":400,\"h\":800},\"parts\":[" +
                          "{\"name\":\"shade\",\"kind\":\"box\",\"x\":200,\"y\":400,\"w\":400,\"h\":800,\"whole_screen\":true,\"colour\":\"#00000080\"}," +
                          "{\"name\":\"coin\",\"kind\":\"picture\",\"x\":60,\"y\":40,\"w\":50,\"h\":50,\"file\":\"" + file + "\",\"scale\":0.5,\"turn\":10,\"button\":{\"does\":\"opens the shop\"}}," +
                          "{\"name\":\"card\",\"kind\":\"box\",\"x\":200,\"y\":300,\"w\":200,\"h\":100,\"round\":20,\"colour\":\"#ff0000\",\"pivot\":[0.5,1]}," +
                          "{\"name\":\"price\",\"kind\":\"text\",\"in\":\"card\",\"x\":50,\"y\":20,\"w\":80,\"h\":30,\"size\":24,\"text\":\"0\",\"colour\":\"#ffffff\",\"before\":\"+\",\"outline\":{\"units\":2,\"colour\":\"#000000\"}}" + more + "]," +
                          "\"moves\":[" + (moves ?? "{\"part\":\"card\",\"property\":\"y\",\"from\":100,\"to\":0,\"at\":0,\"seconds\":1,\"ease\":\"Linear\"},{\"part\":\"card\",\"property\":\"scaleY\",\"to\":0.5,\"at\":0,\"seconds\":1,\"ease\":\"Linear\"}," +
                          "{\"part\":\"coin\",\"property\":\"turn\",\"from\":0,\"to\":90,\"at\":0,\"seconds\":1,\"ease\":\"Linear\"},{\"part\":\"coin\",\"property\":\"scale\",\"from\":0,\"to\":1,\"at\":0,\"seconds\":1,\"ease\":\"Linear\"}," +
                          "{\"part\":\"price\",\"property\":\"count\",\"from\":0,\"to\":1500,\"at\":0,\"seconds\":1,\"ease\":\"Linear\"},{\"part\":\"card\",\"property\":\"fill\",\"from\":0,\"to\":1,\"at\":0,\"seconds\":1,\"ease\":\"Linear\"}") + "]," +
                          "\"effects\":[{\"name\":\"dust\",\"file\":\"particle_dot.png\",\"count\":3,\"starts\":[{\"at\":0.5,\"x\":200,\"y\":350,\"near\":\"card\",\"dx\":0,\"dy\":50,\"above\":\"price\",\"seed\":5}]}]}";
            string path = Path.Combine(m_Outside, $"picked_{state}_open.json");
            File.WriteAllText(path, json);
            return path;
        }

        private MotionPlayer Built(out string answer)
        {
            answer = PreviewBuilder.BuildUi(m_Outside, Folder + "/Shop.prefab", null);
            m_Made = new GameObject("board", typeof(Canvas));
            ((RectTransform)m_Made.transform).sizeDelta = new Vector2(400, 800);
            return UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/Shop.prefab"), m_Made.transform, false).GetComponent<MotionPlayer>();
        }

        /// <summary>The middle of a part on the page: from the top left, y going down.</summary>
        private static Vector2 OnPage(MotionPlayer player, string part)
        {
            var rect = player.Get<RectTransform>(part);
            var place = player.transform.InverseTransformPoint(rect.TransformPoint(rect.rect.center));
            return new Vector2(200 + place.x, 400 - place.y);
        }

        private static void Near(float x, float y, Vector2 place) => Assert.Less(Vector2.Distance(new Vector2(x, y), place), .05f, $"wanted {x}, {y}, got {place}");

        [Test]
        public void ABuiltScreenStandsAndMovesAsOnThePage()
        {
            Export("ready");
            var player = Built(out _);
            player.Show("ready", "open");
            player.SetTime(1);
            Near(60, 40, OnPage(player, "coin"));
            Near(200, 325, OnPage(player, "card")); // half as high, standing on its foot at 350
            Near(150, 310, OnPage(player, "price"));
            player.SetTime(.5f);
            Near(200, 362.5f, OnPage(player, "card")); // 50 lower, three quarters as high
            var coin = player.Get<RectTransform>("coin");
            Assert.AreEqual(.25f, coin.localScale.x, .001f, "times its own scale");
            Assert.AreEqual(-55, Mathf.DeltaAngle(0, coin.localEulerAngles.z), .01f, "added to its own turn, clockwise");
            Assert.AreEqual("+750", player.Get<Text>("price").text);
            Assert.AreEqual(100, player.GetComponentInChildren<RectMask2D>().padding.z, .01f, "half of it shows");
        }

        [Test]
        public void AnchorsKeepThingsAtTheTopAndCoverTheScreen()
        {
            Export("ready");
            var player = Built(out _);
            player.Show("ready");
            ((RectTransform)m_Made.transform).sizeDelta = new Vector2(400, 1000);
            var coin = player.Get<RectTransform>("coin");
            Assert.AreEqual(500 - 40, player.transform.InverseTransformPoint(coin.TransformPoint(coin.rect.center)).y, .05f);
            Assert.AreEqual(new Vector2(400, 1000), player.Get<RectTransform>("shade").rect.size);
        }

        [Test]
        public void TheGameSetsItsOwnValues()
        {
            Export("ready");
            var player = Built(out string answer);
            StringAssert.Contains("coin (opens the shop)", answer);
            StringAssert.Contains("numbers for SetNumber: price", answer);
            StringAssert.Contains("stand-in art to replace: coin", answer);
            player.SetNumber("price", 100, 300);
            player.Show("ready");
            Assert.AreEqual("+100", player.Get<Text>("price").text, "nothing was counted yet");
            player.Show("ready", "open");
            player.SetTime(1);
            player.Show("ready");
            Assert.AreEqual("+300", player.Get<Text>("price").text, "counted once, it stays");
            player.Show("ready", "open");
            player.SetNumber("price", 40, 60);
            player.Show("ready");
            Assert.AreEqual("+40", player.Get<Text>("price").text, "set for the next one, not counted by the last");
            player.SetNumber("price", 100, 300);
            player.Show("ready", "open");
            player.SetTime(.5f);
            Assert.AreEqual("+200", player.Get<Text>("price").text);
            player.SetText("price", "a much longer text than its box");
            Assert.Less(player.Get<Text>("price").preferredWidth, 82, "made smaller, not cut");
            Assert.Throws<ArgumentException>(() => player.Show("closed"));
            Assert.Throws<ArgumentException>(() => player.Play("pay"));
            Assert.Throws<ArgumentException>(() => player.SetText("prize", "x"));
        }

        [Test]
        public void StatesShowDifferentParts_AndTheSameMotionIsKeptOnce()
        {
            Export("ready");
            Export("sold", ",{\"name\":\"mark\",\"kind\":\"box\",\"x\":200,\"y\":780,\"w\":10,\"h\":10}");
            var player = Built(out string answer);
            StringAssert.Contains("states ready, sold, moments open", answer);
            player.Show("ready");
            Assert.IsFalse(player.Get<RectTransform>("mark").gameObject.activeSelf);
            player.Show("sold");
            Assert.IsTrue(player.Get<RectTransform>("mark").gameObject.activeSelf);
            Near(200, 780, OnPage(player, "mark"));
        }

        [Test]
        public void ParticlesComeAndGo_AndLeaveNothingBehind()
        {
            Export("ready");
            var player = Built(out _);
            int before = player.transform.childCount;
            player.Show("ready", "open");
            var dust = player.GetComponentsInChildren<MotionParticleGraphic>(true).Single();
            Assert.IsFalse(dust.gameObject.activeSelf);
            player.SetTime(.6f);
            Assert.IsTrue(dust.gameObject.activeSelf);
            Assert.AreEqual(player.Get<RectTransform>("card").GetSiblingIndex() + 1, dust.transform.GetSiblingIndex(), "above what it belongs to");
            player.SetTime(3);
            Assert.IsFalse(dust.gameObject.activeSelf);
            player.Stop();
            Assert.AreEqual(before, player.transform.childCount);
        }

        [Test]
        public void AClipPlaysOnThingsThatExist()
        {
            string answer = PreviewBuilder.BuildMotion(Export("ready"), Folder + "/Drop.asset");
            StringAssert.Contains("Bind these parts, then Play: card, coin, price", answer);
            m_Made = new GameObject("board");
            var player = m_Made.AddComponent<MotionPlayer>();
            player.unitsPerPixel = .01f;
            var block = new GameObject("block", typeof(SpriteRenderer)).transform;
            block.SetParent(m_Made.transform);
            block.localPosition = new Vector3(3, 4, 5);
            block.localScale = Vector3.one * 2;
            player.Bind("card", block);
            player.Play(AssetDatabase.LoadAssetAtPath<MotionClipAsset>(Folder + "/Drop.asset"));
            Assert.AreEqual(new Vector3(3, 3, 5), block.localPosition, "100 pixels lower");
            player.SetTime(1);
            Assert.AreEqual(new Vector3(3, 4, 5), block.localPosition);
            Assert.AreEqual(new Vector3(2, 1, 1), block.localScale);
            player.Stop();
            Assert.AreEqual(1, m_Made.transform.childCount);
        }

        [Test]
        public void WhatCanNotBeBuiltIsSaid()
        {
            Assert.Throws<FileNotFoundException>(() => PreviewBuilder.BuildUi(m_Outside, Folder + "/Shop.prefab", null));
            Export("ready", file: "art/missing.png");
            StringAssert.Contains("no picture art/missing.png", Assert.Throws<FileNotFoundException>(() => PreviewBuilder.BuildUi(m_Outside, Folder + "/Shop.prefab", null)).Message);
            Export("ready", moves: "{\"part\":\"card\",\"property\":\"wobble\",\"to\":1}");
            StringAssert.Contains("unknown MotionProperty: wobble", Assert.Throws<ArgumentException>(() => PreviewBuilder.BuildUi(m_Outside, Folder + "/Shop.prefab", null)).Message);
            Assert.Throws<ArgumentException>(() => PreviewBuilder.BuildUi(m_Outside, "C:/elsewhere/Shop.prefab", null));
        }

        [Test]
        public void PicturesCanBeTakenAtAnyTime()
        {
            Export("ready");
            PreviewBuilder.BuildUi(m_Outside, Folder + "/Shop.prefab", null);
            string folder = Path.Combine(m_Outside, "shots");
            PreviewShot.Shoot(Folder + "/Shop.prefab", "ready", "open", new[] { "0", "0.5", "end" }, folder, 200, 400);
            CollectionAssert.AreEquivalent(new[] { "0.png", "0.5.png", "end.png" }, Directory.GetFiles(folder).Select(Path.GetFileName));
        }
    }
}

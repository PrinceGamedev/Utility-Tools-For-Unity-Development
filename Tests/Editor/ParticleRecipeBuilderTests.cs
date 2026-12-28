#if UTILITYTOOLS_PARTICLES
using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UtilityTools.Workflow;
using Recipe = UtilityTools.Workflow.ParticleRecipeBuilder.Recipe;

namespace UtilityTools.Tests
{
    /// <summary>The browser preview works every particle out with a formula. These check that Unity's Particle System does the same.</summary>
    public class ParticleRecipeBuilderTests
    {
        private const string Folder = "Assets/ParticleRecipeTest";
        private const float Scale = .01f;
        private GameObject m_Made;

        [TearDown]
        public void TearDown()
        {
            if (m_Made != null) UnityEngine.Object.DestroyImmediate(m_Made);
            AssetDatabase.DeleteAsset(Folder);
        }

        private static Recipe One(Action<Recipe> change)
        {
            var r = new Recipe { name = "one", count = 1, life = new[] { 1f, 1f }, speed = new[] { 500f, 500f }, size = new[] { 40f, 40f }, turn = new[] { 0f, 0f }, spread = 0 };
            change(r);
            return r;
        }

        private ParticleSystem.Particle[] After(Recipe recipe, float seconds, int framesPerSecond = 120)
        {
            if (m_Made != null) UnityEngine.Object.DestroyImmediate(m_Made);
            m_Made = ParticleRecipeBuilder.Create(recipe, Scale, null);
            var system = m_Made.GetComponent<ParticleSystem>();
            system.useAutoRandomSeed = false;
            float step = 1f / framesPerSecond;
            system.Simulate(0, true, true, false);
            for (int i = 0; i < Mathf.RoundToInt(seconds / step); i++) system.Simulate(step, true, false, false);
            var all = new ParticleSystem.Particle[system.main.maxParticles];
            int alive = system.GetParticles(all);
            return all.Take(alive).ToArray();
        }

        // The preview's own formula (preview.js, Burst.draw), with y going up as in Unity.
        private static Vector2 Expected(Recipe r, float t)
        {
            float a = r.angle * Mathf.Deg2Rad, k = r.drag;
            float slow = k > 0 ? (1 - Mathf.Exp(-k * t)) / k : t, fall = k > 0 ? (t - slow) / k : t * t / 2;
            return new Vector2(Mathf.Sin(a) * r.speed[0] * slow, Mathf.Cos(a) * r.speed[0] * slow - r.gravity * fall) * Scale;
        }

        [TestCase(0, 0, 0)]
        [TestCase(90, 0, 0)]
        [TestCase(-45, 0, 0)]
        [TestCase(0, 900, 0)]
        [TestCase(60, 0, 3)]
        [TestCase(30, 900, 3)]
        [TestCase(60, 0, 3, 30)]
        [TestCase(60, 0, 8, 60)]
        public void AParticleIsWhereThePreviewDrewIt(float angle, float gravity, float drag, int framesPerSecond = 120)
        {
            var recipe = One(r => { r.angle = angle; r.gravity = gravity; r.drag = drag; });
            var particle = After(recipe, .5f, framesPerSecond).Single();
            float past = particle.startLifetime - particle.remainingLifetime;
            var expected = Expected(recipe, past);
            float way = Mathf.Max(.5f, expected.magnitude);
            // Unity moves in steps, one per frame, so a slowed particle falls short by half a step of slowing. Nothing else may differ.
            float allowed = .015f + drag / framesPerSecond / 2;
            Assert.Less(Vector2.Distance(expected, particle.position), way * allowed, $"expected {expected}, got {particle.position} after {past} s");
        }

        [Test]
        public void SpreadIsAroundTheAngle()
        {
            var all = After(One(r => { r.count = 200; r.angle = 90; r.spread = 60; }), .2f);
            Assert.AreEqual(200, all.Length);
            foreach (var p in all) Assert.LessOrEqual(Vector2.Angle(Vector2.right, p.position), 30.5f);
            Assert.IsTrue(all.Any(p => p.position.y > .2f) && all.Any(p => p.position.y < -.2f), "both sides are used");
        }

        [Test]
        public void ABoxSendsThemAllAlongTheAngle_FromItsWidthAcrossIt()
        {
            var all = After(One(r => { r.count = 200; r.shape = "box"; r.width = 400; r.height = 0; r.angle = 0; }), .2f);
            foreach (var p in all)
            {
                Assert.AreEqual(0, p.velocity.x, .01f);
                Assert.AreEqual(5, p.velocity.y, .01f);
                Assert.LessOrEqual(Mathf.Abs(p.position.x), 2.01f);
                Assert.AreEqual(0, p.position.z, .01f);
            }

            Assert.Greater(all.Max(p => p.position.x) - all.Min(p => p.position.x), 3);
        }

        [Test]
        public void ARingSendsThemOutwardsFromItsEdge()
        {
            foreach (var p in After(One(r => { r.count = 50; r.shape = "ring"; r.radius = 100; r.speed = new[] { 0f, 0f }; }), .1f))
                Assert.AreEqual(1, ((Vector2)p.position).magnitude, .02f);
        }

        [Test]
        public void ANegativeSpeedFliesInwards()
        {
            foreach (var p in After(One(r => { r.count = 50; r.shape = "ring"; r.radius = 100; r.speed = new[] { -100f, -100f }; }), .5f))
                Assert.AreEqual(.5f, ((Vector2)p.position).magnitude, .03f);
        }

        [Test]
        public void OverTime_EveryParticleComes_AndNotAtOnce()
        {
            var recipe = One(r => { r.count = 20; r.over = .5f; r.life = new[] { 3f, 3f }; });
            Assert.That(After(recipe, .25f).Length, Is.InRange(9, 12));
            Assert.AreEqual(20, After(recipe, .7f).Length);
        }

        [TestCase(30, .1f)]
        [TestCase(100, .5f)]
        [TestCase(7, .05f)]
        public void VeryFastOnes_AllComeToo(int count, float over) =>
            Assert.AreEqual(count, After(One(r => { r.count = count; r.over = over; r.life = new[] { 3f, 3f }; }), over + .2f).Length);

        [Test]
        public void InsideAScaledParent_GravityIsScaledToo()
        {
            var recipe = One(r => { r.speed = new[] { 0f, 0f }; r.gravity = 400; r.life = new[] { 3f, 3f }; });
            var parent = new GameObject("parent");
            try
            {
                parent.transform.localScale = Vector3.one * 3;
                After(recipe, 0);
                m_Made.transform.SetParent(parent.transform, false);
                var system = m_Made.GetComponent<ParticleSystem>();
                system.Simulate(0, true, true, false);
                for (int i = 0; i < 120; i++) system.Simulate(1 / 120f, true, false, false);
                var one = new ParticleSystem.Particle[1];
                system.GetParticles(one);
                Assert.AreEqual(-6, m_Made.transform.TransformPoint(one[0].position).y, .15f);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(parent);
            }
        }

        [Test]
        public void SizeAndFadeFollowTheRecipe()
        {
            var recipe = One(r => { r.grow = new[] { .5f, 1f, 1.5f }; r.fadeIn = .2f; r.fadeOut = .4f; });
            m_Made = ParticleRecipeBuilder.Create(recipe, Scale, null);
            var system = m_Made.GetComponent<ParticleSystem>();
            var size = system.sizeOverLifetime.size;
            foreach (var (u, factor) in new[] { (0f, .5f), (.125f, .75f), (.25f, 1f), (.625f, 1.25f), (1f, 1.5f) }) Assert.AreEqual(factor, size.Evaluate(u), .01f, "size at " + u);
            var fade = system.colorOverLifetime.color;
            foreach (var (u, alpha) in new[] { (0f, 0f), (.1f, .5f), (.2f, 1f), (.5f, 1f), (.8f, .5f), (1f, 0f) }) Assert.AreEqual(alpha, fade.Evaluate(u).a, .02f, "alpha at " + u);
        }

        [Test]
        public void Build_MakesPrefabsFromAnExport_AndARebuildKeepsTheirId()
        {
            string outside = Path.Combine(Path.GetTempPath(), "ut-fx " + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(outside);
            try
            {
                var picture = new Texture2D(16, 16);
                File.WriteAllBytes(Path.Combine(outside, "particle_dot.png"), picture.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(picture);
                string file = Path.Combine(outside, "picked.json");
                File.WriteAllText(file, "{\"code\":\"WIN-C round 1\",\"prefix\":\"WIN-C\",\"effects\":[{\"name\":\"big spark\",\"starts\":[{\"at\":0.3,\"from\":[1,2]},{\"at\":0.5,\"from\":\"chest\"}],\"file\":\"particle_dot.png\",\"count\":7,\"colours\":[\"#ff0000\",\"#00ff00\"],\"light\":true}]}");

                StringAssert.StartsWith("WIN-C round 1: 1 made", ParticleRecipeBuilder.Build(file, Folder, "0.01"));
                string path = Folder + "/WIN-C_big_spark.prefab", id = AssetDatabase.AssetPathToGUID(path);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.AreEqual(7, prefab.GetComponent<ParticleSystem>().main.maxParticles);
                Assert.IsNotNull(prefab.GetComponent<ParticleSystemRenderer>().sharedMaterial.mainTexture);

                ParticleRecipeBuilder.Build(file, Folder, "0.01");
                Assert.AreEqual(id, AssetDatabase.AssetPathToGUID(path));
            }
            finally
            {
                Directory.Delete(outside, true);
            }
        }

        [Test]
        public void Build_SaysWhatIsWrong()
        {
            Assert.Throws<FileNotFoundException>(() => ParticleRecipeBuilder.Build("nothing.json", Folder, "0.01"));
            string file = Path.GetTempFileName();
            try
            {
                File.WriteAllText(file, "{\"effects\":[]}");
                Assert.Throws<ArgumentException>(() => ParticleRecipeBuilder.Build(file, Folder, "zero"));
                Assert.Throws<ArgumentException>(() => ParticleRecipeBuilder.Build(file, "C:/elsewhere", "0.01"));
                Assert.Throws<InvalidOperationException>(() => ParticleRecipeBuilder.Build(file, Folder, "0.01"));

                string picture = Path.GetFileName(file), good = "{\"name\":\"a\",\"file\":\"" + picture + "\"}";
                foreach (string bad in new[] { "{\"name\":\"b\"}", good, good.Replace("}", ",\"colours\":[\"rgb(1,2,3)\"]}").Replace("\"a\"", "\"b\""), good.Replace("}", ",\"grow\":[1]}").Replace("\"a\"", "\"b\"") })
                {
                    File.WriteAllText(file, "{\"effects\":[" + good + "," + bad + "]}");
                    Assert.That(() => ParticleRecipeBuilder.Build(file, Folder, "0.01"), Throws.Exception, bad);
                    Assert.IsFalse(AssetDatabase.IsValidFolder(Folder), "nothing may be written when one effect is wrong");
                }
            }
            finally
            {
                File.Delete(file);
            }
        }
    }
}
#endif

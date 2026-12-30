#if UNITY_EDITOR && UTILITYTOOLS_PARTICLES // a project can leave Unity's particle module out
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace UtilityTools.Workflow
{
    /// <summary>
    /// Makes Particle System prefabs from the numbers a <c>/particle-lab</c> preview exports, so the effect in Unity is the one
    /// that was picked and nobody copies values by hand. The preview only offers what a Particle System can do.
    /// </summary>
    internal static class ParticleRecipeBuilder
    {
        [Serializable]
        private sealed class Export
        {
            public string code, prefix;
            public Recipe[] effects;
        }

        /// <summary>One effect as the preview describes it. Lengths are design pixels, angles are clockwise from straight up.</summary>
        [Serializable]
        internal sealed class Recipe
        {
            public string name, picture, file, shape = "point";
            public int count = 12;
            public float over, radius, width, height, angle, spread = 360, gravity, drag, alpha = 1, fadeIn = .15f, fadeOut = .5f;
            public float[] life = { .5f, .8f }, speed = { 200, 400 }, size = { 20, 40 }, turn = { 0, 360 }, spin = { 0, 0 }, grow = { .6f, 1, 1 };
            public string[] colours = { "#ffffff" };
            public bool light, along, follows;
        }

        private const string Usage = "fx.build <numbers.json> <Assets/folder> <Unity units per design pixel>: makes a particle prefab for each effect in a " +
                                     "preview's exported numbers. Put a path with spaces in \"quotes\"";

        [AgentCommand("fx.build", Usage)]
        private static string Build(string arguments)
        {
            var parts = Regex.Matches(arguments, "\"([^\"]*)\"|(\\S+)").Cast<Match>().Select(m => m.Groups[1].Success ? m.Groups[1].Value : m.Value).ToArray();
            if (parts.Length != 3) throw new ArgumentException("three values needed. Usage: " + Usage);
            return Build(parts[0], parts[1], parts[2]);
        }

        internal static string Build(string numbersFile, string folder, string unitsPerPixel)
        {
            if (!File.Exists(numbersFile)) throw new FileNotFoundException("no such file: " + numbersFile);
            if (!float.TryParse(unitsPerPixel, NumberStyles.Float, CultureInfo.InvariantCulture, out float scale) || scale <= 0)
                throw new ArgumentException("units per design pixel must be a number above 0, such as 0.01. Usage: " + Usage);
            folder = folder.Replace('\\', '/').TrimEnd('/');
            if (folder != "Assets" && !folder.StartsWith("Assets/")) throw new ArgumentException("the folder must be inside Assets");

            var export = JsonUtility.FromJson<Export>(File.ReadAllText(numbersFile));
            if (export?.effects == null || export.effects.Length == 0) throw new InvalidOperationException(numbersFile + " has no particle effects");

            // Everything is checked before anything is written.
            string beside = Path.GetDirectoryName(numbersFile);
            foreach (var recipe in export.effects) Check(recipe, beside);
            var paths = export.effects.Select(e => $"{folder}/{SafeName(string.IsNullOrEmpty(export.prefix) ? e.name : export.prefix + "_" + e.name)}.prefab").ToArray();
            if (paths.Distinct(StringComparer.OrdinalIgnoreCase).Count() < paths.Length) throw new InvalidOperationException("two effects would become the same file: " + string.Join(", ", paths));

            Directory.CreateDirectory(folder);
            var made = new List<string>();
            for (int i = 0; i < export.effects.Length; i++)
            {
                var recipe = export.effects[i];
                string path = paths[i];
                var texture = BringIn(recipe, beside, folder);
                var instance = Create(recipe, scale, MaterialFor(texture, recipe.light, folder));
                try
                {
                    // Saving over the prefab keeps its id, so everything that uses it still does after a rebuild.
                    PrefabUtility.SaveAsPrefabAsset(instance, path, out bool saved);
                    if (!saved) throw new IOException("could not save " + path);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(instance);
                }

                made.Add($"{path} ({recipe.count} particles)");
            }

            AssetDatabase.SaveAssets();
            return $"{export.code}: {made.Count} made: {string.Join(", ", made)}";
        }

        internal static GameObject Create(Recipe r, float scale, Material material)
        {
            var root = new GameObject(SafeName(r.name));
            var particles = root.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = particles.main;
            main.duration = Mathf.Max(.05f, r.over);
            main.loop = false;
            main.startLifetime = Between(r.life);
            main.startSpeed = Between(r.speed, scale);
            main.startSize = Between(r.size, scale);
            main.startRotation = Between(r.turn, Mathf.Deg2Rad);
            main.startColor = Colours(r.colours, r.alpha);
            main.maxParticles = Mathf.Max(1, r.count);
            main.simulationSpace = r.follows ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;

            var emission = particles.emission;
            emission.rateOverTime = 0;
            emission.SetBursts(Bursts(r));

            SetShape(particles.shape, r, scale);

            // A force, not the gravity modifier: that one depends on the project's physics settings.
            var force = particles.forceOverLifetime;
            force.enabled = r.gravity != 0;
            force.space = ParticleSystemSimulationSpace.World;
            force.y = -r.gravity * scale;

            var limit = particles.limitVelocityOverLifetime;
            limit.enabled = r.drag > 0;
            // "Dampen" is the share of the speed lost in a thirtieth of a second. The module's own "drag" slows by the speed squared.
            limit.limit = 0;
            limit.dampen = 1 - Mathf.Exp(-r.drag / 30);

            var rotation = particles.rotationOverLifetime;
            rotation.enabled = r.spin.Any(v => v != 0);
            rotation.z = Between(r.spin, Mathf.Deg2Rad);

            var size = particles.sizeOverLifetime;
            size.enabled = true;
            float largest = Mathf.Max(.0001f, r.grow.Max());
            size.size = new ParticleSystem.MinMaxCurve(largest, Straight(new Vector2(0, r.grow[0] / largest), new Vector2(.25f, r.grow[1] / largest), new Vector2(1, r.grow[2] / largest)));

            var colour = particles.colorOverLifetime;
            colour.enabled = true;
            colour.color = Fade(r.fadeIn, r.fadeOut);

            var renderer = root.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.maxParticleSize = 10;
            if (r.along)
            {
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = 0;
                renderer.lengthScale = 1;
            }

            return root;
        }

        /// <summary>Unity repeats a burst at most every hundredth of a second, so faster ones send several at a time.</summary>
        private static ParticleSystem.Burst[] Bursts(Recipe r)
        {
            int times = r.over > 0 ? Mathf.Clamp(Mathf.FloorToInt(r.over / .0101f), 1, r.count) : 1;
            if (times == 1) return new[] { new ParticleSystem.Burst(0, r.count) };
            float every = r.over / times;
            int each = r.count / times, left = r.count % times;
            var all = new List<ParticleSystem.Burst> { new ParticleSystem.Burst(0, (short)each, (short)each, times, every) };
            if (left > 0) all.Add(new ParticleSystem.Burst(0, 1, 1, left, r.over / left));
            return all.ToArray();
        }

        private static void SetShape(ParticleSystem.ShapeModule shape, Recipe r, float scale)
        {
            shape.enabled = true;
            shape.randomDirectionAmount = 0;
            switch (r.shape)
            {
                case "point":
                case "circle":
                case "ring":
                    shape.shapeType = ParticleSystemShapeType.Circle;
                    bool point = r.shape == "point";
                    shape.radius = point ? .0001f : Mathf.Max(.0001f, r.radius * scale);
                    shape.radiusThickness = r.shape == "ring" ? 0 : 1;
                    shape.arc = point ? Mathf.Clamp(r.spread, .01f, 360) : 360;
                    // Unity's arc starts at the right and goes round to the left; ours has its middle at "angle".
                    shape.rotation = new Vector3(0, 0, point ? 90 - r.angle - r.spread / 2 : 0);
                    break;
                case "box":
                    // A box sends particles along its own forward axis, so that axis is laid in the screen's plane.
                    shape.shapeType = ParticleSystemShapeType.Box;
                    shape.scale = new Vector3(Mathf.Max(.0001f, r.width * scale), .0001f, Mathf.Max(.0001f, r.height * scale));
                    shape.rotation = (Quaternion.Euler(0, 0, -r.angle) * Quaternion.LookRotation(Vector3.up, Vector3.back)).eulerAngles;
                    break;
                default:
                    throw new ArgumentException($"{r.name}: unknown shape \"{r.shape}\"");
            }
        }

        private static void Check(Recipe r, string beside)
        {
            void Need(bool right, string what)
            {
                if (!right) throw new ArgumentException($"{r.name}: {what}");
            }

            Need(!string.IsNullOrWhiteSpace(r.name), "an effect has no name");
            foreach (var (range, what) in new[] { (r.life, "life"), (r.speed, "speed"), (r.size, "size"), (r.turn, "turn"), (r.spin, "spin") }) Need(range?.Length == 2, what + " must be two numbers");
            Need(r.grow?.Length == 3 && r.grow.Any(v => v > 0), "grow must be three numbers");
            Need(r.count > 0 && r.life[0] > 0, "count and life must be above 0");
            Need(r.shape == "point" || r.shape == "circle" || r.shape == "ring" || r.shape == "box", "unknown shape " + r.shape);
            Need(r.colours?.Length >= 1 && r.colours.Length <= 8, "1 to 8 colours");
            foreach (string colour in r.colours) Need(ColorUtility.TryParseHtmlString(colour, out _), "not a colour: " + colour);
            Need(!string.IsNullOrEmpty(r.file), "it has no picture file. Export with film.py numbers … --out, which saves the pictures too");
            string picture = IsAsset(r.file) ? r.file : Path.Combine(beside ?? "", r.file);
            Need(File.Exists(picture), "no picture at " + picture);
        }

        private static bool IsAsset(string file) => file.Replace('\\', '/').StartsWith("Assets/");

        private static ParticleSystem.MinMaxCurve Between(float[] range, float scale = 1) =>
            Mathf.Approximately(range[0], range[1]) ? new ParticleSystem.MinMaxCurve(range[0] * scale) : new ParticleSystem.MinMaxCurve(range[0] * scale, range[1] * scale);

        private static ParticleSystem.MinMaxGradient Colours(string[] names, float alpha)
        {
            var colours = names.Select(n => ColorUtility.TryParseHtmlString(n, out var c) ? c : throw new ArgumentException("not a colour: " + n)).ToArray();
            if (colours.Length == 1) return new Color(colours[0].r, colours[0].g, colours[0].b, alpha);
            var gradient = new Gradient { mode = GradientMode.Fixed };
            gradient.SetKeys(colours.Select((c, i) => new GradientColorKey(c, (i + 1f) / colours.Length)).ToArray(), new[] { new GradientAlphaKey(alpha, 0), new GradientAlphaKey(alpha, 1) });
            return new ParticleSystem.MinMaxGradient(gradient) { mode = ParticleSystemGradientMode.RandomColor };
        }

        private static Gradient Fade(float fadeIn, float fadeOut)
        {
            var keys = new List<GradientAlphaKey> { new GradientAlphaKey(fadeIn > 0 ? 0 : 1, 0) };
            float both = fadeIn + fadeOut;
            if (both > 1) keys.Add(new GradientAlphaKey(1 / both, fadeIn / both)); // it starts to fade before it is fully there
            else
            {
                if (fadeIn > 0) keys.Add(new GradientAlphaKey(1, fadeIn));
                if (fadeOut > 0 && both < 1) keys.Add(new GradientAlphaKey(1, 1 - fadeOut));
            }

            keys.Add(new GradientAlphaKey(fadeOut > 0 ? 0 : 1, 1));
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, keys.ToArray());
            return gradient;
        }

        private static AnimationCurve Straight(params Vector2[] points)
        {
            var curve = new AnimationCurve(points.Select(p => new Keyframe(p.x, p.y)).ToArray());
            for (int i = 0; i < points.Length; i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
                AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
            }

            return curve;
        }

        /// <summary>The game's own picture is used where it is. One made for the preview is copied into the folder.</summary>
        private static Texture2D BringIn(Recipe r, string beside, string folder)
        {
            string path = r.file.Replace('\\', '/');
            if (!IsAsset(path))
            {
                string source = Path.Combine(beside ?? "", r.file);
                path = $"{folder}/{Path.GetFileName(r.file)}";
                bool isNew = !File.Exists(path);
                File.Copy(source, path, true);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                if (isNew && AssetImporter.GetAtPath(path) is TextureImporter importer)
                {
                    importer.textureType = TextureImporterType.Default;
                    importer.alphaIsTransparency = true;
                    importer.mipmapEnabled = true;
                    importer.wrapMode = TextureWrapMode.Clamp;
                    importer.maxTextureSize = 256;
                    importer.SaveAndReimport();
                }
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path) ?? throw new FileNotFoundException($"{r.name}: {path} is not a picture in this project");
        }

        /// <summary>These two shaders draw in the built-in pipeline and in URP. A material that is already there is kept, so it can be changed.</summary>
        private static Material MaterialFor(Texture2D texture, bool light, string folder)
        {
            // Two pictures can have the same name in different folders: each gets its own material.
            string path;
            for (int n = 1;; n++)
            {
                path = $"{folder}/{SafeName(texture.name)}{(light ? "_light" : "")}{(n > 1 ? "_" + n : "")}.mat";
                var there = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (there == null) break;
                if (there.mainTexture == texture) return there;
            }

            string shader = light ? "Mobile/Particles/Additive" : "Sprites/Default";
            var material = new Material(Shader.Find(shader) ?? throw new InvalidOperationException("no shader " + shader)) { mainTexture = texture };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static string SafeName(string name) => string.Concat((name ?? "effect").Select(c => char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_'));
    }
}
#endif

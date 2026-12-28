using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace UtilityTools.Motion
{
    /// <summary>Makes screens and clips from what was picked on a preview page, so that nobody writes their places, looks or motion in C#.</summary>
    internal static class PreviewBuilder
    {
        private const string UiUsage = "ui.build <folder with picked_….json> <Assets/….prefab> [text=<Assets/….prefab>]: a screen with every state and moment, played by MotionPlayer";
        private const string MotionUsage = "motion.build <picked_….json> <Assets/….asset>: only the motion and effects, to play on things that exist already";

        [AgentCommand("ui.build", UiUsage)]
        private static string BuildUi(string arguments)
        {
            var parts = Split(arguments, 2, UiUsage);
            string text = parts.Skip(2).Select(p => p.StartsWith("text=") ? p.Substring(5) : throw new ArgumentException("unknown: " + p + ". Usage: " + UiUsage)).FirstOrDefault();
            return BuildUi(parts[0], parts[1], text);
        }

        [AgentCommand("motion.build", MotionUsage)]
        private static string BuildMotion(string arguments)
        {
            var parts = Split(arguments, 2, MotionUsage);
            return BuildMotion(parts[0], parts[1]);
        }

        internal static string[] Split(string arguments, int least, string usage)
        {
            var parts = Regex.Matches(arguments, "\"([^\"]*)\"|(\\S+)").Cast<Match>().Select(m => m.Groups[1].Success ? m.Groups[1].Value : m.Value).ToArray();
            return parts.Length >= least ? parts : throw new ArgumentException("too few values. Usage: " + usage);
        }

        internal static string BuildMotion(string file, string path)
        {
            if (!path.StartsWith("Assets/") || !path.EndsWith(".asset")) throw new ArgumentException("the result must be Assets/….asset");
            var export = PreviewExport.Read(file);
            var art = new Art(Path.GetDirectoryName(file), Folder(path));
            var clip = export.ToClip(Path.GetFileNameWithoutExtension(path), art.Texture, art.Sprite);
            var asset = AssetDatabase.LoadAssetAtPath<MotionClipAsset>(path);
            bool isNew = asset == null;
            if (isNew) asset = ScriptableObject.CreateInstance<MotionClipAsset>();
            asset.clip = clip;
            asset.lightMaterial = art.Light;
            asset.whiteMaterial = art.White;
            if (isNew) AssetDatabase.CreateAsset(asset, path);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            var names = clip.moves.Select(m => m.part).Concat(clip.bursts.SelectMany(b => b.starts).Select(s => s.part)).Where(n => !string.IsNullOrEmpty(n)).Distinct();
            return $"{path}: {clip.seconds:0.##} s, {clip.moves.Count} moves, {clip.bursts.Count} effects. Bind these parts, then Play: {string.Join(", ", names)}";
        }

        internal static string BuildUi(string folder, string path, string textPrefab)
        {
            if (!path.StartsWith("Assets/") || !path.EndsWith(".prefab")) throw new ArgumentException("the result must be Assets/….prefab");
            var files = Directory.Exists(folder) ? Directory.GetFiles(folder, "picked*.json").OrderBy(f => f, StringComparer.Ordinal).ToArray() : Array.Empty<string>();
            if (files.Length == 0) throw new FileNotFoundException("no picked_….json in " + folder + ". Export with film.py numbers … --all " + folder);
            var exports = files.Select(PreviewExport.Read).ToList();
            if (exports.Select(e => e.version).Distinct().Count() > 1) throw new InvalidOperationException("the folder holds more than one version: " + string.Join(", ", exports.Select(e => e.version).Distinct()));

            var art = new Art(folder, Folder(path));
            var root = new GameObject(Path.GetFileNameWithoutExtension(path), typeof(RectTransform));
            try
            {
                var rect = (RectTransform)root.transform;
                (rect.anchorMin, rect.anchorMax, rect.sizeDelta) = (Vector2.zero, Vector2.one, Vector2.zero);
                var player = root.AddComponent<MotionPlayer>();
                player.lightMaterial = art.Light;
                var made = new Dictionary<string, MotionPlayer.Part>();
                var kinds = new Dictionary<string, PreviewExport.Part>();
                var text = string.IsNullOrEmpty(textPrefab) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(textPrefab) ?? throw new FileNotFoundException("no prefab at " + textPrefab);
                var filled = new HashSet<string>(exports.SelectMany(e => e.moves).Where(m => m.property == "fill").Select(m => m.part).Concat(exports.SelectMany(e => e.parts).Where(p => p.fill < 1).Select(p => p.name)));
                var flashed = new HashSet<string>(exports.SelectMany(e => e.moves).Where(m => m.property == "flash").Select(m => m.part));
                var font = art.Font(exports[0].font);

                foreach (var export in exports)
                foreach (var part in export.parts)
                {
                    if (kinds.TryGetValue(part.name, out var before))
                    {
                        if (before.kind != part.kind || before.@in != part.@in) throw new InvalidOperationException($"\"{part.name}\" is a {before.kind} in one state and a {part.kind} in another, or belongs to another part. Give them two names in page.js");
                        continue;
                    }

                    kinds[part.name] = part;
                    var parent = string.IsNullOrEmpty(part.@in) ? root.transform : made[part.@in].target;
                    made[part.name] = MakePart(part, parent, export.screen, art, font, text, filled.Contains(part.name), flashed.Contains(part.name));
                    player.parts.Add(made[part.name]);
                }

                // One state from the first moment that shows it.
                foreach (var export in exports)
                {
                    if (player.states.Exists(s => s.name == export.state)) continue;
                    var here = export.parts.ToDictionary(p => p.name);
                    var state = new MotionPlayer.State { name = export.state };
                    for (int i = 0; i < player.parts.Count; i++)
                        state.poses.Add(here.TryGetValue(player.parts[i].name, out var p) ? MakePose(i, p, player.parts[i], here, export.screen, art) : new MotionPlayer.Pose { part = i, shown = false });
                    player.states.Add(state);
                }

                // The same motion in every state is kept once, under the moment's name.
                foreach (var moment in exports.GroupBy(e => e.moment))
                {
                    var clips = moment.Select(e => e.ToClip(moment.Key, art.Texture, art.Sprite)).ToList();
                    if (clips.Select(c => JsonUtility.ToJson(c)).Distinct().Count() == 1) player.clips.Add(clips[0]);
                    else
                        foreach (var (export, clip) in moment.Zip(clips, (e, c) => (e, c)))
                        {
                            clip.name = export.state + "/" + moment.Key;
                            player.clips.Add(clip);
                        }
                }

                player.Show(player.states[0].name);
                PrefabUtility.SaveAsPrefabAsset(root, path, out bool saved);
                if (!saved) throw new IOException("could not save " + path);
                AssetDatabase.SaveAssets();
                string result = $"{path}: {player.parts.Count} parts, states {string.Join(", ", player.states.Select(s => s.name))}, moments {string.Join(", ", player.clips.Select(c => c.name))}";
                var buttons = kinds.Values.Where(p => p.button != null && p.button.Exists).Select(p => $"{p.name} ({(string.IsNullOrEmpty(p.button.does) ? "then: " + (p.button.state + " " + p.button.moment).Trim() : p.button.does)})").ToList();
                if (buttons.Count > 0) result += "\nbuttons for Clicked: " + string.Join(", ", buttons);
                var numbers = exports.SelectMany(e => e.moves).Where(m => m.property == "count").Select(m => m.part).Distinct().ToList();
                if (numbers.Count > 0) result += "\nnumbers for SetNumber: " + string.Join(", ", numbers);
                if (art.StandIns.Count > 0) result += "\nstand-in art to replace: " + string.Join(", ", art.StandIns);
                int boxes = kinds.Values.Count(p => p.kind == "box");
                if (boxes > 0) result += $"\n{boxes} plain boxes stand for art";
                return result;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static MotionPlayer.Part MakePart(PreviewExport.Part p, Transform parent, PreviewExport.Size screen, Art art, Font font, GameObject textPrefab, bool filled, bool flashed)
        {
            bool isText = p.kind == "text";
            var owner = isText && textPrefab != null ? UnityEngine.Object.Instantiate(textPrefab) : new GameObject(p.name, typeof(RectTransform));
            owner.name = p.name;
            var rect = (RectTransform)owner.transform;
            rect.SetParent(parent, false);
            var part = new MotionPlayer.Part { name = p.name, target = rect, before = p.before, after = p.after };
            Anchor(rect, p, screen, parent.GetComponent<MotionPlayer>() != null);

            if (isText)
            {
                part.label = textPrefab != null ? owner.GetComponents<Component>().FirstOrDefault(c => c is Text || c.GetType().Name.StartsWith("TextMeshPro")) ?? throw new InvalidOperationException(textPrefab.name + " has no text on its root") : MakeText(owner, p, font);
                if (part.label is Graphic graphic) graphic.raycastTarget = false;
            }
            else if (p.kind != "group")
            {
                var holder = rect;
                if (filled)
                {
                    var mask = Child("mask", rect, typeof(RectMask2D));
                    part.mask = mask.GetComponent<RectMask2D>();
                    holder = Child("picture", mask);
                }

                part.skin = MakeImage(holder.gameObject, p, art);
                bool taps = p.button != null && p.button.Exists;
                part.skin.raycastTarget = taps || p.kind == "box" && p.whole_screen; // a dark layer keeps taps from what is behind it
                if (flashed)
                {
                    var flash = MakeImage(Child("flash", holder).gameObject, p, art);
                    (flash.material, flash.color, flash.raycastTarget) = (art.White, Color.clear, false);
                    part.flash = flash;
                }

                if (taps)
                {
                    var button = owner.AddComponent<Button>();
                    (button.targetGraphic, button.transition) = (part.skin, Selectable.Transition.None); // the page's own motion answers
                }
            }

            return part;
        }

        /// <summary>Parts near the top or foot stay there on every screen shape; what covers the design covers every screen.</summary>
        private static void Anchor(RectTransform rect, PreviewExport.Part p, PreviewExport.Size screen, bool onScreen)
        {
            rect.pivot = new Vector2(p.pivot[0], 1 - p.pivot[1]);
            var anchor = new Vector2(.5f, .5f);
            if (onScreen && !p.whole_screen) anchor.y = p.y < screen.h * .18f ? 1 : p.y > screen.h * .82f ? 0 : .5f;
            (rect.anchorMin, rect.anchorMax) = onScreen && p.whole_screen ? (Vector2.zero, Vector2.one) : (anchor, anchor);
        }

        private static MotionPlayer.Pose MakePose(int index, PreviewExport.Part p, MotionPlayer.Part part, Dictionary<string, PreviewExport.Part> all, PreviewExport.Size screen, Art art)
        {
            var rect = (RectTransform)part.target;
            var position = new Vector2(0, 0);
            Vector2 middle; // of what it belongs to
            if (string.IsNullOrEmpty(p.@in)) middle = new Vector2(screen.w, screen.h) / 2;
            else middle = new Vector2(all[p.@in].w, all[p.@in].h) / 2;
            position.x = p.x - middle.x;
            position.y = middle.y - p.y;
            if (string.IsNullOrEmpty(p.@in) && !p.whole_screen) position.y += (.5f - rect.anchorMin.y) * screen.h;
            position += new Vector2((p.pivot[0] - .5f) * p.w, (.5f - p.pivot[1]) * p.h);
            return new MotionPlayer.Pose
            {
                part = index, position = position, size = p.whole_screen && string.IsNullOrEmpty(p.@in) ? new Vector2(p.w - screen.w, p.h - screen.h) : new Vector2(p.w, p.h),
                scale = p.scale, turn = p.turn, alpha = p.alpha, fill = p.fill, count = p.count, fontSize = p.size, text = p.text, colour = p.kind == "picture" ? Color.white : PreviewExport.Colour(p.colour),
                sprite = p.kind == "picture" ? art.Sprite(p.file) : null
            };
        }

        private static RectTransform Child(string name, RectTransform parent, params Type[] components)
        {
            var rect = (RectTransform)new GameObject(name, new[] { typeof(RectTransform) }.Concat(components).ToArray()).transform;
            rect.SetParent(parent, false);
            (rect.anchorMin, rect.anchorMax, rect.sizeDelta) = (Vector2.zero, Vector2.one, Vector2.zero);
            return rect;
        }

        private static Image MakeImage(GameObject owner, PreviewExport.Part p, Art art)
        {
            var image = owner.AddComponent<Image>();
            if (p.kind == "picture")
            {
                image.sprite = art.Sprite(p.file);
                bool sliced = p.slice && image.sprite != null && image.sprite.border != Vector4.zero;
                image.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
                if (sliced) image.pixelsPerUnitMultiplier = 1 / Mathf.Max(.01f, p.border);
            }
            else if (p.round > 0)
            {
                image.sprite = art.Round;
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = Art.RoundRadius / Mathf.Min(p.round, Mathf.Min(p.w, p.h) / 2);
            }

            return image;
        }

        private static Text MakeText(GameObject owner, PreviewExport.Part p, Font font)
        {
            var text = owner.AddComponent<Text>();
            text.font = font;
            text.alignment = p.align == "left" ? TextAnchor.MiddleLeft : p.align == "right" ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter;
            text.horizontalOverflow = p.wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            // The page draws the letters over their drop over the ring. Unity draws later components further back.
            if (p.drop != null && p.drop.units > 0)
            {
                var drop = owner.AddComponent<Shadow>();
                (drop.effectColor, drop.effectDistance, drop.useGraphicAlpha) = (PreviewExport.Colour(p.drop.colour), new Vector2(0, -p.drop.units), true);
            }

            if (p.outline == null || p.outline.units <= 0) return text;
            var ring = owner.AddComponent<Outline>();
            (ring.effectColor, ring.effectDistance, ring.useGraphicAlpha) = (PreviewExport.Colour(p.outline.colour), new Vector2(p.outline.units, -p.outline.units), true);
            return text;
        }

        private static string Folder(string path)
        {
            string folder = Path.GetDirectoryName(path)?.Replace('\\', '/') + "/" + Path.GetFileNameWithoutExtension(path) + "_art";
            return folder;
        }
    }
}

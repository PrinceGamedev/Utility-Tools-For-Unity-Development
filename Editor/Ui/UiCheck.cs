using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if UTILITYTOOLS_TMP
using TMPro;
#endif
using Object = UnityEngine.Object;

namespace UtilityTools.Ui
{
    /// <summary>
    /// Finds what sits a little off the middle, or leaves the screen, on a phone, a tall phone and a tablet. It works on copies in a scene of
    /// its own, so nothing in the project changes. What is measured is what is drawn: a text by its capitals, a picture by its solid part.
    /// The same rules as the preview page's check (rules.js).
    /// </summary>
    internal static class UiCheck
    {
        private const string Usage = "ui.check [<Assets/….prefab> | <name of an object in the scene>]: centring and what leaves the screen, on the design size, a tall phone and a tablet. " +
                                     "Without a name: every canvas that is switched on. Meant to be so? One line in " + Allowed + ": <the part's path>: <why>";
        private const string Allowed = ".claude/workflow/ui-check-ok.txt";
        private const int MostLines = 60;

        internal sealed class Part
        {
            public Graphic graphic;
            public Rect box;                 // on the canvas, y upwards
            public Part parent;
            public bool text;
            public string path;
            public float Area => box.width * box.height;
        }

        [AgentCommand("ui.check", Usage)]
        private static string Check(string arguments)
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("not in Play Mode: a copy of a screen would run its scripts. `stop` first");
            string what = arguments.Trim();
            var sources = Sources(what);
            if (sources.Count == 0) throw new ArgumentException(what.Length == 0 ? "no canvas is switched on in the open scenes" : $"no prefab or object \"{what}\". Usage: {Usage}");
            var allowed = File.Exists(Allowed) ? File.ReadAllLines(Allowed).Select(l => l.Split(new[] { ": " }, 2, StringSplitOptions.None)[0].Trim()).Where(l => l.Length > 0 && l[0] != '#').ToList() : new List<string>();
            var found = new Dictionary<string, List<string>>();
            int parts = 0;
            var empty = new List<string>();
            foreach (GameObject source in sources)
                foreach (var shape in ShapesOf(source))
                {
                    List<string> problems = Measure(source, shape.size, out int seen, ref parts);
                    if (seen == 0 && !empty.Contains(source.name)) empty.Add(source.name);
                    foreach (string problem in problems)
                    {
                        if (allowed.Any(a => problem.Contains("\"" + a + "\""))) continue;
                        if (!found.TryGetValue(problem, out var where)) found[problem] = where = new List<string>();
                        if (!where.Contains(shape.name)) where.Add(shape.name);
                    }
                }

            if (parts == 0) throw new InvalidOperationException($"NOT CHECKED: nothing is drawn in {string.Join(", ", empty)}. Is it filled by a script? Then check it where it is filled");
            var text = new StringBuilder(found.Count == 0 ? "ok, " : $"{found.Count} to look at, ");
            if (empty.Count > 0) text.Append($"NOT CHECKED, nothing is drawn: {string.Join(", ", empty)}; ");
            text.Append($"{parts} parts measured in {string.Join(", ", sources.Select(s => s.name).Take(6))}{(sources.Count > 6 ? " and more" : "")}. Not checked: the notch, and what a script places while the game runs");
            foreach (var problem in found.Take(MostLines)) text.Append($"\n{problem.Key}   [{string.Join(", ", problem.Value)}]");
            if (found.Count > MostLines) text.Append($"\nand {found.Count - MostLines} more: check one screen by its name");
            return text.ToString();
        }

        private static List<GameObject> Sources(string what)
        {
            if (what.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(what);
                return prefab == null ? new List<GameObject>() : new List<GameObject> { prefab };
            }

            var roots = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Where(s => s.isLoaded).SelectMany(s => s.GetRootGameObjects()).ToList();
            if (what.Length > 0) return roots.SelectMany(r => r.GetComponentsInChildren<RectTransform>(true)).Where(t => t.name == what).Take(1).Select(t => t.gameObject).ToList();
            return roots.SelectMany(r => r.GetComponentsInChildren<Canvas>(false)).Where(c => c.isRootCanvas && c.renderMode != RenderMode.WorldSpace && c.isActiveAndEnabled).Select(c => c.gameObject).ToList();
        }

        private static CanvasScaler ScalerOf(GameObject source)
        {
            var own = source.GetComponentInParent<CanvasScaler>(true);
            if (own != null && own.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize) return own;
            // A prefab does not know its canvas: the one the open scene uses most.
            return Object.FindObjectsByType<CanvasScaler>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(s => s.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
                .GroupBy(s => (s.referenceResolution, s.matchWidthOrHeight)).OrderByDescending(g => g.Count()).Select(g => g.First()).FirstOrDefault();
        }

        private static IEnumerable<(string name, Vector2 size)> ShapesOf(GameObject source)
        {
            CanvasScaler scaler = ScalerOf(source);
            Vector2 design = scaler != null ? scaler.referenceResolution : new Vector2(1080f, 1920f);
            bool wide = design.x > design.y;
            foreach (var (name, w, h) in new[] { ("design", design.x, design.y), ("tall phone", 1080f, 2640f), ("tablet", 1536f, 2048f) })
            {
                var screen = name != "design" && wide ? new Vector2(h, w) : new Vector2(w, h);
                yield return (name, scaler == null ? new Vector2(design.x, design.x * screen.y / screen.x) : CanvasSize(screen, design, scaler.screenMatchMode, scaler.matchWidthOrHeight));
            }
        }

        /// <summary>The canvas a screen gives, as Unity's Canvas Scaler works it out.</summary>
        internal static Vector2 CanvasSize(Vector2 screen, Vector2 design, CanvasScaler.ScreenMatchMode mode, float match)
        {
            float x = screen.x / design.x, y = screen.y / design.y;
            float k = mode == CanvasScaler.ScreenMatchMode.Expand ? Mathf.Min(x, y) : mode == CanvasScaler.ScreenMatchMode.Shrink ? Mathf.Max(x, y) : Mathf.Pow(x, 1f - match) * Mathf.Pow(y, match);
            return screen / k;
        }

        /// <summary>All that is wrong with a copy of this screen on a canvas of this size.</summary>
        internal static List<string> Measure(GameObject source, Vector2 size, out int seen, ref int parts)
        {
            Scene scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var board = new GameObject("canvas", typeof(Canvas));
                SceneManager.MoveGameObjectToScene(board, scene);
                var canvas = board.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;      // only then its size is ours to choose
                canvas.additionalShaderChannels = (AdditionalCanvasShaderChannels)~0;
                var room = (RectTransform)board.transform;
                room.sizeDelta = size;

                GameObject copy = Object.Instantiate(source, room, false);
                copy.name = source.name;
                copy.SetActive(true);
                foreach (var scaler in copy.GetComponentsInChildren<CanvasScaler>(true)) scaler.enabled = false;
                if (copy.TryGetComponent(out Canvas own) && source.GetComponentInParent<Canvas>(true) is Canvas from && from.gameObject == source && from.isRootCanvas)
                {
                    var whole = (RectTransform)copy.transform;      // a root canvas has the size of the screen, and no place of its own
                    // In a saved scene its pivot can be in the corner: Unity puts that right only while it draws the canvas.
                    (whole.pivot, whole.localScale, whole.localRotation) = (Vector2.one / 2f, Vector3.one, Quaternion.identity);
                    (whole.anchorMin, whole.anchorMax, whole.offsetMin, whole.offsetMax) = (Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                    whole.anchoredPosition3D = Vector3.zero;
                }

                Open(copy.transform);

                for (int i = 0; i < 2; i++)      // sizes that depend on each other settle in the second round
                {
                    foreach (var group in copy.GetComponentsInChildren<LayoutGroup>().Reverse()) LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)group.transform);
                    Canvas.ForceUpdateCanvases();
                }

                var all = Drawn(copy, room);
                parts += seen = all.Count;
                return Problems(all, room.rect, copy, room);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        /// <summary>A closed popup is see-through, or its body is switched off or small. The copy is opened as far as that; deeper parts stay as they are, they are states.</summary>
        private static void Open(Transform screen)
        {
            bool Seen() => screen.GetComponentsInChildren<Graphic>(false).Count(g => g.isActiveAndEnabled && AlphaOf(g) >= 0.05f && g.transform.lossyScale.x > 0.01f) > 2;
            var level = new List<Transform> { screen };
            for (int depth = 0; depth < 3 && !Seen() && level.Count > 0; depth++)
            {
                foreach (Transform t in level)
                {
                    // one of several is one state of them: only a body that stands alone is opened
                    if (depth > 0 && !t.gameObject.activeSelf && level.Any(o => o != t && o.parent == t.parent && !o.gameObject.activeSelf)) continue;
                    t.gameObject.SetActive(true);
                    if (t.TryGetComponent(out CanvasGroup group)) group.alpha = 1f;
                    if (Mathf.Abs(t.localScale.x) < 0.01f) t.localScale = Vector3.one;
                }

                level = level.SelectMany(t => t.Cast<Transform>()).ToList();
            }
        }

        // ------------------------------------------------------------ what is drawn, and where

        private static List<Part> Drawn(GameObject screen, RectTransform room)
        {
            var parts = new List<Part>();
            var known = new Dictionary<Transform, Part>();
            foreach (Graphic g in screen.GetComponentsInChildren<Graphic>(false))      // parents come before their children
            {
                if (!g.isActiveAndEnabled || AlphaOf(g) < 0.05f || Mathf.Abs(Mathf.DeltaAngle(0f, g.transform.eulerAngles.z)) > 1f) continue;
                if (!TryBox(g, room, out Rect box, out bool text) || box.width < 1f || box.height < 1f) continue;
                Part parent = null;
                for (Transform t = g.transform.parent; t != null && parent == null; t = t.parent) known.TryGetValue(t, out parent);
                known[g.transform] = new Part { graphic = g, box = box, parent = parent, text = text, path = PathOf(g.transform, screen.transform) };
                parts.Add(known[g.transform]);
            }

            return parts;
        }

        private static float AlphaOf(Graphic g)
        {
            float alpha = g.color.a;
            for (Transform t = g.transform; t != null; t = t.parent)
                if (t.TryGetComponent(out CanvasGroup group) && group.enabled)
                {
                    alpha *= group.alpha;
                    if (group.ignoreParentGroups) break;
                }
            return g is Image image && image.sprite == null && image.color.a < 0.05f ? 0f : alpha;
        }

        private static bool TryBox(Graphic g, RectTransform room, out Rect box, out bool text)
        {
            Rect own = g.rectTransform.rect;
            text = false;
#if UTILITYTOOLS_TMP
            if (g is TMP_Text tmp)
            {
                text = true;
                tmp.ForceMeshUpdate(true);
                box = default;
                var info = tmp.textInfo;
                Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
                for (int i = 0; info != null && i < info.characterCount; i++)
                {
                    var c = info.characterInfo[i];
                    if (!c.isVisible) continue;
                    float cap = c.fontAsset != null ? c.fontAsset.faceInfo.capLine * c.scale : c.ascender - c.baseLine;      // by the capitals: that is what the eye centres
                    min = Vector2.Min(min, new Vector2(c.bottomLeft.x, c.baseLine));
                    max = Vector2.Max(max, new Vector2(c.topRight.x, c.baseLine + cap));
                }

                if (min.x > max.x) return false;
                box = On(room, g.rectTransform, Rect.MinMaxRect(min.x, min.y, max.x, max.y));
                return true;
            }
#endif
            if (g is Text old)
            {
                text = true;
                box = default;
                var words = old.cachedTextGenerator;
                words.PopulateWithErrors(old.text, old.GetGenerationSettings(own.size), old.gameObject);
                if (words.vertexCount < 4 || string.IsNullOrWhiteSpace(old.text)) return false;
                float k = 1f / old.pixelsPerUnit;
                // Four corners a letter. Spaces, and in some Unity versions an extra last one, have no size.
                var spots = Enumerable.Range(0, words.vertexCount / 4).Select(i => words.verts.Skip(i * 4).Take(4).Select(v => (Vector2)v.position * k).ToList())
                    .Where(q => q.Max(p => p.x) - q.Min(p => p.x) > 0.01f).SelectMany(q => q).ToList();
                if (spots.Count == 0) return false;
                box = On(room, g.rectTransform, Rect.MinMaxRect(spots.Min(p => p.x), spots.Min(p => p.y), spots.Max(p => p.x), spots.Max(p => p.y)));
                return true;
            }

            if (g is Image image && image.sprite != null && image.type == Image.Type.Simple)
            {
                Vector2 picture = image.sprite.rect.size;
                if (image.preserveAspect && picture.x > 0f && own.width > 0f && own.height > 0f)
                {
                    float k = Mathf.Min(own.width / picture.x, own.height / picture.y);
                    Vector2 fit = picture * k, pivot = g.rectTransform.pivot;
                    own = new Rect(own.x + (own.width - fit.x) * pivot.x, own.y + (own.height - fit.y) * pivot.y, fit.x, fit.y);
                }

                Rect solid = SolidOf(image.sprite);
                own = new Rect(own.x + own.width * solid.x, own.y + own.height * solid.y, own.width * solid.width, own.height * solid.height);
            }

            box = On(room, g.rectTransform, own);
            return true;
        }

        private static readonly Dictionary<Sprite, Rect> Solids = new Dictionary<Sprite, Rect>();

        /// <summary>The part of the picture one can see, as shares of it: a soft shadow and an empty margin don't count.</summary>
        internal static Rect SolidOf(Sprite sprite)
        {
            if (Solids.TryGetValue(sprite, out Rect known)) return known;
            var all = new Rect(0f, 0f, 1f, 1f);
            Texture2D from = sprite.texture;
            Rect at = sprite.packed && sprite.packingMode == SpritePackingMode.Tight ? default : sprite.textureRect;
            if (from == null || at.width < 2f || at.height < 2f) return Solids[sprite] = all;
            int w = Mathf.Clamp(Mathf.RoundToInt(at.width), 2, 256), h = Mathf.Clamp(Mathf.RoundToInt(at.height), 2, 256);
            RenderTexture small = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32), before = RenderTexture.active;
            var read = new Texture2D(w, h, TextureFormat.RGBA32, false);
            try
            {
                Graphics.Blit(from, small, new Vector2(at.width / from.width, at.height / from.height), new Vector2(at.x / from.width, at.y / from.height));
                RenderTexture.active = small;
                read.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                Color32[] pixels = read.GetPixels32();
                int left = w, right = -1, low = h, high = -1;
                for (int i = 0; i < pixels.Length; i++)
                {
                    if (pixels[i].a < 150) continue;
                    left = Mathf.Min(left, i % w);
                    right = Mathf.Max(right, i % w);
                    low = Mathf.Min(low, i / w);
                    high = Mathf.Max(high, i / w);
                }

                if (right < 0) return Solids[sprite] = all;      // soft all over: a glow
                // the cut-out may leave empty rims of the drawn picture out
                Vector2 whole = sprite.rect.size, offset = sprite.textureRectOffset;
                return Solids[sprite] = new Rect((offset.x + (float)left / w * at.width) / whole.x, (offset.y + (float)low / h * at.height) / whole.y,
                    (float)(right - left + 1) / w * at.width / whole.x, (float)(high - low + 1) / h * at.height / whole.y);
            }
            finally
            {
                RenderTexture.active = before;
                RenderTexture.ReleaseTemporary(small);
                Object.DestroyImmediate(read);
            }
        }

        private static Rect On(RectTransform room, RectTransform part, Rect own)
        {
            Matrix4x4 to = room.worldToLocalMatrix * part.localToWorldMatrix;
            Vector2 a = to.MultiplyPoint3x4(own.min), b = to.MultiplyPoint3x4(own.max);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        private static string PathOf(Transform t, Transform root)
        {
            string path = t.name;
            for (t = t == root ? null : t.parent; t != null; t = t == root ? null : t.parent) path = t.name + "/" + path;
            return path;
        }

        // ------------------------------------------------------------ what is wrong

        private static List<string> Problems(List<Part> all, Rect screen, GameObject copy, RectTransform room)
        {
            var found = new List<string>();
            foreach (var family in all.GroupBy(p => p.parent)) Centring(family.Key, family.ToList(), screen, found);

            bool Inside(Component c) => c.GetComponentInParent<ScrollRect>() != null;
            foreach (Part p in all.Where(p => p.text && !Inside(p.graphic)))
                if (Out(p.box, screen, out string side)) found.Add($"text \"{p.path}\" leaves the screen {side}");
            var buttons = copy.GetComponentsInChildren<Selectable>(false).Where(b => b.targetGraphic != null && all.Any(p => p.graphic == b.targetGraphic) && !Inside(b)).ToList();
            var boxes = buttons.Select(b => On(room, (RectTransform)b.transform, ((RectTransform)b.transform).rect)).ToList();
            for (int i = 0; i < buttons.Count; i++)
            {
                if (Out(boxes[i], screen, out string side)) found.Add($"button \"{PathOf(buttons[i].transform, copy.transform)}\" leaves the screen {side}");
                for (int j = i + 1; j < buttons.Count; j++)
                {
                    if (buttons[i].transform.IsChildOf(buttons[j].transform) || buttons[j].transform.IsChildOf(buttons[i].transform)) continue;
                    if (buttons[i].transform.parent != buttons[j].transform.parent) continue;      // another popup lies over this one on purpose
                    float w = Mathf.Min(boxes[i].xMax, boxes[j].xMax) - Mathf.Max(boxes[i].x, boxes[j].x), h = Mathf.Min(boxes[i].yMax, boxes[j].yMax) - Mathf.Max(boxes[i].y, boxes[j].y);
                    if (w > 4f && h > 4f && w * h > 0.05f * Mathf.Min(boxes[i].width * boxes[i].height, boxes[j].width * boxes[j].height))
                        found.Add($"buttons \"{PathOf(buttons[i].transform, copy.transform)}\" and \"{PathOf(buttons[j].transform, copy.transform)}\" lie on each other");
                }
            }

            return found.Distinct().ToList();
        }

        private static bool Out(Rect box, Rect screen, out string side)
        {
            const float e = 3f;
            side = box.x < screen.x - e ? "on the left" : box.xMax > screen.xMax + e ? "on the right" : box.yMax > screen.yMax + e ? "at the top" : box.y < screen.y - e ? "at the foot" : "";
            return side.Length > 0 && box.Overlaps(screen);      // wholly outside: parked there until it slides in
        }

        /// <summary>Only what is nearly in the middle is a mistake; what is far from it is meant to be there.</summary>
        internal static void Centring(Part parent, List<Part> children, Rect screen, List<string> found)
        {
            Rect home = parent?.box ?? screen;
            string where = parent == null ? "on the screen" : $"in \"{Short(parent.path)}\"";
            var small = children.Where(c => c.box.width < home.width * 0.97f && !(c.box.height > home.height * 0.9f && c.box.width > home.width * 0.9f)).ToList();
            // Pictures that lie on each other are one thing: the largest stands for them.
            small = small.Where(c => !small.Any(q => q != c && q.Area > c.Area * 1.05f && !(q.text && !c.text) && q.box.Contains(c.box.center) && !c.text)).ToList();

            var bands = new List<List<Part>>();
            foreach (Part c in small.OrderByDescending(c => c.box.center.y))
            {
                var band = bands.Find(l => l.All(q => Mathf.Min(c.box.yMax, q.box.yMax) - Mathf.Max(c.box.y, q.box.y) > 0.6f * Mathf.Min(c.box.height, q.box.height)));
                if (band != null) band.Add(c);
                else bands.Add(new List<Part> { c });
            }

            foreach (var whole in bands)
            {
                var band = whole.Where(p => !whole.Any(q => q != p && q.Area > p.Area * 2f && q.box.Overlaps(p.box))).OrderBy(p => p.box.x).ToList();
                bool apart = Enumerable.Range(1, band.Count - 1).Any(i => band[i].box.x - band[i - 1].box.xMax > Mathf.Max(band[i].box.height, band[i - 1].box.height));
                Rect all = Rect.MinMaxRect(band.Min(p => p.box.x), band.Min(p => p.box.y), band.Max(p => p.box.xMax), band.Max(p => p.box.yMax));
                float x = all.center.x - home.center.x, y = all.center.y - home.center.y, least = Mathf.Max(3f, home.width * (parent != null ? 0.012f : 0.004f)), most = home.width * (parent != null ? 0.07f : 0.02f);
                if (!apart && Mathf.Abs(x) > least && Mathf.Abs(x) < most) found.Add($"{Names(band)}: {Px(x)} too far {(x > 0f ? "right" : "left")} {where}");
                if (parent != null && bands.Count == 1 && Mathf.Abs(y) > Mathf.Max(3f, home.height * (band.Any(p => p.text) ? 0.045f : 0.02f)) && Mathf.Abs(y) < home.height * 0.16f)
                    found.Add($"{Names(band)}: {Px(y)} too {(y > 0f ? "high" : "low")} {where}");
                if (parent == null) continue;
                foreach (Part p in band.Skip(1))
                {
                    float off = p.box.center.y - band[0].box.center.y, lower = Mathf.Min(p.box.height, band[0].box.height);
                    if (Mathf.Abs(off) > Mathf.Max(3f, lower * 0.1f) && Mathf.Abs(off) < lower * 0.4f && p.box.x >= band[0].box.xMax - 1f) found.Add($"\"{p.path}\" is {Px(off)} {(off > 0f ? "higher" : "lower")} than \"{Short(band[0].path)}\" beside it");
                }
            }
        }

        private static string Px(float v) => Mathf.Abs(v).ToString("0.#", CultureInfo.InvariantCulture) + " px";
        private static string Short(string path) => path.Split('/').Last();
        private static string Names(List<Part> band) => string.Join(" + ", band.Take(3).Select((p, i) => $"\"{(i == 0 ? p.path : Short(p.path))}\"")) + (band.Count > 3 ? $" and {band.Count - 3} more" : "");
    }
}

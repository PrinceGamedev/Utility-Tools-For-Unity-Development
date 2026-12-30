using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
#if UTILITYTOOLS_TMP
using TMPro;
#endif
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace UtilityTools.Ui
{
    /// <summary>For UiMarks: the picture of the Game view, and what was visible where on it.</summary>
    internal static class UiMarkCapture
    {
        private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        private const int MostObjects = 15;

        // PlayModeView is what the Game view and the Device Simulator are built on. Unity has no public way to their picture.
        private static readonly Type View = typeof(EditorWindow).Assembly.GetType("UnityEditor.PlayModeView");
        private static readonly MethodInfo Main = View?.GetMethod("GetMainPlayModeView", Any, null, Type.EmptyTypes, null);
        private static readonly PropertyInfo Size = View?.GetProperty("targetSize", Any), Display = View?.GetProperty("targetDisplay", Any);
        private static readonly FieldInfo Drawn = View?.GetField("m_TargetTexture", Any);
        private static readonly MethodInfo Cameras = typeof(EditorGUIUtility).GetMethod("RenderPlayModeViewCamerasInternal", Any, null,
            new[] { typeof(RenderTexture), typeof(int), typeof(Vector2), typeof(bool), typeof(bool) }, null);

        /// <summary>The Game view or the Device Simulator that was used last, or null.</summary>
        public static EditorWindow GameWindow() => Main?.Invoke(null, null) as EditorWindow;

        /// <summary>How many times larger than the Game view a kept picture is drawn, so that it stays sharp when the person zooms in.</summary>
        public static int Sharpness(int width, int height) => Mathf.Clamp(6000 / Mathf.Max(1, width, height), 1, 4);

        /// <summary>Draws the Game view with its UI into picture, in its own resolution (or sharp: larger, scale says how much), in Edit and Play Mode. The AI Console's
        /// GameViewRender uses the same internal call. The picture belongs to the caller, who passes the same one again and destroys it.</summary>
        public static bool Render(ref RenderTexture picture, out string view, out string problem) => Render(ref picture, false, out _, out view, out problem);

        public static bool Render(ref RenderTexture picture, bool sharp, out int scale, out string view, out string problem)
        {
            scale = 1;
            view = "";
            problem = "This Unity version does not allow a picture of the Game view.";
            if (Main == null || Size == null || Display == null || Cameras == null) return false;

            EditorWindow window = GameWindow();
            if (window == null) { problem = "No Game view is open. Open one (Window > General > Game) and try again."; return false; }
            view = window.titleContent.text;

            var pixels = (Vector2)Size.GetValue(window);
            int w = Mathf.Max(1, (int)pixels.x), h = Mathf.Max(1, (int)pixels.y);
            if (sharp) scale = Sharpness(w, h);
            RenderTexture target = RenderTexture.GetTemporary(w * scale, h * scale, 24, RenderTextureFormat.ARGB32), before = RenderTexture.active;
            try
            {
                BatchCanvases();
                RenderTexture.active = target;
                GL.Clear(true, true, Color.black);
                RenderTexture.active = before;
                Cameras.Invoke(null, new object[] { target, (int)Display.GetValue(window), Vector2.zero, false, false });
                Upright(target, ref picture);
                problem = "";
                return true;
            }
            catch (Exception e)
            {
                problem = "The picture failed: " + (e.InnerException ?? e).Message;
                return false;
            }
            finally
            {
                RenderTexture.active = before;
                RenderTexture.ReleaseTemporary(target);
            }
        }

        /// <summary>Copies what the Game view has just drawn by itself, so nothing is drawn a second time. False when it is not on the
        /// screen (behind another tab: it does not draw then) or Unity keeps its picture elsewhere.</summary>
        public static bool Copy(ref RenderTexture picture, out string view)
        {
            EditorWindow window = GameWindow();
            view = window == null ? "" : window.titleContent.text;
            if (window == null || !window.hasFocus) return false;                              // hasFocus: the front tab of its dock, not the keyboard
            var drawn = Drawn?.GetValue(window) as RenderTexture;
            if (drawn == null || !drawn.IsCreated() || drawn.width < 2 || drawn.height < 2) return false;
            Upright(drawn, ref picture);
            return true;
        }

        private static void Upright(RenderTexture drawn, ref RenderTexture picture)
        {
            Fit(ref picture, drawn.width, drawn.height);
            bool flip = SystemInfo.graphicsUVStartsAtTop;                                      // Direct3D and Metal draw this one upside down
            RenderTexture before = RenderTexture.active;
            Graphics.Blit(drawn, picture, new Vector2(1f, flip ? -1f : 1f), new Vector2(0f, flip ? 1f : 0f));
            RenderTexture.active = before;
        }

        /// <summary>A picture of this size: the given one if it fits, else a new one. Smaller copies of it are kept too, so it looks clean when drawn small.</summary>
        public static void Fit(ref RenderTexture picture, int width, int height)
        {
            if (picture != null && picture.width == width && picture.height == height && picture.IsCreated()) return;
            if (picture != null) Object.DestroyImmediate(picture);
            picture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
                { name = "UI Marks", hideFlags = HideFlags.HideAndDontSave, useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear };
            picture.Create();
        }

        // Overlay UI is drawn only once Unity has batched its canvases; rendering any camera does that (see GameViewRender).
        private static void BatchCanvases()
        {
            Canvas.ForceUpdateCanvases();
            GameObject holder = EditorUtility.CreateGameObjectWithHideFlags("UI Marks canvas update", HideFlags.HideAndDontSave, typeof(Camera));
            RenderTexture small = RenderTexture.GetTemporary(16, 16, 0);
            try
            {
                var camera = holder.GetComponent<Camera>();
                camera.enabled = false;
                camera.cullingMask = 0;
                camera.targetTexture = small;
                camera.Render();
                camera.targetTexture = null;
            }
            finally
            {
                Object.DestroyImmediate(holder);
                RenderTexture.ReleaseTemporary(small);
            }
        }

        public static string OpenScenes() =>
            string.Join(", ", Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Where(s => s.isLoaded).Select(s => s.name));

        /// <summary>Every drawn UI part and world object, with its box in picture pixels from the top left.</summary>
        public static List<UiMarkObject> VisibleObjects(int width, int height)
        {
            var found = new List<UiMarkObject>();
            var screen = new Rect(0, 0, width, height);
            var corners = new Vector3[4];

            foreach (Graphic g in Object.FindObjectsByType<Graphic>(FindObjectsSortMode.None))
            {
                Canvas canvas = g.canvas;
                if (!g.isActiveAndEnabled || canvas == null || !canvas.isActiveAndEnabled || !InMainStage(g.gameObject)) continue;
                if (g.canvasRenderer.cull || g.canvasRenderer.GetInheritedAlpha() * g.color.a < 0.02f) continue;
                Canvas root = canvas.rootCanvas;
                Camera camera = CameraOf(root);
                g.rectTransform.GetWorldCorners(corners);
                string shows = WordsOf(g) is string words ? "\"" + words + "\"" : g is Text old ? "\"" + old.text + "\"" : g is Image image && image.sprite != null ? FileOf(image.sprite) : g is RawImage raw && raw.texture != null ? FileOf(raw.texture) : "";
                Keep(g, shows, canvas.sortingOrder * 10000 + g.depth, corners.Select(c => camera == null ? OnCanvas(root, c) : (Vector2)camera.WorldToViewportPoint(c)));
            }

            Camera[] cameras = ScreenCameras();
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!Draws(r)) continue;
                if (r is SpriteRenderer hidden && (hidden.sprite == null || hidden.color.a < 0.02f)) continue;
                Camera camera = CameraOf(r, cameras);
                if (camera == null) continue;
                Bounds b = r.bounds;
                Keep(r, r is SpriteRenderer sprite ? FileOf(sprite.sprite) : "", r.sortingOrder * 10000,
                    Enumerable.Range(0, 8).Select(i => (Vector2)camera.WorldToViewportPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)))));
            }
            return found;

            void Keep(Component c, string shows, int order, IEnumerable<Vector2> viewport)
            {
                Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
                foreach (Vector2 v in viewport)
                {
                    var p = new Vector2(v.x * width, (1f - v.y) * height);
                    min = Vector2.Min(min, p);
                    max = Vector2.Max(max, p);
                }
                Rect box = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
                if (box.width < 1f || box.height < 1f || !box.Overlaps(screen)) return;
                found.Add(new UiMarkObject
                {
                    path = PathOf(c.transform), kind = c.GetType().Name, shows = shows, id = c.gameObject.GetInstanceID(), order = order,
                    x = Mathf.Round(box.x), y = Mathf.Round(box.y), w = Mathf.Round(box.width), h = Mathf.Round(box.height),
                });
            }
        }

        /// <summary>What a box was drawn around: parts mostly inside it, or parts it mostly lies on. The best fit comes first.</summary>
        public static List<UiMarkObject> Under(List<UiMarkObject> all, Rect box)
        {
            float boxArea = Mathf.Max(1f, box.width * box.height);
            var hits = new List<(UiMarkObject part, float fit)>();
            foreach (UiMarkObject part in all)
            {
                Rect a = part.Area;
                float w = Mathf.Min(a.xMax, box.xMax) - Mathf.Max(a.xMin, box.xMin), h = Mathf.Min(a.yMax, box.yMax) - Mathf.Max(a.yMin, box.yMin);
                if (w <= 0f || h <= 0f) continue;
                float shared = w * h, area = a.width * a.height;
                if (shared < 0.5f * area && (shared < 0.5f * boxArea || area > 25f * boxArea)) continue;
                hits.Add((part, shared / (area + boxArea - shared)));
            }
            return hits.OrderByDescending(hit => hit.fit).Take(MostObjects).Select(hit => hit.part).ToList();
        }

        /// <summary>The object of a comment, if it is still there.</summary>
        public static GameObject Find(UiMarkObject part)
        {
            var known = EditorUtility.InstanceIDToObject(part.id) as GameObject;
            if (known != null && PathOf(known.transform) == part.path) return known;
            return Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t => PathOf(t) == part.path)?.gameObject;
        }

        /// <summary>The camera a canvas is placed by, or null when it lies straight on the screen.</summary>
        public static Camera CameraOf(Canvas root) =>
            root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera != null ? root.worldCamera : root.renderMode == RenderMode.WorldSpace ? Camera.main : null;

        public static Camera[] ScreenCameras() => Camera.allCameras.Where(c => c.targetTexture == null).OrderByDescending(c => c.depth).ToArray();

        public static Camera CameraOf(Renderer r, Camera[] cameras) => cameras.FirstOrDefault(c => (c.cullingMask & (1 << r.gameObject.layer)) != 0);

        public static bool Draws(Renderer r) => r.enabled && InMainStage(r.gameObject) && r.bounds.size != Vector3.zero &&
            !(r is ParticleSystemRenderer && r.GetComponent<ParticleSystem>().particleCount == 0);

        private static Vector2 OnCanvas(Canvas root, Vector3 corner)
        {
            Rect r = ((RectTransform)root.transform).rect;
            Vector3 local = root.transform.InverseTransformPoint(corner);
            return new Vector2((local.x - r.xMin) / r.width, (local.y - r.yMin) / r.height);
        }

        private static string WordsOf(Graphic g)
        {
#if UTILITYTOOLS_TMP
            if (g is TMP_Text text) return text.text;
#endif
            return null;
        }

        public static bool InMainStage(GameObject go) => StageUtility.GetStage(go) == StageUtility.GetMainStage();

        private static string FileOf(Object asset)
        {
            string path = AssetDatabase.GetAssetPath(asset);
            return string.IsNullOrEmpty(path) ? asset.name : path.EndsWith("/" + asset.name + ".png") ? path : path + " : " + asset.name;
        }

        // Scene/Parent/Child, with "[2]" behind a name that several children of one parent share.
        private static string PathOf(Transform t)
        {
            var names = new List<string>();
            for (Transform at = t; at != null; at = at.parent)
            {
                string name = at.name;
                if (at.parent != null)
                {
                    int same = 0, mine = 0;
                    foreach (Transform other in at.parent)
                    {
                        if (other == at) mine = same;
                        if (other.name == name) same++;
                    }
                    if (same > 1) name += $"[{mine}]";
                }
                names.Add(name);
            }
            names.Add(t.gameObject.scene.name);
            names.Reverse();
            return string.Join("/", names);
        }
    }
}

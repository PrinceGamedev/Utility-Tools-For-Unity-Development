using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace UtilityTools.Ui
{
    /// <summary>For UiMarks: where every visible part is, cheap enough for 15 times a second. Only Unity's raw values are kept; boxes in
    /// picture pixels are worked out later, for the few parts a comment is about.</summary>
    internal class UiMarkMotion
    {
        public struct Part
        {
            public int id, view;               // id: as in UiMarkObject. view: which canvas or camera places it
            public float alpha;
            public bool world;                 // centre and half are in the world, not in the part's own space
            public Vector3 centre, half;
            public Matrix4x4 at;
        }

        public class Snapshot
        {
            public Part[] parts = new Part[256];
            public int count;
            public readonly List<Matrix4x4> toView = new List<Matrix4x4>(), toCanvas = new List<Matrix4x4>();
        }

        private struct Target
        {
            public int id, view;
            public Transform transform;
            public Graphic graphic;
            public CanvasRenderer drawn;
            public Renderer renderer;
            public SpriteRenderer sprite;
        }

        private struct View { public Canvas root; public Camera camera; }

        public const int Round = 15;
        private const int FindEvery = 3;       // new parts are looked for on every third record
        private const float MostMs = 4f;
        private const int RestFor = 5 * Round; // too slow: tried again after this many records, a loading screen is over by then
        private static readonly Matrix4x4 HalfUp = Matrix4x4.TRS(new Vector3(0.5f, 0.5f, 0f), Quaternion.identity, new Vector3(0.5f, 0.5f, 1f));

        private readonly List<Target> _targets = new List<Target>();
        private readonly List<View> _views = new List<View>();
        private readonly Dictionary<Object, int> _viewOf = new Dictionary<Object, int>();
        private int _records, _slowRounds, _rested;
        private double _msSum;
        private int _msCount;

        /// <summary>What one record costs, on average since the last few.</summary>
        public float Ms { get; private set; }
        /// <summary>Recording everything takes too long now: for the next seconds only the parts asked for.</summary>
        public bool TooSlow { get; private set; }
        public int Parts { get; private set; }

        /// <summary>Keeps where everything is now. only: the parts that are recorded when everything would be too slow.</summary>
        public void Record(Snapshot into, ICollection<int> only)
        {
            long start = Stopwatch.GetTimestamp();
            into.count = 0;
            into.toView.Clear();
            into.toCanvas.Clear();
            if (TooSlow && ++_rested > RestFor) { TooSlow = false; _rested = _slowRounds = _msCount = _records = 0; _msSum = 0; }
            if (TooSlow) Find(only);
            else if (_records++ % FindEvery == 0) Find();

            foreach (View view in _views)
            {
                into.toView.Add(ToView(view));
                into.toCanvas.Add(view.root != null ? view.root.transform.worldToLocalMatrix : Matrix4x4.identity);
            }
            if (into.parts.Length < _targets.Count) into.parts = new Part[_targets.Count + 64];
            foreach (Target t in _targets)
            {
                if (t.transform == null) continue;                                             // destroyed since it was found
                var part = new Part { id = t.id, view = t.view, alpha = 1f };
                if (t.graphic != null)
                {
                    if (!t.graphic.isActiveAndEnabled) continue;
                    part.alpha = t.drawn.GetInheritedAlpha() * t.graphic.color.a;
                    Rect rect = ((RectTransform)t.transform).rect;
                    part.centre = rect.center;
                    part.half = rect.size * 0.5f;
                }
                else if (t.renderer != null)
                {
                    if (!t.renderer.enabled || !t.transform.gameObject.activeInHierarchy) continue;
                    if (t.sprite != null) part.alpha = t.sprite.color.a;
                    Bounds bounds = t.renderer.bounds;
                    part.world = true;
                    part.centre = bounds.center;
                    part.half = bounds.extents;
                }
                else continue;
                part.at = t.transform.localToWorldMatrix;
                into.parts[into.count++] = part;
            }

            Parts = into.count;
            if (_records <= FindEvery) return;                                                 // the first ones are slow while the code is being compiled
            _msSum += (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
            if (++_msCount < Round) return;
            Ms = (float)(_msSum / _msCount);
            _slowRounds = Ms > MostMs ? _slowRounds + 1 : 0;
            TooSlow |= _slowRounds == 2;                                                       // not because of one hitch
            _msSum = 0;
            _msCount = 0;
        }

        /// <summary>One part's box in picture pixels from the top left, its turn, its scale (on its canvas) and its alpha.</summary>
        public static bool Read(Snapshot from, int id, int width, int height, out Rect box, out float turn, out Vector2 scale, out float alpha)
        {
            box = default;
            turn = alpha = 0f;
            scale = Vector2.one;
            int i = 0;
            while (i < from.count && from.parts[i].id != id) i++;
            if (i == from.count) return false;

            Part part = from.parts[i];
            Matrix4x4 toView = part.world ? from.toView[part.view] : from.toView[part.view] * part.at;
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector4 p = toView * new Vector4(part.centre.x + ((corner & 1) == 0 ? -part.half.x : part.half.x), part.centre.y + ((corner & 2) == 0 ? -part.half.y : part.half.y),
                    part.centre.z + ((corner & 4) == 0 ? -part.half.z : part.half.z), 1f);
                if (p.w < 1e-6f) return false;                                                 // behind the camera
                var pixel = new Vector2(p.x / p.w * width, (1f - p.y / p.w) * height);
                min = Vector2.Min(min, pixel);
                max = Vector2.Max(max, pixel);
            }
            box = Rect.MinMaxRect(min.x, min.y, max.x, max.y);

            Matrix4x4 own = from.toCanvas[part.view] * part.at;
            turn = Mathf.Atan2(own.m10, own.m00) * Mathf.Rad2Deg;
            scale = new Vector2(new Vector2(own.m00, own.m10).magnitude, new Vector2(own.m01, own.m11).magnitude * (own.m00 * own.m11 - own.m01 * own.m10 < 0f ? -1f : 1f));
            alpha = part.alpha;
            return true;
        }

        private void Find()
        {
            _targets.Clear();
            _views.Clear();
            _viewOf.Clear();
            foreach (Graphic g in Object.FindObjectsByType<Graphic>(FindObjectsSortMode.None)) Take(g);
            Camera[] cameras = UiMarkCapture.ScreenCameras();
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)) Take(r, cameras);
        }

        private void Find(ICollection<int> only)
        {
            _targets.Clear();
            _views.Clear();
            _viewOf.Clear();
            if (only.Count == 0) return;
            Camera[] cameras = UiMarkCapture.ScreenCameras();
            foreach (int id in only)
            {
                var part = EditorUtility.InstanceIDToObject(id) as GameObject;
                if (part == null) continue;
                if (part.TryGetComponent(out Graphic g)) Take(g);
                else if (part.TryGetComponent(out Renderer r)) Take(r, cameras);
            }
        }

        private void Take(Graphic g)
        {
            Canvas canvas = g.canvas;
            if (canvas == null || !canvas.isActiveAndEnabled || !UiMarkCapture.InMainStage(g.gameObject)) return;
            Canvas root = canvas.rootCanvas;
            if (!_viewOf.TryGetValue(root, out int view)) view = AddView(root, new View { root = root, camera = UiMarkCapture.CameraOf(root) });
            _targets.Add(new Target { id = g.gameObject.GetInstanceID(), view = view, transform = g.rectTransform, graphic = g, drawn = g.canvasRenderer });
        }

        private void Take(Renderer r, Camera[] cameras)
        {
            if (!UiMarkCapture.Draws(r)) return;
            Camera camera = UiMarkCapture.CameraOf(r, cameras);
            if (camera == null) return;
            if (!_viewOf.TryGetValue(camera, out int view)) view = AddView(camera, new View { camera = camera });
            _targets.Add(new Target { id = r.gameObject.GetInstanceID(), view = view, transform = r.transform, renderer = r, sprite = r as SpriteRenderer });
        }

        private int AddView(Object key, View view)
        {
            _views.Add(view);
            return _viewOf[key] = _views.Count - 1;
        }

        // From the world to 0..1 on the picture, from the bottom left; divide by w.
        private static Matrix4x4 ToView(View view)
        {
            if (view.camera != null) return HalfUp * view.camera.projectionMatrix * view.camera.worldToCameraMatrix;
            if (view.root == null) return Matrix4x4.zero;                                      // destroyed since it was found
            Rect r = ((RectTransform)view.root.transform).rect;
            if (r.width <= 0f || r.height <= 0f) return Matrix4x4.zero;
            return Matrix4x4.Scale(new Vector3(1f / r.width, 1f / r.height, 1f)) * Matrix4x4.Translate(new Vector3(-r.xMin, -r.yMin, 0f)) * view.root.transform.worldToLocalMatrix;
        }
    }
}

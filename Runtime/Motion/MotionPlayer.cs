using System;
using System.Collections.Generic;
using System.Globalization;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
#if UTILITYTOOLS_TMP
using TMPro;
#endif

namespace UtilityTools.Motion
{
    /// <summary>
    /// Shows what was picked on a preview page and plays it with DOTween. <c>ui.build</c> makes a prefab with it, so no code repeats places, looks or motion.
    /// A game's own script only says what happens: <c>Show("ready", "open")</c>, <c>SetNumber("coins", 0, 50)</c>, <c>Clicked += …</c>.
    /// For things that already exist: <c>Bind("thing", block)</c>, then <c>Play(clipAsset)</c>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MotionPlayer : MonoBehaviour, IScreen
    {
        [Serializable]
        public sealed class Part
        {
            public string name;
            public Transform target;
            public CanvasGroup group;
            public Graphic skin;
            public Graphic flash;
            public RectMask2D mask;
            public Component label;
            public string before, after;
            internal SpriteRenderer Sprite, SpriteFlash;
            internal string Text;
        }

        /// <summary>How a part looks at rest in one state.</summary>
        [Serializable]
        public sealed class Pose
        {
            public int part;
            public bool shown = true;
            public Vector2 position, size;
            public float scale = 1, turn, alpha = 1, fill = 1, count, fontSize;
            public string text;
            public Sprite sprite;
            public Color colour = Color.white;
        }

        [Serializable]
        public sealed class State
        {
            public string name;
            public List<Pose> poses = new List<Pose>();
        }

        [SerializeField] internal List<Part> parts = new List<Part>();
        [SerializeField] internal List<State> states = new List<State>();
        [SerializeField] internal List<MotionClip> clips = new List<MotionClip>();
        [SerializeField] internal Material lightMaterial;
        [Tooltip("Unity units per design pixel, for things outside a canvas.")]
        public float unitsPerPixel = .01f;
        public bool unscaledTime = true;

        private readonly Dictionary<string, Pose> m_Rest = new Dictionary<string, Pose>();
        private readonly Dictionary<string, string> m_Texts = new Dictionary<string, string>();
        private readonly Dictionary<string, Counted> m_Numbers = new Dictionary<string, Counted>();
        private readonly HashSet<Counted> m_Counting = new HashSet<Counted>();
        private readonly List<Track> m_Tracks = new List<Track>();
        private readonly List<Running> m_Running = new List<Running>();
        private MotionClip m_Clip;
        private float m_Time;
        private Tween m_Tween;
        private Action m_Done;
        private bool m_Waiting, m_Ending;

        /// <summary>A number the game set. It shows where it comes from until its count was played, and from then on where it went.</summary>
        private sealed class Counted
        {
            public float From, To;
            public bool Played;
            public float AtRest => Played ? To : From;
        }

        private struct Track
        {
            public Part Part;
            public Pose Rest;
            public List<MotionMove>[] Moves; // by property
            public List<MotionChange> Changes;
        }

        private struct Running
        {
            public MotionParticleGraphic Graphic;
            public MotionParticleMesh Mesh;
            public float Start, End;
        }

        /// <summary>A button was tapped: its name on the page.</summary>
        public event Action<string> Clicked;

        public bool IsPlaying => m_Waiting || m_Ending || m_Tween != null && m_Tween.IsActive();
        public string CurrentState { get; private set; }
        /// <summary>Length of what was last played.</summary>
        public float Seconds => m_Clip?.seconds ?? 0;

        private void Awake()
        {
            foreach (var part in parts)
            {
                var button = part.target != null ? part.target.GetComponent<Button>() : null;
                if (button == null) continue;
                string name = part.name;
                button.onClick.AddListener(() => Clicked?.Invoke(name));
            }
        }

        /// <summary>Puts every part in a state's places and looks, then plays a moment, such as "open".</summary>
        public void Show(string state, string moment = null, Action done = null)
        {
            var found = states.Find(s => s.name == state) ?? throw new ArgumentException($"{name} has no state \"{state}\". It has: {string.Join(", ", states.ConvertAll(s => s.name))}");
            Stop();
            CurrentState = state;
            m_Rest.Clear();
            foreach (var pose in found.poses)
            {
                m_Rest[parts[pose.part].name] = pose;
                ApplyPose(parts[pose.part], pose);
            }

            if (moment != null) Play(moment, done);
        }

        void IScreen.Play(string moment, Action done) => Play(moment, done);

        /// <summary>Plays a moment of the current state. The tween is DOTween's: <c>OnComplete</c>, <c>Kill</c>, <c>timeScale</c> … all work.</summary>
        public Tween Play(string moment, Action done = null) => Play(Find(clips, moment), done);

        public Tween Play(MotionClipAsset asset, Action done = null)
        {
            if (asset.lightMaterial != null) lightMaterial = asset.lightMaterial;
            if (asset.whiteMaterial != null) s_WhiteShape = asset.whiteMaterial;
            return Play(asset.clip, done);
        }

        public Tween Play(MotionClip clip, Action done = null)
        {
            Set(clip);
            if (!Application.isPlaying) return null; // the Editor looks at single moments with SetTime
            m_Done = done;
            m_Ending = true;
            m_Waiting = true; // the first frame of a new screen is slow and would swallow the start
            return m_Tween = Run(clip.seconds).Pause();
        }

        /// <summary>A moment to put into a DOTween sequence of your own: <c>sequence.Append(view.AsTween("open"))</c>.</summary>
        public Tween AsTween(string moment)
        {
            Set(Find(clips, moment));
            return m_Tween = Run(m_Clip.seconds);
        }

        private void Set(MotionClip clip)
        {
            Stop();
            m_Clip = clip;
            Prepare();
            SetTime(0);
        }

        private Tween Run(float seconds) =>
            DOTween.To(() => m_Time, SetTime, m_Time + seconds, seconds).SetEase(Ease.Linear).SetUpdate(unscaledTime).SetTarget(this).SetLink(gameObject);

        private MotionClip Find(List<MotionClip> all, string moment) =>
            all.Find(c => c.name == CurrentState + "/" + moment) ?? all.Find(c => c.name == moment) ??
            throw new ArgumentException($"{name} has no moment \"{moment}\". It has: {string.Join(", ", all.ConvertAll(c => c.name))}");

        /// <summary>Names a thing that exists already, so a clip can move it. Call it again to use another thing.</summary>
        public void Bind(string part, Transform target)
        {
            Stop();
            parts.RemoveAll(p => p.name == part);
            var made = new Part { name = part, target = target, Sprite = target.GetComponent<SpriteRenderer>(), skin = target.GetComponent<Graphic>(), group = target.GetComponent<CanvasGroup>() };
            made.label = FindLabel(target);
            parts.Add(made);
            m_Rest[part] = Read(made);
        }

        /// <summary>The text of a part, instead of the page's example. Stays until it is set again.</summary>
        public void SetText(string part, string text)
        {
            m_Texts[part] = text;
            Write(Find(part), text);
        }

        /// <summary>The numbers a count runs between, instead of the page's example. The first one shows until the count is played.</summary>
        public void SetNumber(string part, float from, float to)
        {
            var p = Find(part);
            m_Numbers[part] = new Counted { From = from, To = to };
            Write(p, Number(p, from));
        }

        public T Get<T>(string part) where T : Component => Find(part).target.GetComponent<T>();

        /// <summary>Shows one moment of the clip that was last played. Used by the Editor to take pictures.</summary>
        public void SetTime(float time)
        {
            m_Time = time;
            foreach (var track in m_Tracks) Apply(track, time);
            foreach (var running in m_Running)
            {
                bool on = time >= running.Start && time < running.End;
                var owner = running.Graphic != null ? running.Graphic.gameObject : running.Mesh.gameObject;
                if (owner.activeSelf != on) owner.SetActive(on);
                if (!on) continue;
                if (running.Graphic != null) running.Graphic.Show(time);
                else running.Mesh.Show(time);
            }
        }

        public void Stop()
        {
            m_Waiting = m_Ending = false;
            m_Done = null;
            foreach (var number in m_Counting) number.Played = true;
            m_Counting.Clear();
            var tween = m_Tween;
            m_Tween = null;
            tween?.Kill();
            foreach (var running in m_Running)
            {
                var owner = running.Graphic != null ? running.Graphic.gameObject : running.Mesh != null ? running.Mesh.gameObject : null;
                if (owner == null) continue;
                if (Application.isPlaying) Destroy(owner);
                else DestroyImmediate(owner);
            }

            m_Running.Clear();
        }

        private void OnDisable()
        {
            if (IsPlaying && m_Time < m_Clip.seconds) SetTime(m_Clip.seconds);
            Stop();
        }

        private void Update()
        {
            if (m_Waiting)
            {
                m_Waiting = false;
                m_Tween?.Play();
                return;
            }

            // Watched here and not with OnComplete, which has room for one callback only and belongs to the caller.
            if (!m_Ending || m_Tween != null && m_Tween.IsActive()) return;
            m_Ending = false;
            var done = m_Done;
            m_Done = null;
            // What loops goes on until something else is played.
            m_Tween = m_Clip.moves.Exists(m => m.loop) ? Run(36000) : null;
            done?.Invoke();
        }

        // ---------------------------------------------------------------- a clip on these parts
        private void Prepare()
        {
            m_Tracks.Clear();
            foreach (var part in parts)
            {
                var moves = m_Clip.moves.FindAll(m => m.part == part.name);
                var changes = m_Clip.changes.FindAll(c => c.part == part.name);
                // Only what is set now is counted by this clip. A number that is set later belongs to what comes next.
                if (moves.Exists(m => m.property == MotionProperty.Count) && m_Numbers.TryGetValue(part.name, out var number)) m_Counting.Add(number);
                if (moves.Count == 0 && changes.Count == 0) continue;
                if (!m_Rest.TryGetValue(part.name, out var rest)) m_Rest[part.name] = rest = Read(part);
                var track = new Track { Part = part, Rest = rest, Moves = new List<MotionMove>[Enum.GetValues(typeof(MotionProperty)).Length], Changes = changes };
                foreach (var move in moves) (track.Moves[(int)move.property] ?? (track.Moves[(int)move.property] = new List<MotionMove>())).Add(move);
                foreach (var list in track.Moves) list?.Sort((a, b) => a.at.CompareTo(b.at));
                changes.Sort((a, b) => a.at.CompareTo(b.at));
                m_Tracks.Add(track);
            }

            // Where an effect starts depends on where its part is at that moment, so the clip is put there once.
            foreach (var burst in m_Clip.bursts)
            foreach (var start in burst.starts)
            {
                var part = parts.Find(p => p.name == start.part);
                if (part == null || part.target == null) continue;
                var fixedPlace = Vector2.zero;
                if (!start.follows) fixedPlace = PlaceAt(part, start.at) + start.offset;
                var particles = new MotionParticles(burst, start, born => start.follows ? PlaceAt(part, born) + start.offset : fixedPlace);
                m_Running.Add(Make(burst, start, part, particles));
            }
        }

        /// <summary>The middle of a part at a time, in design pixels from this object's middle, y going down.</summary>
        private Vector2 PlaceAt(Part part, float time)
        {
            foreach (var track in m_Tracks) Apply(track, time);
            var middle = part.target is RectTransform rect ? rect.TransformPoint(rect.rect.center) : part.Sprite != null ? part.Sprite.bounds.center : part.target.position;
            var place = Root.InverseTransformPoint(middle) / (IsCanvas ? 1 : unitsPerPixel);
            return new Vector2(place.x, -place.y);
        }

        private Transform Root => transform;
        private bool IsCanvas => transform is RectTransform;

        private Running Make(MotionBurst burst, MotionBurstStart start, Part near, MotionParticles particles)
        {
            var owner = new GameObject(burst.name) { hideFlags = HideFlags.DontSave, layer = gameObject.layer };
            if (!IsCanvas)
            {
                owner.transform.SetParent(Root, false);
                owner.transform.localScale = Vector3.one * unitsPerPixel;
                var mesh = owner.AddComponent<MotionParticleMesh>();
                mesh.Set(particles, burst, burst.light ? lightMaterial : null, near.Sprite);
                return new Running { Mesh = mesh, Start = start.at, End = particles.End };
            }

            var rect = owner.AddComponent<RectTransform>();
            rect.SetParent(Root, false);
            rect.pivot = rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.sizeDelta = Vector2.zero;
            rect.localPosition = Vector3.zero;
            // Above the part it belongs to, below what comes later on the page.
            var above = parts.Find(p => p.name == start.above)?.target;
            while (above != null && above.parent != Root) above = above.parent;
            if (above != null) rect.SetSiblingIndex(above.GetSiblingIndex() + 1);
            var graphic = owner.AddComponent<MotionParticleGraphic>();
            graphic.Set(particles, burst.picture);
            if (burst.light && lightMaterial != null) graphic.material = lightMaterial;
            return new Running { Graphic = graphic, Start = start.at, End = particles.End };
        }

        private void Apply(Track track, float time)
        {
            var (part, rest) = (track.Part, track.Rest);
            if (part.target == null) return;
            float Value(MotionProperty property) => track.Moves[(int)property] == null ? MotionClip.Neutral(property) : MotionClip.Evaluate(track.Moves[(int)property], MotionClip.Neutral(property), time);
            bool Has(MotionProperty property) => track.Moves[(int)property] != null;

            if (Has(MotionProperty.X) || Has(MotionProperty.Y) || Has(MotionProperty.Lift))
            {
                var away = new Vector2(Value(MotionProperty.X), Value(MotionProperty.Lift) - Value(MotionProperty.Y));
                if (part.target is RectTransform rect) rect.anchoredPosition = rest.position + away;
                else part.target.localPosition = new Vector3(rest.position.x + away.x * unitsPerPixel, rest.position.y + away.y * unitsPerPixel, part.target.localPosition.z);
            }

            if (Has(MotionProperty.Scale) || Has(MotionProperty.ScaleX) || Has(MotionProperty.ScaleY))
            {
                float scale = rest.scale * Value(MotionProperty.Scale);
                part.target.localScale = new Vector3(scale * Value(MotionProperty.ScaleX), scale * Value(MotionProperty.ScaleY), 1);
            }

            if (Has(MotionProperty.Turn)) part.target.localEulerAngles = new Vector3(0, 0, -(rest.turn + Value(MotionProperty.Turn)));
            if (Has(MotionProperty.Alpha)) Fade(part, Mathf.Clamp01(rest.alpha * Value(MotionProperty.Alpha)));
            if (Has(MotionProperty.Fill)) Fill(part, MotionClip.Evaluate(track.Moves[(int)MotionProperty.Fill], rest.fill, time));
            if (Has(MotionProperty.Flash)) Flash(part, Mathf.Clamp01(Value(MotionProperty.Flash)));

            string text = null;
            if (Has(MotionProperty.Count))
            {
                var moves = track.Moves[(int)MotionProperty.Count];
                float value = MotionClip.Evaluate(moves, rest.count, time);
                if (m_Numbers.TryGetValue(part.name, out var own))
                {
                    float first = moves[0].hasFrom ? moves[0].from : rest.count, last = moves[moves.Count - 1].to;
                    value = Mathf.Approximately(first, last) ? own.To : Mathf.LerpUnclamped(own.From, own.To, (value - first) / (last - first));
                }

                text = Number(part, value);
            }

            Sprite sprite = null;
            foreach (var change in track.Changes)
            {
                if (time < change.at) break;
                if (change.hasText) text = change.text;
                if (change.sprite != null) sprite = change.sprite;
            }

            if (text != null) Write(part, text);
            else if (track.Changes.Exists(c => c.hasText)) Write(part, m_Texts.TryGetValue(part.name, out string own) ? own : rest.text);
            if (track.Changes.Exists(c => c.sprite != null)) Picture(part, sprite != null ? sprite : rest.sprite);
        }

        // ---------------------------------------------------------------- one part
        private Part Find(string part) => parts.Find(p => p.name == part) ?? throw new ArgumentException($"{name} has no part \"{part}\". It has: {string.Join(", ", parts.ConvertAll(p => p.name))}");

        private Pose Read(Part part)
        {
            var target = part.target;
            var pose = new Pose { scale = target.localScale.x, turn = -Mathf.DeltaAngle(0, target.localEulerAngles.z), position = target.localPosition };
            if (target is RectTransform rect) (pose.position, pose.size) = (rect.anchoredPosition, rect.sizeDelta);
            pose.alpha = part.group != null ? part.group.alpha : part.Sprite != null ? part.Sprite.color.a : 1;
            pose.sprite = part.skin is Image image ? image.sprite : part.Sprite != null ? part.Sprite.sprite : null;
            pose.text = ReadLabel(part.label);
            return pose;
        }

        private void ApplyPose(Part part, Pose pose)
        {
            if (part.target.gameObject.activeSelf != pose.shown) part.target.gameObject.SetActive(pose.shown);
            if (!pose.shown) return;
            var rect = (RectTransform)part.target;
            rect.anchoredPosition = pose.position;
            rect.sizeDelta = pose.size;
            rect.localScale = new Vector3(pose.scale, pose.scale, 1);
            rect.localEulerAngles = new Vector3(0, 0, -pose.turn);
            Fade(part, pose.alpha);
            Fill(part, pose.fill);
            Flash(part, 0);
            if (part.skin != null)
            {
                part.skin.color = pose.colour;
                if (pose.sprite != null) Picture(part, pose.sprite);
            }

            if (part.label == null) return;
            SetLabel(part.label, pose.colour, pose.fontSize);
            Write(part, m_Texts.TryGetValue(part.name, out string own) ? own : m_Numbers.TryGetValue(part.name, out var number) ? Number(part, number.AtRest) : pose.text);
        }

        private static void Fade(Part part, float alpha)
        {
            if (part.group != null) part.group.alpha = alpha;
            else if (part.Sprite != null) part.Sprite.color = With(part.Sprite.color, alpha);
            else if (part.target is RectTransform && alpha < 1) (part.group = part.target.gameObject.AddComponent<CanvasGroup>()).alpha = alpha;
        }

        private static void Fill(Part part, float share)
        {
            if (part.mask != null) part.mask.padding = new Vector4(0, 0, (1 - Mathf.Clamp01(share)) * ((RectTransform)part.mask.transform).rect.width, 0);
            else if (part.skin is Image image && image.type == Image.Type.Filled) image.fillAmount = Mathf.Clamp01(share);
        }

        private static void Flash(Part part, float strength)
        {
            if (part.flash != null) part.flash.color = new Color(1, 1, 1, strength);
            if (part.Sprite == null || strength <= 0 && part.SpriteFlash == null) return;
            if (part.SpriteFlash == null)
            {
                var owner = new GameObject("flash") { hideFlags = HideFlags.DontSave };
                owner.transform.SetParent(part.target, false);
                part.SpriteFlash = owner.AddComponent<SpriteRenderer>();
                part.SpriteFlash.sharedMaterial = WhiteShape;
                part.SpriteFlash.sortingLayerID = part.Sprite.sortingLayerID;
                part.SpriteFlash.sortingOrder = part.Sprite.sortingOrder + 1;
            }

            part.SpriteFlash.sprite = part.Sprite.sprite;
            part.SpriteFlash.color = new Color(1, 1, 1, strength * part.Sprite.color.a);
        }

        private static Material s_WhiteShape;
        /// <summary>This shader takes only the shape of a picture, so it can turn white. A tint can only darken.</summary>
        internal static Material WhiteShape => s_WhiteShape != null ? s_WhiteShape : s_WhiteShape = new Material(Shader.Find("GUI/Text Shader")) { hideFlags = HideFlags.DontSave };

        private static void Picture(Part part, Sprite sprite)
        {
            if (part.skin is Image image) image.sprite = sprite;
            if (part.flash is Image flash) flash.sprite = sprite;
            if (part.Sprite != null) part.Sprite.sprite = sprite;
        }

        private static string Number(Part part, float value) => part.before + Mathf.Round(value).ToString("#,0", CultureInfo.InvariantCulture) + part.after;
        private static Color With(Color colour, float alpha) => new Color(colour.r, colour.g, colour.b, alpha);

        // ---------------------------------------------------------------- text, old or TextMesh Pro
        private static Component FindLabel(Transform target)
        {
#if UTILITYTOOLS_TMP
            if (target.TryGetComponent<TMP_Text>(out var tmp)) return tmp;
#endif
            return target.GetComponent<Text>();
        }

        private static string ReadLabel(Component label)
        {
#if UTILITYTOOLS_TMP
            if (label is TMP_Text tmp) return tmp.text;
#endif
            return label is Text text ? text.text : null;
        }

        internal static void SetLabel(Component label, Color colour, float size)
        {
#if UTILITYTOOLS_TMP
            if (label is TMP_Text tmp)
            {
                tmp.color = colour;
                tmp.fontSize = size;
            }
#endif
            if (!(label is Text text)) return;
            text.color = colour;
            text.fontSize = Mathf.RoundToInt(size);
        }

        /// <summary>Writes a text and makes it smaller when it is wider than its box, never cut.</summary>
        private void Write(Part part, string value)
        {
            if (part.label == null || value == null || value == part.Text && ReadLabel(part.label) == value) return;
            part.Text = value;
            float full = m_Rest.TryGetValue(part.name, out var rest) ? rest.fontSize : 0, room = ((RectTransform)part.label.transform).rect.width;
#if UTILITYTOOLS_TMP
            if (part.label is TMP_Text tmp)
            {
                tmp.text = value;
                if (full <= 0) return;
                tmp.fontSize = full;
                float wide = tmp.GetPreferredValues(value, float.PositiveInfinity, float.PositiveInfinity).x;
                if (wide > room + 1) tmp.fontSize = full * room / wide;
                return;
            }
#endif
            if (!(part.label is Text text)) return;
            text.text = value;
            if (full <= 0) return;
            text.fontSize = Mathf.RoundToInt(full);
            if (text.preferredWidth > room + 1) text.fontSize = Mathf.FloorToInt(full * room / text.preferredWidth);
        }
    }
}

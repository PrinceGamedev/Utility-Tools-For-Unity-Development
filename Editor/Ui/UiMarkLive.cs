using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UtilityTools.Ui
{
    /// <summary>For UiMarks: the running game inside the window, the last 4 seconds of it, and the moments that are marked. It costs
    /// something only between new and Stop. The frames stay on the graphics card; only those of a marked moment are read and written.</summary>
    internal class UiMarkLive
    {
        private const float Kept = 4f, FramesASecond = 15f, Before = 2f, After = 1.5f;
        private const int Highest = 900, Best = 8;

        private class Frame
        {
            public RenderTexture image;
            public float clock, time;
            public int holds;                  // the ring, and every moment that still has to write it
            public readonly UiMarkMotion.Snapshot motion = new UiMarkMotion.Snapshot();
        }

        private class Moment
        {
            public RenderTexture image;
            public int width, height, scale = 1;   // in the game's pixels; the image has scale times more
            public string view;
            public float clock, time;
            public bool open, later;           // open: frames after it still come
            public List<UiMarkObject> objects;
            public readonly Queue<Frame> frames = new Queue<Frame>();

            public UiMarkStore store;       // from here on: once a box is drawn
            public UiMarkPicture picture;
            public UiMark comment;
            public bool motionAfterOnly;
            public int writing, from, to;
            public List<UiMarkObject> best;
            public List<(int ms, string row)>[] rows;
        }

        private readonly Action _changed;
        private readonly UiMarkMotion _motion = new UiMarkMotion();
        private readonly List<Frame> _ring = new List<Frame>();
        private readonly Stack<Frame> _spare = new Stack<Frame>();
        private readonly List<Moment> _moments = new List<Moment>();
        private readonly HashSet<int> _wanted = new HashSet<int>();
        private Moment _marking;
        private RenderTexture _feed;
        private string _view = "";
        private double _nextFeed, _nextSlow;
        private float _clock, _unscaled, _nextRing;       // _clock: the game's unscaled time, without the pauses
        private int _frame, _wait;
        private bool _wasPaused, _playing;

        /// <summary>Why the picture is not smooth, or not there. "" = all is well.</summary>
        public string Hint { get; private set; } = "";
        public bool Direct { get; private set; }
        /// <summary>Seconds looked back, 0 to -4. Only while the game is paused.</summary>
        public float Back { get; set; }
        public float Span => _ring.Count == 0 ? 0f : _clock - _ring[0].clock;
        public int Width => _marking != null ? _marking.width : _feed != null ? _feed.width : 0;
        public int Height => _marking != null ? _marking.height : _feed != null ? _feed.height : 0;
        /// <summary>What the window shows: the moment that is being marked, the one looked back at, or the game now.</summary>
        public Texture Image => _marking != null ? _marking.image : Looked()?.image ?? _feed;

        public UiMarkLive(Action changed)
        {
            _changed = changed;
            _unscaled = Time.unscaledTime;
            _frame = Time.frameCount;
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += PlayModeChanged;
        }

        /// <summary>Writes what is still open and frees everything.</summary>
        public void Stop()
        {
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= PlayModeChanged;
            Cancel();
            Close();
            if (_feed != null) Object.DestroyImmediate(_feed);
        }

        private void PlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingPlayMode) Close();
        }

        // The game stops: nothing comes after the open moments any more, and there is nothing to look back at.
        private void Close()
        {
            if (_marking != null) _marking.open = false;
            foreach (Moment m in _moments) m.open = false;
            WriteMoments();
            if (_moments.Count > 0) UiMarkFiles.Finish();
            WriteMoments();
            ClearRing();
        }

        // ------------------------------------------------------------ the picture and the last seconds

        private void Tick()
        {
            long start = Stopwatch.GetTimestamp();
            double now = EditorApplication.timeSinceStartup;
            bool paused = EditorApplication.isPaused, fresh = false, kept = false;
            _playing = EditorApplication.isPlaying;
            if (_playing) MoveClock(paused);
            if (!_playing || !paused) Back = 0f;

            if (now >= _nextFeed)
            {
                _nextFeed = now + (_playing && !paused ? 1.0 / 30.0 - 0.004 : 0.1);
                fresh = Refresh(now);
            }
            if (_playing && FrameIsDue(paused, fresh))
            {
                if (!fresh)
                {
                    _nextSlow = 0.0;
                    Refresh(now);
                }
                kept = _feed != null;
                if (kept) KeepFrame();
            }
            WriteMoments();

            if (!fresh && !kept) return;
            double ms = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
            _ticks++;
            _tickMs += ms;
            if (kept)
            {
                _keeps++;
                _keepMs += ms;
                _worst = Math.Max(_worst, ms);
            }
            if (fresh) _changed();
        }

        private void MoveClock(bool paused)
        {
            float step = Time.unscaledTime - _unscaled;
            _unscaled = Time.unscaledTime;
            if (step > 0f)
            {
                _clock += _wasPaused ? Mathf.Min(step, 1f / 60f) : step;                       // the time of a pause is not the game's
                _wasPaused = false;
            }
            _wasPaused |= paused;
        }

        private bool FrameIsDue(bool paused, bool fresh)
        {
            if (paused)                                                                        // "Next frame": the Game view draws it a moment later
            {
                if (Time.frameCount == _frame || ++_wait < 3) return false;
                Back = 0f;
            }
            else if (Direct ? _clock < _nextRing - 0.004f : !fresh) return false;
            _wait = 0;
            _frame = Time.frameCount;
            _nextRing = Mathf.Max(_nextRing + 1f / FramesASecond, _clock);
            return _feed != null;
        }

        private bool Refresh(double now)
        {
            int width = _feed != null ? _feed.width : 0, height = _feed != null ? _feed.height : 0;
            Direct = UiMarkCapture.Copy(ref _feed, out string view);
            if (Direct) Hint = "";
            else
            {
                if (now < _nextSlow) return false;
                _nextSlow = now + (_playing ? 0.2 : 0.5);
                bool drawn = UiMarkCapture.Render(ref _feed, out view, out string problem);
                Hint = drawn ? "Dock the Game view beside this window for a smooth picture." : problem;
                if (!drawn && _feed != null) Object.DestroyImmediate(_feed);
            }
            _view = view;
            if (_feed == null || _feed.width != width || _feed.height != height) ClearRing();
            return true;
        }

        private void KeepFrame()
        {
            Frame frame = _spare.Count > 0 ? _spare.Pop() : new Frame();
            float k = Mathf.Min(1f, (float)Highest / _feed.height);
            int w = Mathf.Max(1, Mathf.RoundToInt(_feed.width * k)), h = Mathf.Max(1, Mathf.RoundToInt(_feed.height * k));
            if (frame.image == null || frame.image.width != w || frame.image.height != h)
            {
                if (frame.image != null) Object.DestroyImmediate(frame.image);
                frame.image = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32) { name = "UI Marks ring", hideFlags = HideFlags.HideAndDontSave };
            }
            RenderTexture before = RenderTexture.active;
            Graphics.Blit(_feed, frame.image);
            RenderTexture.active = before;
            frame.clock = _clock;
            frame.time = Time.unscaledTime;
            _wanted.Clear();
            foreach (Moment m in _moments) if (m.open) _wanted.UnionWith(m.best.Select(b => b.id));
            _motion.Record(frame.motion, _wanted);

            frame.holds = 1;
            _ring.Add(frame);
            while (_clock - _ring[0].clock > Kept)
            {
                Release(_ring[0]);
                _ring.RemoveAt(0);
            }
            if (_marking != null) Give(_marking, frame);
            foreach (Moment m in _moments) Give(m, frame);
        }

        private static void Give(Moment m, Frame frame)
        {
            if (!m.open) return;
            m.open = frame.clock <= m.clock + After;
            if (m.open) Hold(m, frame);
        }

        private static void Hold(Moment m, Frame frame)
        {
            frame.holds++;
            m.frames.Enqueue(frame);
        }

        private void Release(Frame frame)
        {
            if (--frame.holds == 0) _spare.Push(frame);
        }

        private void ClearRing()
        {
            foreach (Frame frame in _ring) Release(frame);
            _ring.Clear();
            foreach (Frame frame in _spare) if (frame.image != null) Object.DestroyImmediate(frame.image);
            _spare.Clear();
            Back = 0f;
        }

        private Frame Looked()
        {
            if (Back >= 0f || _ring.Count == 0) return null;
            float at = _clock + Back;
            Frame best = _ring[0];
            foreach (Frame frame in _ring) if (Mathf.Abs(frame.clock - at) < Mathf.Abs(best.clock - at)) best = frame;
            return best;
        }

        // ------------------------------------------------------------ marking a moment

        /// <summary>The mouse went down: this is the moment. The picture and the objects are kept now, while the game goes on.</summary>
        public bool Begin()
        {
            Cancel();
            _playing = EditorApplication.isPlaying;
            bool running = _playing && !EditorApplication.isPaused;
            Frame looked = Looked();
            if (looked == null)
            {
                _nextSlow = 0.0;
                Refresh(EditorApplication.timeSinceStartup);
                if (_playing) MoveClock(!running);
                if (_playing && _feed != null && (_ring.Count == 0 || _ring[_ring.Count - 1].clock < _clock)) KeepFrame();
            }
            if (_feed == null) return false;

            var m = new Moment { view = _view, later = looked != null, open = running, clock = looked?.clock ?? _clock, time = looked?.time ?? (_playing ? Time.unscaledTime : 0f) };
            m.width = _feed.width;
            m.height = _feed.height;
            // drawn once more, larger; what was a moment ago can't be, it is as sharp as it was kept
            if (looked != null || !UiMarkCapture.Render(ref m.image, true, out m.scale, out _, out _) || m.image.width != m.width * m.scale)
            {
                m.scale = 1;
                UiMarkCapture.Fit(ref m.image, m.width, m.height);
                RenderTexture before = RenderTexture.active;
                Graphics.Blit(looked != null ? looked.image : _feed, m.image);
                RenderTexture.active = before;
            }
            m.objects = UiMarkCapture.VisibleObjects(m.width, m.height);
            foreach (Frame frame in _ring) if (frame.clock >= m.clock - Before && frame.clock <= m.clock + After) Hold(m, frame);
            _marking = m;
            return true;
        }

        public void Cancel()
        {
            if (_marking == null) return;
            Free(_marking);
            Object.DestroyImmediate(_marking.image);
            _marking = null;
        }

        /// <summary>The box is drawn: the moment becomes a picture with this comment, and its clip is written meanwhile.</summary>
        public UiMark Keep(UiMarkStore store, Rect box)
        {
            Moment m = _marking;
            if (m == null) return null;
            _marking = null;
            m.store = store;
            m.picture = store.Keep(new UiMarkPicture { width = m.width, height = m.height, scale = m.scale, view = m.view, live = true, gameTime = m.time, objectsLater = m.later }, m.objects);
            if (m.frames.Count > 0)
            {
                m.picture.clip = UiMarkStore.ClipName(m.picture.id);
                Directory.CreateDirectory(store.Dir + m.picture.clip);
            }
            m.comment = store.Add(m.picture, box);
            m.best = m.comment.objects.Take(Best).ToList();
            m.rows = m.best.Select(b => new List<(int, string)>()).ToArray();
            m.motionAfterOnly = _motion.TooSlow;

            RenderTexture image = m.image;
            UiMarkFiles.Write(image, store.Dir + m.picture.file, true, () => Object.DestroyImmediate(image));
            if (m.frames.Count > 0) _moments.Add(m);
            return m.comment;
        }

        /// <summary>The picture is about to be deleted: nothing more is written for it.</summary>
        public void Forget(UiMarkPicture picture)
        {
            foreach (Moment m in _moments.FindAll(m => m.picture == picture))
            {
                Free(m);
                _moments.Remove(m);
            }
        }

        private void Free(Moment m)
        {
            while (m.frames.Count > 0) Release(m.frames.Dequeue());
        }

        private void WriteMoments()
        {
            for (int i = _moments.Count - 1; i >= 0; i--)
            {
                Moment m = _moments[i];
                m.open &= _playing && !EditorApplication.isPaused && _clock <= m.clock + After + 0.3f;
                while (m.frames.Count > 0)
                {
                    Frame frame = m.frames.Dequeue();
                    int ms = Mathf.RoundToInt((frame.clock - m.clock) * 1000f);
                    m.from = Mathf.Min(m.from, ms);
                    m.to = Mathf.Max(m.to, ms);
                    AddRows(m, frame, ms);
                    m.writing++;
                    UiMarkFiles.Write(frame.image, $"{m.store.Dir}{m.picture.clip}/{FrameName(ms)}", false, () => { m.writing--; Release(frame); });
                }
                if (m.open || m.writing > 0) continue;
                _moments.RemoveAt(i);
                File.WriteAllText($"{m.store.Dir}{m.picture.clip}/motion.json", MotionFile(m));
                m.picture.clipFrom = m.from;
                m.picture.clipTo = m.to;
                m.store.Save();
                _changed();
            }
        }

        public static string FrameName(int ms) => $"f_{(ms < 0 ? '-' : '+')}{Math.Abs(ms):0000}.jpg";

        public static int FrameMs(string file) =>
            int.TryParse(Path.GetFileNameWithoutExtension(file).Substring(2), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int ms) ? ms : 0;

        private static void AddRows(Moment m, Frame frame, int ms)
        {
            for (int i = 0; i < m.best.Count; i++)
                if (UiMarkMotion.Read(frame.motion, m.best[i].id, m.picture.width, m.picture.height, out Rect box, out float turn, out Vector2 scale, out float alpha))
                    m.rows[i].Add((ms, string.Format(CultureInfo.InvariantCulture, "[{0}, {1:0.#}, {2:0.#}, {3:0.#}, {4:0.#}, {5:0.##}, {6:0.###}, {7:0.###}, {8:0.###}]",
                        ms, box.x, box.y, box.width, box.height, turn, scale.x, scale.y, alpha)));
        }

        // Written by hand: one line a frame, so it can be read at a glance.
        private string MotionFile(Moment m)
        {
            var text = new StringBuilder("{\n");
            text.AppendLine($"  \"picture\": \"{m.picture.file}\", \"width\": {m.picture.width}, \"height\": {m.picture.height},");
            text.AppendLine($"  \"box\": [{m.comment.BoxText.Replace(" ", ", ")}],");
            text.AppendLine("  \"recorded\": \"" + (m.motionAfterOnly ? $"only after the mark: recording every object took too long here, {_motion.Ms.ToString("0.0", CultureInfo.InvariantCulture)} ms a frame" : "the whole clip") +
                (m.later ? ". The objects were looked for later than the picture" : "") + "\",");
            text.AppendLine("  \"columns\": [\"ms from the picture\", \"x\", \"y\", \"w\", \"h\", \"rotation z\", \"scale x\", \"scale y\", \"alpha\"],");
            text.AppendLine("  \"objects\": [");
            for (int i = 0; i < m.best.Count; i++)
            {
                text.AppendLine($"    {{ \"path\": {Quoted(m.best[i].path)}, \"kind\": {Quoted(m.best[i].kind)}, \"frames\": [");
                text.AppendLine(string.Join(",\n", m.rows[i].OrderBy(r => r.ms).Select(r => "      " + r.row)));
                text.AppendLine("    ] }" + (i < m.best.Count - 1 ? "," : ""));
            }
            return text.AppendLine("  ]").AppendLine("}").ToString();
        }

        private static string Quoted(string text)
        {
            var quoted = new StringBuilder("\"");
            foreach (char c in text) quoted.Append(c == '"' || c == '\\' ? "\\" + c : c < ' ' ? " " : c.ToString());
            return quoted.Append('"').ToString();
        }

        // ------------------------------------------------------------ what it costs

        private int _ticks, _keeps;
        private double _tickMs, _keepMs, _worst;

        /// <summary>One line about the feed and its cost since the last report.</summary>
        public string Report()
        {
            string line = string.Format(CultureInfo.InvariantCulture,
                "feed {0}, {1}x{2}, ring {3} frames over {4:0.0} s, live update {5:0.00} ms on average ({6} updates), with a ring frame {7:0.00} ms ({8}, worst {9:0.00}), motion of {10} parts {11:0.00} ms{12}{13}",
                _feed == null ? "none" : Direct ? "direct" : "fallback", Width, Height, _ring.Count, Span, _ticks == 0 ? 0.0 : _tickMs / _ticks, _ticks, _keeps == 0 ? 0.0 : _keepMs / _keeps, _keeps, _worst,
                _motion.Parts, _motion.Ms, _motion.TooSlow ? " (too slow: only after a mark)" : "", Hint.Length > 0 ? ", hint: " + Hint : "");
            _ticks = _keeps = 0;
            _tickMs = _keepMs = _worst = 0.0;
            return line;
        }
    }
}

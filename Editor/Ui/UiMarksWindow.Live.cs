using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace UtilityTools.Ui
{
    /// <summary>The moving half of the window: Live, and the clip of a marked moment.</summary>
    internal partial class UiMarksWindow
    {
        [SerializeField] private bool _liveOn;
        [SerializeField] private List<int> _session = new List<int>();       // the pictures marked since Live was switched on, oldest first

        [SerializeField] private bool _test;                                 // _session is from the test folder
        private UiMarkLive _live;
        private double _paintMs;
        private int _paints;

        // ------------------------------------------------------------ Live

        private void SetLive(bool on)
        {
            StopReplay();
            SaveNow();
            if (on) _session.Clear();
            else StopLive();
            _liveOn = on;
            if (on) StartLive();
            else if (_store != _own)                          // a test ends with Live
            {
                _store = _own;
                _imageOf = 0;                                 // the test had a picture with the same number
                _test = false;
                _session.Clear();
                _picture = _store.Pictures.Count > 0 ? _store.Pictures[_store.Pictures.Count - 1].id : 0;
            }
            Show(_picture);
            Repaint();
        }

        private void StartLive() => _live ??= new UiMarkLive(Repaint);

        private void StopLive()
        {
            if (_live == null) return;
            _drawing = false;
            _live.Stop();
            _live = null;
        }

        private void LiveStage(Rect stage)
        {
            if (_live.Width == 0)
            {
                GUI.Label(new Rect(stage.x + 24f, stage.y + 24f, stage.width - 48f, 80f), _live.Hint.Length > 0 ? _live.Hint : "Waiting for the Game view ...", _wrap);
                return;
            }
            Stage(stage, _live.Image, _live.Width, _live.Height, _session.Count > 0 ? _store.On(_session[_session.Count - 1]) : Enumerable.Empty<UiMark>(), "");
        }

        private void LiveStrip()
        {
            bool playing = EditorApplication.isPlaying, paused = EditorApplication.isPaused;
            using (new EditorGUI.DisabledScope(!playing))
            {
                if (GUILayout.Button(new GUIContent(paused ? "Play" : "Pause", "Pauses the game itself."), EditorStyles.toolbarButton, GUILayout.Width(50f))) EditorApplication.isPaused = !paused;
                if (GUILayout.Button(new GUIContent("Next frame", "One frame further, then pause."), EditorStyles.toolbarButton, GUILayout.Width(76f)))
                {
                    _live.Back = 0f;
                    EditorApplication.Step();
                }
            }
            if (playing && paused && _live.Span > 0f)
            {
                GUILayout.Space(6f);
                _live.Back = GUILayout.HorizontalSlider(_live.Back, -_live.Span, 0f, GUILayout.MinWidth(80f), GUILayout.MaxWidth(400f));
                GUILayout.Label(_live.Back < 0f ? Seconds(_live.Back) : "now", GUILayout.Width(48f));
            }
            GUILayout.Label(_live.Hint.Length > 0 ? _live.Hint : !playing ? "The game is not running: a box keeps the picture, without a clip." : "", _small, GUILayout.MinWidth(20f));
            GUILayout.FlexibleSpace();
        }

        private void KeepMoment(Rect box)
        {
            UiMark comment = _live.Keep(_store, box);
            if (comment == null) return;
            _session.Add(comment.picture);
            _picture = comment.picture;
            Pick(comment.id);
        }

        private void RemoveMoment(int picture)
        {
            UiMarkPicture moment = _store.Pictures.Find(p => p.id == picture);
            _live.Forget(moment);
            _session.Remove(picture);
            _store.Remove(moment);
            if (Picture == null) _picture = _store.Pictures.Count > 0 ? _store.Pictures[_store.Pictures.Count - 1].id : 0;
        }

        private List<UiMark> SessionComments() => Enumerable.Reverse(_session).SelectMany(p => _store.On(p)).ToList();

        private static string Seconds(float seconds) => seconds.ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture) + " s";

        private void Painted(long start)
        {
            _paintMs += (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
            _paints++;
        }

        // ------------------------------------------------------------ the clip of a moment

        private readonly List<(int ms, string file)> _clip = new List<(int, string)>();
        private int _clipOf, _clipFrame = -1;
        private bool _clipShown, _replaying;
        private float _clipAt;                                // ms from the picture
        private double _replayed;
        private Texture2D _clipImage;

        private void LoadClip(UiMarkPicture picture)
        {
            if (_liveOn || picture == null || string.IsNullOrEmpty(picture.clip)) { _clip.Clear(); _clipOf = 0; return; }
            if (_clipOf == picture.id) return;
            _clip.Clear();
            _clipOf = picture.id;
            _clipFrame = -1;
            string folder = _store.Dir + UiMarkStore.ClipName(picture.id);
            if (Directory.Exists(folder)) _clip.AddRange(Directory.GetFiles(folder, "f_*.jpg").Select(f => (UiMarkLive.FrameMs(f), f)).OrderBy(f => f.Item1));
            if (_clip.Count == 0) _clipShown = false;
        }

        private void ClipStrip()
        {
            if (GUILayout.Button(new GUIContent(_replaying ? "Stop" : "Play", "Plays what happened around this moment, again and again."), EditorStyles.toolbarButton, GUILayout.Width(50f)))
            {
                if (_replaying) StopReplay();
                else StartReplay();
            }
            float at = GUILayout.HorizontalSlider(_clipShown ? _clipAt : 0f, Mathf.Min(0, _clip[0].ms), Mathf.Max(0, _clip[_clip.Count - 1].ms), GUILayout.MinWidth(80f), GUILayout.MaxWidth(400f));
            if (GUI.changed && at != (_clipShown ? _clipAt : 0f))
            {
                StopReplay();
                _clipShown = true;
                _clipAt = at;
            }
            GUILayout.Label(_clipShown ? Seconds(ClipMs / 1000f) : "", GUILayout.Width(48f));
            if (GUILayout.Toggle(!_clipShown, new GUIContent("Picture", "Back to the sharp picture of the moment itself."), EditorStyles.toolbarButton, GUILayout.Width(60f)) && _clipShown)
            {
                StopReplay();
                _clipShown = false;
            }
            GUILayout.FlexibleSpace();
        }

        private void StartReplay()
        {
            if (_replaying) return;
            if (!_clipShown || _clipAt >= _clip[_clip.Count - 1].ms) _clipAt = _clip[0].ms;
            _clipShown = _replaying = true;
            _replayed = EditorApplication.timeSinceStartup;
            EditorApplication.update += Replay;
        }

        private void StopReplay()
        {
            if (!_replaying) return;
            _replaying = false;
            EditorApplication.update -= Replay;
        }

        private void Replay()
        {
            if (_clip.Count == 0) { StopReplay(); return; }
            double now = EditorApplication.timeSinceStartup;
            _clipAt += (float)(now - _replayed) * 1000f;
            _replayed = now;
            if (_clipAt > _clip[_clip.Count - 1].ms + 300f) _clipAt = _clip[0].ms;             // a short rest on the last frame
            if (ClipIndex() != _clipFrame) Repaint();
        }

        private int ClipIndex()
        {
            int index = 0;
            while (index < _clip.Count - 1 && _clip[index + 1].ms <= _clipAt + 1f) index++;
            return index;
        }

        private int ClipMs => _clip.Count == 0 ? 0 : _clip[ClipIndex()].ms;

        private Texture2D ClipImage()
        {
            if (_clip.Count == 0) return null;
            int frame = ClipIndex();
            if (_clipImage != null && frame == _clipFrame) return _clipImage;
            if (!File.Exists(_clip[frame].file)) return null;
            if (_clipImage == null) _clipImage = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            _clipImage.LoadImage(File.ReadAllBytes(_clip[frame].file));
            _clipFrame = frame;
            return _clipImage;
        }

        // ------------------------------------------------------------ for the tests (UiMarkChecks.cs)

        public UiMarkLive LiveForTest(bool on)
        {
            if (on != _liveOn) SetLive(on);
            return _live;
        }

        public string PaintReport()
        {
            string line = string.Format(CultureInfo.InvariantCulture, "window paint {0:0.00} ms ({1})", _paints == 0 ? 0.0 : _paintMs / _paints, _paints);
            _paintMs = 0.0;
            _paints = 0;
            return line;
        }

        /// <summary>Marks a moment as if this box had been dragged; into the test folder, unless real.</summary>
        public UiMark MarkForTest(Rect box, bool real, string testFolder)
        {
            LiveForTest(true);
            if (real != (_store == _own))
            {
                SaveNow();
                _store = real ? _own : UiMarkStore.Load(testFolder);
                _imageOf = 0;
                _test = !real;
                _session.Clear();
                Show(0);
            }
            if (!_live.Begin()) throw new InvalidOperationException("nothing to mark: " + (_live.Hint.Length > 0 ? _live.Hint : "the Game view gave no picture"));
            int before = _session.Count;
            _markersOff = false;
            KeepMoment(box);
            return _session.Count > before ? _store.On(_session[_session.Count - 1]).First() : null;
        }

        public void MarkersForTest(bool on) => _markersOff = !on;

        /// <summary>Pictures mode on the test folder, with its last picture; the clip is shown at its first frame.</summary>
        public string PicturesForTest(string testFolder)
        {
            SetLive(false);
            _store = UiMarkStore.Load(testFolder);
            _imageOf = 0;
            _test = true;
            Show(_store.Pictures[_store.Pictures.Count - 1].id);
            LoadClip(Picture);
            List<UiMark> all = _store.On(_picture).ToList();
            _store.Hide(all[0], true);
            if (_clip.Count > 0) { _clipShown = true; _clipAt = _clip[0].ms; }
            return $"picture {_picture}, {_clip.Count} frames of the clip, comment 1 hidden: {all[0].hidden}";
        }

        /// <summary>Zooms and moves with the window's own events: a wheel at the middle, then a drag with the right button. Says where the picture is.</summary>
        public string ZoomForTest()
        {
            ZoomTo(1f, Vector2.zero);
            var middle = new Vector2((position.width - Side) / 2f, position.height / 2f);
            for (int i = 0; i < 4; i++) SendEvent(new Event { type = EventType.ScrollWheel, mousePosition = middle, delta = new Vector2(0f, -3f) });
            float zoomed = _zoom;
            Vector2 before = _pan;
            SendEvent(new Event { type = EventType.MouseDown, button = 1, mousePosition = middle });
            SendEvent(new Event { type = EventType.MouseDrag, button = 1, mousePosition = middle + new Vector2(0f, 90f), delta = new Vector2(0f, 90f) });
            SendEvent(new Event { type = EventType.MouseUp, button = 1, mousePosition = middle + new Vector2(0f, 90f) });
            Vector2 right = _pan - before;
            _move = true;
            int comments = _store.Comments.Count;
            SendEvent(new Event { type = EventType.MouseDown, button = 0, mousePosition = middle });
            SendEvent(new Event { type = EventType.MouseDrag, button = 0, mousePosition = middle + new Vector2(0f, 60f), delta = new Vector2(0f, 60f) });
            SendEvent(new Event { type = EventType.MouseUp, button = 0, mousePosition = middle + new Vector2(0f, 60f) });
            _move = false;
            Vector2 left = _pan - before - right;
            SendEvent(new Event { type = EventType.KeyDown, keyCode = KeyCode.KeypadPlus });
            return $"wheel to {zoomed:0.00}, right drag moved {right}, left drag with Move moved {left}, {_store.Comments.Count - comments} boxes drawn by it, + key to {_zoom:0.00}";
        }

        public string FolderForTest => _store.Dir;
    }
}

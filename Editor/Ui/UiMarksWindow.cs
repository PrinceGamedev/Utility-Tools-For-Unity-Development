using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace UtilityTools.Ui
{
    /// <summary>Marks areas on a picture of the real Game view, or on the running game itself (UiMarksWindow.Live.cs), and writes a
    /// comment to each. See UiMarks.cs for what is kept.</summary>
    internal partial class UiMarksWindow : EditorWindow
    {
        private const float Side = 340f, Bar = 28f, Smallest = 14f;
        private static readonly Color Pink = new Color(0.88f, 0.13f, 0.54f), Green = new Color(0.18f, 0.56f, 0.23f);

        [SerializeField] private int _picture, _comment;
        [SerializeField] private float _zoom = 1f;          // 1 = the whole picture fits
        [SerializeField] private Vector2 _pan;
        [SerializeField] private string _note = "";

        private UiMarkStore _store, _own;               // _store is another one only while a test runs
        [SerializeField] private bool _markersOff;
        private Texture2D _image;
        private int _imageOf;
        private Vector2 _scroll, _from;
        private bool _drawing, _unsaved, _toComment, _unfocus;
        private Rect _box;
        private double _saveAt;
        private const float ZoomStep = 1.35f;
        [System.NonSerialized] private bool _move, _space;
        [System.NonSerialized] private GUIStyle _percent, _number, _wrap, _small, _area;
        [System.NonSerialized] private GUIContent _shown, _hidden;             // Unity would bring them back empty after a recompile
        private string _key = "";

        [MenuItem("Tools/Utility Tools/UI Marks/Open", false, 0)]
        public static UiMarksWindow Open()
        {
            var window = GetWindow<UiMarksWindow>("UI Marks");
            window.minSize = new Vector2(720f, 420f);
            return window;
        }

        [MenuItem("Tools/Utility Tools/UI Marks/Take a Picture of the Game %#m", false, 1)]
        public static void TakePicture() => Open().Take();

        /// <summary>The window if it is open, without bringing it to the front.</summary>
        public static UiMarksWindow Current { get; private set; }
        /// <summary>The person's own comments, also while a test shows others.</summary>
        public UiMarkStore OwnStore => _own;

        private UiMarkPicture Picture => _store.Pictures.Find(p => p.id == _picture);
        private bool Typing => GUIUtility.keyboardControl != 0 && EditorGUIUtility.editingTextField;

        private void OnEnable()
        {
            Current = this;
            _store = _own = UiMarkStore.Load();
            if (_test) _session.Clear();
            _test = false;
            if (Picture == null) _picture = _store.Pictures.Count > 0 ? _store.Pictures[_store.Pictures.Count - 1].id : 0;
            UiMarkFiles.Written += FilesWritten;
            if (_liveOn) StartLive();
        }

        private void OnDisable()
        {
            StopReplay();
            StopLive();
            SaveNow();
            UiMarkFiles.Written -= FilesWritten;
            if (_image != null) DestroyImmediate(_image);
            if (_clipImage != null) DestroyImmediate(_clipImage);
            if (Current == this) Current = null;
        }

        private void OnFocus() => _key = "";                  // it may have been changed in Edit > Shortcuts
        private void OnLostFocus()
        {
            _space = false;
            SaveNow();
        }

        private void FilesWritten()
        {
            if (UiMarkFiles.Left == 0) _clipOf = 0;        // more frames may be there now
            Repaint();
        }

        private void OnInspectorUpdate()
        {
            if (_unsaved && EditorApplication.timeSinceStartup > _saveAt) SaveNow();
            if (_store != null && _store.TakeAnswers()) Repaint();
        }

        private void SaveNow()
        {
            if (!_unsaved) return;
            _unsaved = false;
            _store.Save();
        }

        private void Take()
        {
            UiMarkPicture taken = _store.TakePicture(out string problem, true);
            _note = taken == null ? problem : "";
            if (taken != null && !_liveOn) Show(taken.id);
            Repaint();
        }

        /// <summary>The new picture is shown, unless the person is busy here.</summary>
        public void TakenByKey(UiMarkPicture taken)
        {
            if (!_liveOn && _store == _own && !_drawing && !(focusedWindow == this && EditorGUIUtility.editingTextField)) Show(taken.id);
            Repaint();
        }

        private void Show(int picture)
        {
            _picture = picture;
            _comment = 0;
            _zoom = 1f;
            _pan = Vector2.zero;
            StopReplay();
            _clipOf = 0;
            _clipShown = false;
            _unfocus = true;
        }

        private void OnGUI()
        {
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            Styles();
            if (_unfocus && Event.current.type == EventType.Layout)                            // here, so that the focus of other windows stays
            {
                _unfocus = false;
                GUI.FocusControl(null);
            }
            Keys();
            UiMarkPicture picture = Picture;
            TopBar(picture);
            LoadClip(picture);
            float strip = _liveOn || _clip.Count > 0 ? Bar : 0f;
            var stage = new Rect(0f, Bar, position.width - Side, position.height - Bar - strip);
            EditorGUI.DrawRect(stage, new Color(0.13f, 0.12f, 0.15f));
            if (_liveOn) LiveStage(stage);
            else if (picture == null)
            {
                string key = KeyName();
                GUI.Label(new Rect(stage.x + 24f, stage.y + 24f, stage.width - 48f, 200f),
                    "1. Show the screen in the Game view, in Play Mode or not, in the resolution you want.\n2. Press \"Take a picture\"" + (key.Length > 0 ? $", or {key} while you play" : "") +
                    ".\n3. Drag a box on the picture and write what should change.\n\nFor something that moves: press \"Live\" and mark it on the running game.", _wrap);
            }
            else
            {
                Texture2D image = _clipShown ? ClipImage() : Image(picture);
                Stage(stage, image, picture.width, picture.height, _store.On(picture.id), UiMarkFiles.Left > 0 ? "The picture is being saved ..." : "The picture's file is gone.");
            }
            if (strip > 0f)
            {
                GUILayout.BeginArea(new Rect(0f, stage.yMax, stage.width, strip), EditorStyles.toolbar);
                GUILayout.BeginHorizontal();
                if (_liveOn) LiveStrip();
                else ClipStrip();
                GUILayout.EndHorizontal();
                GUILayout.EndArea();
            }
            List(new Rect(stage.xMax, Bar, Side, position.height - Bar), picture);
            if (Event.current.type == EventType.Repaint) Painted(start);
        }

        private void Keys()
        {
            Event e = Event.current;
            if (e.type == EventType.KeyUp && e.keyCode == KeyCode.Space && _space) { _space = false; Repaint(); }
            if (e.type != EventType.KeyDown || e.control || e.alt || e.command || Typing) return;
            switch (e.keyCode)
            {
                case KeyCode.H: _markersOff = !_markersOff; break;
                case KeyCode.Space: _space = true; break;                                      // held: move the picture with the left button
                case KeyCode.Plus: case KeyCode.Equals: case KeyCode.KeypadPlus: ZoomTo(_zoom * ZoomStep, Vector2.zero); break;
                case KeyCode.Minus: case KeyCode.KeypadMinus: ZoomTo(_zoom / ZoomStep, Vector2.zero); break;
                case KeyCode.Alpha0: case KeyCode.Keypad0: ZoomTo(1f, Vector2.zero); break;
                default: return;
            }
            e.Use();
            Repaint();
        }

        // from: the place that stays where it is, from the middle of the picture area.
        private void ZoomTo(float zoom, Vector2 from)
        {
            float before = _zoom;
            _zoom = Mathf.Clamp(zoom, 1f, 12f);
            if (_zoom < 1.01f) _zoom = 1f;
            _pan = _zoom <= 1f ? Vector2.zero : _pan + (from - _pan) * (1f - _zoom / before);
            Repaint();
        }

        private bool Moving => _move || _space;

        private string KeyName()
        {
            if (_key.Length == 0) _key = UiMarkKey.Name is string name && name.Length > 0 ? name : " ";
            return _key.Trim();
        }

        private void TopBar(UiMarkPicture picture)
        {
            GUILayout.BeginArea(new Rect(0f, 0f, position.width, Bar), EditorStyles.toolbar);
            GUILayout.BeginHorizontal();
            if (GUILayout.Toggle(!_liveOn, new GUIContent("Pictures", "Pictures that were taken, with their comments."), EditorStyles.toolbarButton, GUILayout.Width(62f)) && _liveOn) { SetLive(false); GUIUtility.ExitGUI(); }
            if (GUILayout.Toggle(_liveOn, new GUIContent("Live", "The running game. A box you draw keeps that moment, with a short clip around it."), EditorStyles.toolbarButton, GUILayout.Width(44f)) && !_liveOn) { SetLive(true); GUIUtility.ExitGUI(); }
            GUILayout.Space(6f);
            string key = KeyName();
            if (GUILayout.Button(new GUIContent("Take a picture", key.Length > 0 ? $"{key} takes one while you play. Change the key in Edit > Shortcuts, \"UI Marks\"." : "It has no key now. Set one in Edit > Shortcuts, \"UI Marks\"."),
                EditorStyles.toolbarButton, GUILayout.Width(96f))) { Take(); GUIUtility.ExitGUI(); }
            int at = _store.Pictures.IndexOf(picture), count = _store.Pictures.Count;
            if (_liveOn)
            {
                GUILayout.Label(count == 1 ? "1 picture" : $"{count} pictures", GUILayout.Width(76f));
                GUILayout.Label(_live.Width == 0 ? "" : $"{_live.Width} x {_live.Height}", _small, GUILayout.MinWidth(20f));
            }
            else
            {
                using (new EditorGUI.DisabledScope(at <= 0)) if (GUILayout.Button("<", EditorStyles.toolbarButton, GUILayout.Width(24f))) Show(_store.Pictures[at - 1].id);
                GUILayout.Label(picture == null ? "No picture" : $"Picture {at + 1} of {count}", GUILayout.Width(100f));
                using (new EditorGUI.DisabledScope(at < 0 || at >= count - 1)) if (GUILayout.Button(">", EditorStyles.toolbarButton, GUILayout.Width(24f))) Show(_store.Pictures[at + 1].id);
                if (picture != null) GUILayout.Label($"{picture.width} x {picture.height}   {picture.scenes}   {picture.mode}   {picture.taken}", _small, GUILayout.MinWidth(20f));
            }
            GUILayout.FlexibleSpace();
            _markersOff = !GUILayout.Toggle(!_markersOff, new GUIContent("Markers", "Show or hide all boxes and numbers. Key: H"), EditorStyles.toolbarButton, GUILayout.Width(60f));
            if (_liveOn || picture != null)
            {
                using (new EditorGUI.DisabledScope(_zoom <= 1f)) if (GUILayout.Button(new GUIContent("-", "Zoom out. Mouse wheel, or the - key"), EditorStyles.toolbarButton, GUILayout.Width(24f))) ZoomTo(_zoom / ZoomStep, Vector2.zero);
                GUILayout.Label(Mathf.RoundToInt(_zoom * 100f) + "%", _percent, GUILayout.Width(44f));
                using (new EditorGUI.DisabledScope(_zoom >= 12f)) if (GUILayout.Button(new GUIContent("+", "Zoom in. Mouse wheel, or the + key"), EditorStyles.toolbarButton, GUILayout.Width(24f))) ZoomTo(_zoom * ZoomStep, Vector2.zero);
                _move = GUILayout.Toggle(_move, new GUIContent("Move", "On: drag moves the picture. Off: drag draws a box.\nAlways: hold Space and drag, or drag with the right button."), EditorStyles.toolbarButton, GUILayout.Width(44f));
                if (GUILayout.Button(new GUIContent("Whole picture", "Key: 0"), EditorStyles.toolbarButton, GUILayout.Width(90f))) ZoomTo(1f, Vector2.zero);
            }
            int open = _store.Comments.Count(c => !c.done);
            using (new EditorGUI.DisabledScope(open == 0 || _store != _own))
                if (GUILayout.Button(new GUIContent($"Send ({open})", "Tells the agent that your marks are ready. You don't have to write anything in the chat."), EditorStyles.toolbarButton, GUILayout.Width(66f))) { Send(); GUIUtility.ExitGUI(); }
            if (!_liveOn && picture != null && GUILayout.Button("Delete picture", EditorStyles.toolbarButton, GUILayout.Width(90f)) &&
                EditorUtility.DisplayDialog("Delete this picture?", $"The picture and its {_store.On(picture.id).Count()} comments are deleted. This can't be undone.", "Delete", "Keep"))
            {
                Show(0);
                _store.Remove(picture);
                Show(_store.Pictures.Count > 0 ? _store.Pictures[Mathf.Clamp(at, 0, _store.Pictures.Count - 1)].id : 0);
                GUIUtility.ExitGUI();
            }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        // The same two small files as a page's Send button uses (marks.py): .sent is read by the agent, .waiting is touched while one waits.
        private void Send()
        {
            SaveNow();
            _note = "";
            bool heard = UiMarkSend.Send();
            ShowNotification(new GUIContent(heard ? "Sent. Answers appear here." : "Kept. Nobody is listening now: say \"read\" in the chat."), 3.0);
        }

        // ------------------------------------------------------------ the picture

        private void Stage(Rect stage, Texture image, int width, int height, IEnumerable<UiMark> comments, string missing)
        {
            List<UiMark> marks = _markersOff ? new List<UiMark>() : comments.Where(c => !c.hidden).ToList();
            GUI.BeginClip(stage);
            var room = new Rect(0f, 0f, stage.width, stage.height);
            Rect drawn = Placed(room, width, height);
            Color tint = GUI.color;
            GUI.color = Color.white;                                                           // without the tint of Play Mode, as the Game view does
            if (image != null) GUI.DrawTexture(drawn, image, ScaleMode.StretchToFill, false);
            GUI.color = tint;
            if (image == null) GUI.Label(new Rect(24f, 24f, room.width - 48f, 40f), missing, _wrap);
            float k = drawn.width / width;

            foreach (UiMark c in marks) Mark(drawn, k, c.Area, c.done ? Green : Pink, c.id == _comment, Number(c));
            if (_drawing) Mark(drawn, k, _box, Pink, true, null);
            Mouse(room, drawn, k, width, height, marks);
            GUI.EndClip();
        }

        private Rect Placed(Rect room, int width, int height)
        {
            float k = Mathf.Min((room.width - 40f) / width, (room.height - 40f) / height) * _zoom;
            Vector2 size = new Vector2(width, height) * k;
            Vector2 most = Vector2.Max(Vector2.zero, (size - room.size) / 2f + new Vector2(60f, 60f));      // it can't be pushed out of sight
            _pan = _zoom <= 1f ? Vector2.zero : new Vector2(Mathf.Clamp(_pan.x, -most.x, most.x), Mathf.Clamp(_pan.y, -most.y, most.y));
            return new Rect(room.center - size / 2f + _pan, size);
        }

        // In Live every box has a picture of its own, so the picture's number is the comment's: otherwise all of them would be "1".
        private string Number(UiMark c) => (_liveOn ? _store.Pictures.FindIndex(p => p.id == c.picture) + 1 : c.number).ToString();

        private void Mark(Rect drawn, float k, Rect box, Color colour, bool picked, string number)
        {
            var r = new Rect(drawn.x + box.x * k, drawn.y + box.y * k, box.width * k, box.height * k);
            float line = picked ? 3f : 2f;
            EditorGUI.DrawRect(r, new Color(colour.r, colour.g, colour.b, picked ? 0.2f : 0.1f));
            Frame(new Rect(r.x - line - 1f, r.y - line - 1f, r.width + 2f * line + 2f, r.height + 2f * line + 2f), 1f, Color.white);
            Frame(new Rect(r.x - line, r.y - line, r.width + 2f * line, r.height + 2f * line), line, colour);
            if (number == null) return;
            Rect plate = Plate(r, number);
            EditorGUI.DrawRect(new Rect(plate.x - 1f, plate.y - 1f, plate.width + 2f, plate.height + 2f), Color.white);
            EditorGUI.DrawRect(plate, colour);
            GUI.Label(plate, number, _number);
        }

        private static Rect Plate(Rect r, string number) => new Rect(r.x - 14f, r.y - 16f, 14f + 9f * number.Length, 20f);     // on the corner, outside: it must not cover the part

        private static void Frame(Rect r, float line, Color colour)
        {
            EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, line), colour);
            EditorGUI.DrawRect(new Rect(r.x, r.yMax - line, r.width, line), colour);
            EditorGUI.DrawRect(new Rect(r.x, r.y, line, r.height), colour);
            EditorGUI.DrawRect(new Rect(r.xMax - line, r.y, line, r.height), colour);
        }

        private void Mouse(Rect room, Rect drawn, float k, int width, int height, List<UiMark> marks)
        {
            Event e = Event.current;
            int id = GUIUtility.GetControlID(FocusType.Passive);
            if (Moving) EditorGUIUtility.AddCursorRect(room, MouseCursor.Pan);
            Vector2 at = new Vector2(Mathf.Clamp((e.mousePosition.x - drawn.x) / k, 0f, width), Mathf.Clamp((e.mousePosition.y - drawn.y) / k, 0f, height));
            switch (e.GetTypeForControl(id))
            {
                case EventType.ScrollWheel when room.Contains(e.mousePosition):                 // zoom to the pointer
                    ZoomTo(_zoom * Mathf.Pow(1.08f, -e.delta.y), e.mousePosition - room.center);
                    e.Use();
                    break;
                case EventType.MouseDown when room.Contains(e.mousePosition):
                    GUI.FocusControl(null);
                    GUIUtility.hotControl = id;
                    if (e.button == 0 && !Moving)
                    {
                        UiMark hit = marks.LastOrDefault(c => Plate(new Rect(drawn.x + c.Area.x * k, drawn.y + c.Area.y * k, 0f, 0f), Number(c)).Contains(e.mousePosition));
                        if (hit != null) { Pick(hit.id); GUIUtility.hotControl = 0; }
                        else if (!_liveOn || _live.Begin()) { StopReplay(); _drawing = true; _from = at; _box = new Rect(at, Vector2.zero); }
                    }
                    e.Use();
                    break;
                case EventType.MouseDrag when GUIUtility.hotControl == id:
                    if (_drawing) _box = Rect.MinMaxRect(Mathf.Min(at.x, _from.x), Mathf.Min(at.y, _from.y), Mathf.Max(at.x, _from.x), Mathf.Max(at.y, _from.y));
                    else _pan += e.delta;                                                      // Move, Space, or the right or middle button
                    e.Use();
                    break;
                case EventType.MouseUp when GUIUtility.hotControl == id:
                    GUIUtility.hotControl = 0;
                    if (_drawing)
                    {
                        _drawing = false;
                        if (_box.width * k < Smallest && _box.height * k < Smallest)            // a click marks a small square
                        {
                            float half = width * 0.06f;
                            _box = new Rect(_from.x - half, _from.y - half, 2f * half, 2f * half);
                        }
                        _markersOff = false;
                        if (_liveOn) KeepMoment(_box);
                        else Pick(_store.Add(Picture, _box, _clipShown ? ClipMs : 0).id);
                    }
                    e.Use();
                    break;
                case EventType.KeyDown when e.keyCode == KeyCode.Escape && _drawing:
                    _drawing = false;
                    _live?.Cancel();
                    GUIUtility.hotControl = 0;
                    e.Use();
                    break;
            }
        }

        private void Pick(int comment)
        {
            _comment = comment;
            _toComment = true;
            Repaint();
        }

        private Texture2D Image(UiMarkPicture picture)
        {
            if (_image != null && _imageOf == picture.id) return _image;
            if (_image != null) DestroyImmediate(_image);
            string file = _store.Dir + picture.file;
            if (!File.Exists(file) || new FileInfo(file).Length == 0) return null;
            _image = new Texture2D(2, 2, TextureFormat.RGBA32, true) { hideFlags = HideFlags.HideAndDontSave };
            _image.LoadImage(File.ReadAllBytes(file));
            _imageOf = picture.id;
            return _image;
        }

        // ------------------------------------------------------------ the comments

        private void List(Rect side, UiMarkPicture picture)
        {
            GUILayout.BeginArea(new Rect(side.x + 10f, side.y + 8f, side.width - 16f, side.height - 12f));
            if (_note.Length > 0) EditorGUILayout.HelpBox(_note, MessageType.Warning);
            if (_store != _own)
            {
                EditorGUILayout.HelpBox("This is a test. Your own comments are safe and not shown here.", MessageType.Info);
                if (GUILayout.Button("Back to my comments")) { SetLive(false); GUIUtility.ExitGUI(); }
            }
            List<UiMark> comments = _liveOn ? SessionComments() : picture == null ? new List<UiMark>() : _store.On(picture.id).ToList();
            if (_liveOn && comments.Count == 0)
                GUILayout.Label("Play in the Game view. Drag a box here on what should change: that moment is kept, with a short clip. Pause to look back up to 4 seconds. Zoom: wheel, or - and +. Move: hold Space and drag.", _wrap);
            else if (picture != null && comments.Count == 0) GUILayout.Label("Drag a box on the picture to add a comment. Zoom: wheel, or - and +. Move: hold Space and drag.", _wrap);
            _scroll = GUILayout.BeginScrollView(_scroll);
            foreach (UiMark c in comments) if (!Card(c, comments)) break;
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private bool Card(UiMark c, List<UiMark> all)
        {
            Color colour = GUI.color;
            if (c.hidden) GUI.color = new Color(colour.r, colour.g, colour.b, colour.a * 0.5f);
            GUILayout.BeginVertical(EditorStyles.helpBox);
            GUILayout.BeginHorizontal();
            Rect plate = GUILayoutUtility.GetRect(28f, 20f, GUILayout.Width(28f));
            EditorGUI.DrawRect(plate, c.done ? Green : Pink);
            GUI.Label(plate, Number(c), _number);
            GUILayout.Label((_liveOn ? "picture " + Number(c) + "  " : "") + (c.at != 0 ? Seconds(c.at / 1000f) + "  " : "") + (c.done ? "done  " : "") + (c.objects.Count > 0 ? c.objects[0].path.Split('/').Last() : ""), _small, GUILayout.MinWidth(20f));
            if (GUILayout.Button(c.hidden ? _hidden : _shown, EditorStyles.miniButton, GUILayout.Width(42f)))
            {
                if (Event.current.alt) _store.Solo(c, all);
                else _store.Hide(c, !c.hidden);
            }
            using (new EditorGUI.DisabledScope(c.objects.Count == 0))
                if (GUILayout.Button("Select", EditorStyles.miniButton, GUILayout.Width(52f))) Select(c);
            bool delete = GUILayout.Button("Delete", EditorStyles.miniButton, GUILayout.Width(52f));
            GUILayout.EndHorizontal();

            GUI.SetNextControlName("comment" + c.id);
            string text = EditorGUILayout.TextArea(c.text, _area, GUILayout.MinHeight(44f));
            if (text != c.text)
            {
                c.text = text;
                _unsaved = true;
                _saveAt = EditorApplication.timeSinceStartup + 0.5;
            }
            if (!string.IsNullOrEmpty(c.answer)) GUILayout.Label("Answer: " + c.answer, _wrap);
            GUILayout.EndVertical();
            GUI.color = colour;

            Rect card = GUILayoutUtility.GetLastRect();
            if (Event.current.type == EventType.Repaint && c.id == _comment) Frame(card, 2f, c.done ? Green : Pink);
            if (GUI.GetNameOfFocusedControl() == "comment" + c.id && _comment != c.id && !_toComment) { _comment = c.id; Repaint(); }
            if (_toComment && c.id == _comment && Event.current.type == EventType.Repaint)
            {
                _toComment = false;
                _scroll.y = Mathf.Max(0f, card.y - 8f);
                EditorGUI.FocusTextInControl("comment" + c.id);
                Repaint();
            }
            if (!delete || c.text.Trim().Length > 0 && !EditorUtility.DisplayDialog("Delete this comment?", $"{Number(c)}. {c.text}", "Delete", "Keep")) return true;
            if (_liveOn && _store.On(c.picture).Count() == 1) RemoveMoment(c.picture);         // the moment was kept for this comment only
            else _store.Remove(c);
            GUI.FocusControl(null);
            GUIUtility.ExitGUI();
            return false;
        }

        private void Select(UiMark c)
        {
            GameObject found = c.objects.Select(UiMarkCapture.Find).FirstOrDefault(o => o != null);
            _note = found == null ? $"The objects of comment {Number(c)} are not in the open scenes now." : "";
            if (found == null) return;
            Selection.activeGameObject = found;
            EditorGUIUtility.PingObject(found);
        }

        private void Styles()
        {
            if (_number != null) return;
            _number = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 13, padding = new RectOffset() };
            foreach (GUIStyleState s in new[] { _number.normal, _number.hover }) s.textColor = Color.white;
            _wrap = new GUIStyle(EditorStyles.label) { wordWrap = true, fontSize = 13 };
            _percent = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter };
            _small = new GUIStyle(EditorStyles.miniLabel) { clipping = TextClipping.Clip };
            _shown = new GUIContent("Hide", "Hide this marker. Alt+click: show only this one.");
            _hidden = new GUIContent("Show", "Show this marker. Alt+click: show only this one.");
            _area = new GUIStyle(EditorStyles.textArea) { wordWrap = true, fontSize = 13 };
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UtilityTools.Ui
{
    /// <summary>For whoever changes UiMarks: checks through the AI Console. Nothing here writes into the person's comments, but
    /// marks.live.mark with "real".
    ///   run marks.selftest          the data, the files, the key and the motion of the open scene; needs no Play Mode
    ///   run marks.live [off]        opens the window in Live and says what it costs; send it twice, a few seconds apart
    ///   run marks.live.mark x y w h [real]     marks a moment as if this box (picture pixels, from the top left) had been dragged</summary>
    internal static class UiMarkChecks
    {
        private const string Folder = "Logs/UiMarksTest/";
        private static readonly List<string> Failed = new List<string>();
        private static int _checks;

        [AgentCommand("marks.live", "marks.live [off]")]
        public static string Live(string arguments)
        {
            if (arguments.Trim() == "off")
            {
                if (UiMarksWindow.Current != null) UiMarksWindow.Current.LiveForTest(false);
                return "Live is off";
            }
            UiMarksWindow window = UiMarksWindow.Current != null ? UiMarksWindow.Current : UiMarksWindow.Open();
            string line = $"{window.LiveForTest(true).Report()}, {window.PaintReport()}, writing files held up at most {UiMarkFiles.Worst.ToString("0.0", CultureInfo.InvariantCulture)} ms ({UiMarkFiles.Left} left), " +
                $"{EditorApplication.isPlaying switch { false => "Edit Mode", true => EditorApplication.isPaused ? "paused" : "playing" }}, key {(UiMarkKey.IsListening ? "read in the game" : "not read in the game")}, data {window.FolderForTest}";
            UiMarkFiles.Worst = 0.0;
            return line;
        }

        [AgentCommand("marks.live.mark", "marks.live.mark <x> <y> <w> <h> [real]")]
        public static string Mark(string arguments)
        {
            string[] words = arguments.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            bool real = words.Length == 5 && words[4] == "real";
            if (words.Length != (real ? 5 : 4)) throw new ArgumentException("marks.live.mark <x> <y> <w> <h> [real]");
            float[] box = words.Take(4).Select(w => float.Parse(w, CultureInfo.InvariantCulture)).ToArray();

            UiMarksWindow window = UiMarksWindow.Current != null ? UiMarksWindow.Current : UiMarksWindow.Open();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            UiMark comment = window.MarkForTest(new Rect(box[0], box[1], box[2], box[3]), real, Folder);
            long ms = watch.ElapsedMilliseconds;
            return $"picture {comment.picture} in {window.FolderForTest}, comment {comment.number}, {comment.objects.Count} objects under the box ({string.Join(" ; ", comment.objects.Take(2).Select(o => o.path))}), " +
                $"marking took {ms} ms. The picture and picture_{comment.picture}_clip/ are complete about 2 s from now, with motion.json last";
        }

        /// <summary>What follows a press of the key: exactly one picture, and nothing else may change. "wait": the person presses the real key
        /// in the next 60 seconds. The pictures are deleted again. The answer comes in Logs/UiMarksTest/key.txt.</summary>
        [AgentCommand("marks.key", "marks.key [wait]")]
        public static string PressKey(string arguments)
        {
            if (!EditorApplication.isPlaying) throw new InvalidOperationException("only in Play Mode");
            bool wait = arguments.Trim() == "wait";
            if (!wait) UiMarkCapture.GameWindow().Focus();                                  // as when the person plays
            EditorWindow focus = wait ? null : EditorWindow.focusedWindow;
            List<int> before = Store().Pictures.Select(p => p.id).ToList();
            double start = EditorApplication.timeSinceStartup, end = start + (wait ? 60.0 : 2.0);
            int seen = 0, frame = -1;
            File.Delete(Folder + "key.txt");
            if (!wait) UiMarkKey.PressForTest();
            EditorApplication.update += Watch;
            return wait ? "waiting for the person" : "pressed";

            UiMarkStore Store() => UiMarksWindow.Current != null ? UiMarksWindow.Current.OwnStore : UiMarkStore.Load();

            void Watch()
            {
                double now = EditorApplication.timeSinceStartup;
                if (wait && Time.frameCount != frame && UiMarkKey.Down(KeyCode.F8)) { frame = Time.frameCount; seen++; focus = EditorWindow.focusedWindow; end = Math.Min(end, now + 3.0); }
                if (now < end && EditorApplication.isPlaying) return;
                EditorApplication.update -= Watch;
                UiMarkStore store = Store();
                List<UiMarkPicture> taken = store.Pictures.Where(p => !before.Contains(p.id)).ToList();
                string line = $"{taken.Count} picture(s), {(wait ? $"{seen} press(es) seen in the game, " : "")}focus {(EditorWindow.focusedWindow == focus ? "unchanged" : "CHANGED")}, {(EditorApplication.isPaused ? "PAUSED" : "still running")} " +
                    string.Join(", ", taken.Select(p => $"{p.width}x{p.height} {p.mode} {(File.Exists(store.Dir + p.file) ? new FileInfo(store.Dir + p.file).Length / 1024 : 0)} KB"));
                foreach (UiMarkPicture p in taken) store.Remove(p);
                Directory.CreateDirectory(Folder);
                File.WriteAllText(Folder + "key.txt", line);
            }
        }

        [AgentCommand("marks.pictures")]
        public static string Pictures() => (UiMarksWindow.Current != null ? UiMarksWindow.Current : UiMarksWindow.Open()).PicturesForTest(Folder);

        [AgentCommand("marks.zoom")]
        public static string Zoom() => UiMarksWindow.Current != null ? UiMarksWindow.Current.ZoomForTest() : throw new InvalidOperationException("the window is not open");

        /// <summary>What our window shows now, as Logs/UiMarksTest/window.png. off: markers hidden.</summary>
        [AgentCommand("marks.look", "marks.look [off]")]
        public static string Look(string arguments)
        {
            UiMarksWindow window = UiMarksWindow.Current;
            if (window == null) throw new InvalidOperationException("the window is not open");
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            object view = typeof(EditorWindow).GetField("m_Parent", any).GetValue(window);
            window.MarkersForTest(arguments.Trim() != "off");
            float k = EditorGUIUtility.pixelsPerPoint;
            int w = (int)(window.position.width * k), h = (int)(window.position.height * k);
            var target = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var upright = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            view.GetType().GetMethod("RepaintImmediately", any, null, Type.EmptyTypes, null)?.Invoke(view, null);
            view.GetType().GetMethod("GrabPixels", any).Invoke(view, new object[] { target, new Rect(0, 0, w, h) });
            Graphics.Blit(target, upright, new Vector2(1f, -1f), new Vector2(0f, 1f));
            RenderTexture.active = null;
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Folder + "window.png", UiMarkFiles.Png(upright));
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(upright);
            return $"{Folder}window.png {w}x{h}";
        }

        [AgentCommand("marks.selftest")]
        public static string SelfTest()
        {
            const string dir = Folder + "selftest/";
            Failed.Clear();
            _checks = 0;
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);
            string motion;
            try
            {
                OldFormat(dir + "old/");
                Comments(dir + "new/");
                Deletes(dir + "delete/");
                Files(dir);
                Check(UiMarkLive.FrameName(-533) == "f_-0533.jpg" && UiMarkLive.FrameName(0) == "f_+0000.jpg" && UiMarkLive.FrameMs("a/f_-0533.jpg") == -533 && UiMarkLive.FrameMs("f_+1467.jpg") == 1467, "names of the clip's frames");
                motion = Motion();
            }
            finally { Directory.Delete(dir, true); }

            string key = UiMarkKey.Name;                                                    // "" is allowed: the person can take the key away
            Check(key != null, "the key can be read");
            if (Failed.Count > 0) throw new Exception($"{Failed.Count} of {_checks} checks failed: " + string.Join(" ; ", Failed));
            return $"ok, {_checks} checks. Key: {(key.Length > 0 ? key : "none")}. {motion}";
        }

        private static void Check(bool good, string what)
        {
            _checks++;
            if (!good) Failed.Add(what);
        }

        // The person's own file, and one as it was before clips: every comment must be there.
        private static void OldFormat(string dir)
        {
            Directory.CreateDirectory(dir);
            const string old = "{\"nextPicture\":3,\"nextComment\":4,\"pictures\":[{\"id\":2,\"width\":1125,\"height\":2436,\"file\":\"picture_2.png\",\"view\":\"Game\",\"scenes\":\"HomeScene\",\"mode\":\"Play Mode\",\"taken\":\"2026-12-29 18:32:33\"}]," +
                "\"comments\":[{\"number\":1,\"id\":1,\"picture\":2,\"x\":10.0,\"y\":20.0,\"w\":30.0,\"h\":40.0,\"text\":\"one\",\"answer\":\"\",\"saved\":\"\",\"done\":false,\"objects\":[]}," +
                "{\"number\":2,\"id\":3,\"picture\":2,\"x\":1.0,\"y\":2.0,\"w\":3.0,\"h\":4.0,\"text\":\"two\",\"answer\":\"yes\",\"saved\":\"\",\"done\":true,\"objects\":[]}]}";
            File.WriteAllText(dir + "comments.json", old);
            File.WriteAllText(dir + "picture_2.png", "x");
            UiMarkStore store = UiMarkStore.Load(dir);
            Check(store.Comments.Count == 2 && store.Comments[1].answer == "yes" && store.Comments[1].done && !store.Comments[0].hidden && store.Comments[0].at == 0, "old format: comments");
            Check(store.Pictures.Count == 1 && !store.Pictures[0].live && string.IsNullOrEmpty(store.Pictures[0].clip), "old format: pictures");

            Check(store.Comments[0].BoxText == "10 20 30 40" && File.Exists(dir + "marks.json") && File.ReadAllText(dir + "comments.json") == old, "old format: the boxes, and its file stays as it was");
            UiMark third = store.Add(store.Pictures[0], new Rect(0, 0, 5, 5));
            Check(third.id == 4, "old format: ids go on");

            if (!File.Exists(UiMarkStore.Real + "comments.json")) return;
            string real = File.ReadAllText(UiMarkStore.Real + "comments.json");
            File.Delete(dir + "marks.json");
            File.WriteAllText(dir + "comments.json", real);
            foreach (Match m in Regex.Matches(real, "\"file\": *\"([^\"/\\\\]+)\"")) File.WriteAllText(dir + m.Groups[1].Value, "x");
            store = UiMarkStore.Load(dir);
            int before = store.Comments.Count;
            Check(before == Regex.Matches(real, "\"number\": *\\d").Count, "the person's file: all comments are read");
            List<string> texts = store.Comments.Select(c => c.text).ToList();
            store.Save();
            Check(UiMarkStore.Load(dir).Comments.Select(c => c.text).SequenceEqual(texts), "the person's file: the same after saving");
        }

        private static void Comments(string dir)
        {
            UiMarkStore store = UiMarkStore.Load(dir);
            UiMarkPicture picture = NewPicture(store);
            UiMark[] c = Enumerable.Range(0, 3).Select(i => store.Add(picture, new Rect(i, 0, 5, 5))).ToArray();
            Check(c.Select(x => x.number).SequenceEqual(new[] { 1, 2, 3 }), "numbers 1, 2, 3");
            store.Remove(c[1]);
            Check(c[0].number == 1 && c[2].number == 2, "a delete closes the gap");
            c[1] = store.Add(picture, new Rect(9, 0, 5, 5), -400);
            Check(c[1].number == 3 && c.Select(x => x.id).Distinct().Count() == 3, "an id is never used twice");

            store.Hide(c[0], true);
            Check(UiMarkStore.Load(dir).Comments.Count(x => x.hidden) == 1 && c[0].number == 1, "hidden is saved and keeps its number");
            List<UiMark> all = store.On(picture.id).ToList();
            store.Solo(c[2], all);
            Check(all.Count(x => !x.hidden) == 1 && !c[2].hidden, "solo shows one");
            store.Solo(c[2], all);
            Check(all.All(x => !x.hidden), "solo again shows all");

            picture.clip = UiMarkStore.ClipName(picture.id);
            picture.clipFrom = -2000;
            picture.clipTo = 1500;
            picture.gameTime = 12.5f;
            picture.live = picture.objectsLater = true;
            store.Save();
            UiMarkStore other = UiMarkStore.Load(dir);
            UiMarkPicture read = other.Pictures.Single();
            Check(read.clip == picture.clip && read.clipFrom == -2000 && read.clipTo == 1500 && read.gameTime == 12.5f && read.live && read.objectsLater, "the picture's fields are saved");
            Check(other.Comments.Single(x => x.id == c[1].id).at == -400, "the time on the clip is saved");
            Check(UiMarkStore.List(other).Contains($"clip {dir}{picture.clip}/ -2000 to 1500 ms"), "the list names the clip");

            // somebody else answers, and marks something on a new picture
            UiMark theirs = other.Comments.Single(x => x.id == c[0].id);
            theirs.answer = "made it bigger";
            theirs.done = true;
            UiMarkPicture second = NewPicture(other);
            second.live = true;
            second.clip = UiMarkStore.ClipName(second.id);
            other.Add(second, new Rect(1, 1, 5, 5));
            File.SetLastWriteTimeUtc(dir + "marks.json", DateTime.UtcNow.AddSeconds(5));    // two saves within one tick of the clock
            c[2].text = "written meanwhile";
            store.Save();
            UiMarkStore both = UiMarkStore.Load(dir);
            Check(both.Comments.Single(x => x.id == c[0].id).answer == "made it bigger" && both.Comments.Single(x => x.id == c[0].id).done, "an answer in the file is taken over");
            Check(both.Pictures.Count == 2 && both.Pictures[1].live && both.Pictures[1].clip == second.clip && both.On(second.id).Count() == 1, "a new picture in the file is taken over, with its comment");
            Check(both.Comments.Single(x => x.id == c[2].id).text == "written meanwhile", "a text written meanwhile stays");
        }

        private static void Deletes(string dir)
        {
            // words outlive their picture, and an answered one outlives its delete
            UiMarkStore words = UiMarkStore.Load(dir + "words/");
            UiMarkPicture gone = NewPicture(words);
            UiMark asked = words.Add(gone, new Rect(1, 2, 3, 4));
            asked.text = "not centred";
            words.Save();
            File.Delete(dir + "words/" + gone.file);
            words = UiMarkStore.Load(dir + "words/");
            Check(words.Comments.Count == 1 && words.Pictures.Count == 1, "words stay when the picture's file is gone");
            words.Comments[0].answer = "moved";
            words.Save();
            words.Remove(words.Pictures[0]);
            words = UiMarkStore.Load(dir + "words/");
            Check(words.Comments.Count == 0 && words.Old.Count == 1 && words.Old[0].text == "not centred", "an answered one is kept when its picture is deleted");
            Directory.Delete(dir + "words", true);

            UiMarkStore store = UiMarkStore.Load(dir);
            UiMarkPicture first = NewPicture(store), second = NewPicture(store);
            foreach (UiMarkPicture p in new[] { first, second })
            {
                p.clip = UiMarkStore.ClipName(p.id);
                Directory.CreateDirectory(dir + p.clip);
                File.WriteAllText(dir + p.clip + "/f_+0000.jpg", "x");
            }
            store.Add(first, new Rect(0, 0, 5, 5));
            store.Remove(first);
            Check(!Directory.Exists(dir + first.clip) && !File.Exists(dir + first.file) && !File.Exists(store.ObjectsFile(first.id)) && store.Comments.Count == 0, "a picture goes with its clip and comments");
            Check(Directory.Exists(dir + second.clip) && File.Exists(dir + second.file), "the other picture and clip stay");

            // a file that somebody has written names outside of the folder into
            File.WriteAllText(dir + "../outside.txt", "x");
            Directory.CreateDirectory(dir + "../outside");
            File.WriteAllText(dir + "../outside/keep.txt", "x");
            foreach (string name in new[] { "../outside", "..", ".", "" , Path.GetFullPath(dir + "../outside") })
            {
                UiMarkPicture bad = NewPicture(store);
                bad.file = "../outside.txt";
                bad.clip = name;
                store.Remove(bad);
            }
            Check(File.Exists(dir + "../outside.txt") && File.Exists(dir + "../outside/keep.txt") && File.Exists(dir + "marks.json") && File.Exists(dir + second.file), "a delete never leaves its own files");
        }

        // Light red above, dark blue below: the right way up and in the right brightness, written both ways.
        private static void Files(string dir)
        {
            Color32 above = new Color32(220, 90, 60, 255), below = new Color32(20, 40, 130, 10);
            var source = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            source.SetPixels32(Enumerable.Range(0, 64 * 64).Select(i => i / 64 < 32 ? below : above).ToArray());      // the first row is the lowest
            source.Apply();
            RenderTexture image = null;
            var read = new Texture2D(2, 2);
            try
            {
                UiMarkCapture.Fit(ref image, 64, 64);
                RenderTexture before = RenderTexture.active;
                Graphics.Blit(source, image);
                RenderTexture.active = before;
                int done = 0;
                int strip = UiMarkFiles.StripBytes;
                UiMarkFiles.StripBytes = 64 * 4 * 20;                                       // 4 strips, the last one shorter
                UiMarkFiles.Write(image, dir + "a.png", true, () => done++);
                UiMarkFiles.Write(image, dir + "a.jpg", false, () => done++);
                UiMarkFiles.Finish();
                UiMarkFiles.StripBytes = strip;
                File.WriteAllBytes(dir + "b.png", UiMarkFiles.Png(image));
                Check(done == 2 && UiMarkFiles.Left == 0, "pictures are written in the background");
                foreach ((string file, int most) in new[] { ("a.png", 3), ("b.png", 3), ("a.jpg", 14) })
                {
                    read.LoadImage(File.ReadAllBytes(dir + file));
                    Color32 high = read.GetPixel(32, 56), low = read.GetPixel(32, 8);
                    Check(read.width == 64 && Near(high, above, most) && Near(low, below, most), $"{file}: above {high} instead of {above}, below {low} instead of {below}");
                }
            }
            finally
            {
                Object.DestroyImmediate(source);
                Object.DestroyImmediate(read);
                if (image != null) Object.DestroyImmediate(image);
            }

            bool Near(Color32 a, Color32 b, int most) => Mathf.Abs(a.r - b.r) <= most && Mathf.Abs(a.g - b.g) <= most && Mathf.Abs(a.b - b.b) <= most;
        }

        // The fast recorder must find every part of the open scenes where the picture's own list has it.
        private static string Motion()
        {
            const int width = 1125, height = 2436;
            var now = new UiMarkMotion.Snapshot();
            var recorder = new UiMarkMotion();
            for (int i = 0; i < 3 * UiMarkMotion.Round; i++) recorder.Record(now, Array.Empty<int>());
            if (recorder.TooSlow) return $"Motion: {recorder.Ms:0.00} ms a frame, too slow here, so only after a mark";

            int same = 0;
            string worst = "";
            float most = 0f;
            foreach (IGrouping<int, UiMarkObject> parts in UiMarkCapture.VisibleObjects(width, height).GroupBy(o => o.id))
            {
                if (parts.Count() > 1) continue;
                UiMarkObject part = parts.First();
                if (!UiMarkMotion.Read(now, part.id, width, height, out Rect box, out _, out _, out _))
                {
                    Check(now.parts.Take(now.count).Any(p => p.id == part.id), "motion: not recorded: " + part.path);        // recorded but not readable: behind the camera
                    continue;
                }
                float off = Mathf.Max(Mathf.Abs(box.x - part.x), Mathf.Abs(box.y - part.y), Mathf.Abs(box.width - part.w), Mathf.Abs(box.height - part.h));
                if (off > most) { most = off; worst = part.path; }
                same++;
            }
            Check(most < 2f, $"motion: {worst} is {most:0.0} pixels off");
            return $"Motion: {same} of the open scenes' objects agree, {recorder.Parts} recorded in {recorder.Ms:0.00} ms a frame";
        }

        private static UiMarkPicture NewPicture(UiMarkStore store)
        {
            UiMarkPicture picture = store.Keep(new UiMarkPicture { width = 100, height = 200, view = "Test" }, new List<UiMarkObject>());
            File.WriteAllText(store.Dir + picture.file, "x");
            store.Save();
            return picture;
        }
    }
}

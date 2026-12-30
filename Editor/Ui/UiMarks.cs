using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace UtilityTools.Ui
{
    //  UiMarks — comments drawn on the real game screen. The window (Tools > UI Marks) takes a picture of the Game view, the
    //  person drags boxes on it and writes; F8 takes one while playing (UiMarkKey). In "Live" the window shows the running game and a
    //  box keeps that moment: a picture and a clip around it. "Send" tells the agent that waits (marks.py wait unity).
    //  The words are in .claude/workflow/marks/unity.json, in git with the project, in the format every marked page uses (marks.py):
    //    items                  id, number, text, box in picture pixels from the top left, parts and objects under it, best match first, answer, done
    //    old                    deleted ones that had an answer    ·    pictures   resolution, scene, Play or Edit Mode
    //  The pictures are large, so they stay on this computer, in Logs/UiComments/:
    //    picture_<n>.png        what the screen showed
    //    picture_<n>.objects.json   every object that was visible then, with its place
    //    picture_<n>_clip/      a Live moment: f_<ms from the picture>.jpg, 2 s before to 1.5 s after, and motion.json (place, turn, scale and
    //                           alpha of the objects under the box, frame by frame)
    //  Who answers a comment adds "answer" and "done": true to it (marks.py answer unity); the window shows both and never overwrites them.
    //  AI Console: run marks (list)   ·   run marks.picture (take a picture, for a before / after)   ·   tests: UiMarkChecks.cs
    [Serializable]
    internal class UiMarkObject
    {
        public string path, kind, shows;       // shows: the sprite's file, or the text
        public int id, order;                  // id: instance id, valid until the scene is loaded again
        public float x, y, w, h;
        public Rect Area => new Rect(x, y, w, h);
    }

    [Serializable]
    internal class UiMarkPicture
    {
        public int id, width, height;          // in the game's pixels, as all boxes
        public int scale = 1;                  // the file has this many times more pixels each way, for zooming in
        public string file, view, scenes, mode, taken;
        public string clip = "";               // the folder of its clip, "" = none
        public int clipFrom, clipTo;           // what the clip covers, in ms from the picture
        public float gameTime;                 // Time.unscaledTime of a Live moment
        public bool live, objectsLater;        // objectsLater: the picture is from a moment before, its objects were read when it was marked
    }

    [Serializable]
    internal class UiMark
    {
        public int number, id, picture;        // number: what the person sees, 1, 2, 3 … on each picture; a delete closes the gap. id never changes
        public float[] box = new float[4];     // x, y, w, h
        public List<string> parts = new List<string>();      // names of what is under it, best first
        public string text = "", answer = "", saved;
        public bool done, hidden;              // hidden: its marker is switched off in the window
        public int at;                         // drawn on the clip: ms from the picture. 0 = on the picture
        public List<UiMarkObject> objects = new List<UiMarkObject>();
        public Rect Area => box != null && box.Length == 4 ? new Rect(box[0], box[1], box[2], box[3]) : default;
        public string BoxText => string.Join(" ", (box ?? Array.Empty<float>()).Select(v => v.ToString("0.#", CultureInfo.InvariantCulture)));
    }

    [Serializable]
    internal class UiMarkObjects { public List<UiMarkObject> objects = new List<UiMarkObject>(); }

    internal class UiMarkStore
    {
        [Serializable]
        private class Data
        {
            public int format = 1, nextPicture = 1, next = 1;      // an id is never used twice
            public List<UiMarkPicture> pictures = new List<UiMarkPicture>();
            public List<UiMark> items = new List<UiMark>();
            public List<UiMark> old = new List<UiMark>();
        }

        // As it was before pages and Unity had one format.
        [Serializable]
        private class Before
        {
            public int format, nextPicture = 1, nextComment = 1;
            public List<UiMarkPicture> pictures = new List<UiMarkPicture>();
            public List<Box> comments = new List<Box>();

            [Serializable]
            public class Box : UiMark { public float x, y, w, h; }
        }

        public const string Real = "Logs/UiComments/";        // the pictures; tests use another folder
        public const string RealFile = ".claude/workflow/marks/unity.json";
        private const int OldOnes = 200;

        public string Dir { get; private set; } = Real;
        public string FilePath => Dir == Real ? RealFile : Dir + "marks.json";
        private string BeforePath => Dir + "comments.json";

        private Data _data = new Data();
        private DateTime _seen;

        public List<UiMarkPicture> Pictures => _data.pictures;
        public List<UiMark> Comments => _data.items;
        public List<UiMark> Old => _data.old;
        public IEnumerable<UiMark> On(int picture) => _data.items.Where(c => c.picture == picture);
        public string ObjectsFile(int picture) => $"{Dir}picture_{picture}.objects.json";
        private static string PictureName(int picture) => $"picture_{picture}.png";
        public static string ClipName(int picture) => $"picture_{picture}_clip";

        public static UiMarkStore Load(string dir = Real)
        {
            var store = new UiMarkStore { Dir = dir };
            store.Read();
            return store;
        }

        private void Read()
        {
            if (!File.Exists(FilePath))
            {
                if (File.Exists(BeforePath)) TakeBefore();
                return;
            }
            _data = JsonUtility.FromJson<Data>(File.ReadAllText(FilePath)) ?? new Data();
            _seen = File.GetLastWriteTimeUtc(FilePath);
            // Words stay without their picture: on another computer, or after Logs was emptied. A picture without both is nothing.
            _data.pictures.RemoveAll(p => !File.Exists(Dir + p.file) && !_data.items.Exists(c => c.picture == p.id));
        }

        // The file of the older tool is read once and stays as it is.
        private void TakeBefore()
        {
            var before = JsonUtility.FromJson<Before>(File.ReadAllText(BeforePath));
            if (before == null) return;
            _data = new Data { nextPicture = before.nextPicture, next = before.nextComment, pictures = before.pictures };
            foreach (Before.Box c in before.comments)
                _data.items.Add(new UiMark
                {
                    number = c.number, id = c.id, picture = c.picture, box = new[] { c.x, c.y, c.w, c.h }, text = c.text, answer = c.answer, saved = c.saved,
                    done = c.done, hidden = c.hidden, at = c.at, objects = c.objects, parts = Names(c.objects),
                });
            Save();
        }

        private static List<string> Names(List<UiMarkObject> objects) => objects.Select(o => o.path.Split('/').Last()).Distinct().ToList();

        /// <summary>Takes over answers written into the file by someone else. True when something changed.</summary>
        public bool TakeAnswers()
        {
            if (!File.Exists(FilePath) || File.GetLastWriteTimeUtc(FilePath) == _seen) return false;
            Data file;
            try { file = JsonUtility.FromJson<Data>(File.ReadAllText(FilePath)); }
            catch (Exception) { return false; }                // being written right now: next time
            if (file == null) return false;
            _seen = File.GetLastWriteTimeUtc(FilePath);
            foreach (UiMarkPicture picture in file.pictures)      // a picture taken through the AI Console meanwhile
                if (picture.id >= _data.nextPicture) _data.pictures.Add(picture);
            _data.nextPicture = Mathf.Max(_data.nextPicture, file.nextPicture);
            foreach (UiMark theirs in file.items)
            {
                UiMark mine = _data.items.Find(c => c.id == theirs.id);
                if (mine != null)
                {
                    mine.answer = theirs.answer;
                    mine.done = theirs.done;
                }
                else if (theirs.id >= _data.next && _data.pictures.Exists(p => p.id == theirs.picture)) _data.items.Add(theirs);
            }
            _data.next = Mathf.Max(_data.next, file.next);
            return true;
        }

        public void Save()
        {
            TakeAnswers();
            foreach (UiMarkPicture p in _data.pictures)
            {
                int number = 0;
                foreach (UiMark c in On(p.id)) c.number = ++number;
            }
            if (_data.old.Count > OldOnes) _data.old.RemoveRange(0, _data.old.Count - OldOnes);
            Directory.CreateDirectory(Dir);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(FilePath)));
            File.WriteAllText(FilePath + ".tmp", JsonUtility.ToJson(_data, true));
            if (File.Exists(FilePath)) File.Replace(FilePath + ".tmp", FilePath, null);
            else File.Move(FilePath + ".tmp", FilePath);
            _seen = File.GetLastWriteTimeUtc(FilePath);
        }

        /// <summary>Takes a picture of the Game view and keeps it, or returns null and says why. With later the game is not held up: the
        /// picture's file is written a moment after this returns, and is empty until then.</summary>
        public UiMarkPicture TakePicture(out string problem, bool later = false)
        {
            RenderTexture image = null;
            if (!UiMarkCapture.Render(ref image, true, out int scale, out string view, out problem)) return null;
            try
            {
                byte[] file = later ? null : UiMarkFiles.Png(image);
                UiMarkPicture picture = Keep(new UiMarkPicture { width = image.width / scale, height = image.height / scale, scale = scale, view = view }, UiMarkCapture.VisibleObjects(image.width / scale, image.height / scale));
                Save();
                if (later)
                {
                    RenderTexture kept = image;
                    image = null;
                    UiMarkFiles.Write(kept, Dir + picture.file, true, () => UnityEngine.Object.DestroyImmediate(kept));
                }
                else File.WriteAllBytes(Dir + picture.file, file);
                return picture;
            }
            finally { if (image != null) UnityEngine.Object.DestroyImmediate(image); }
        }

        /// <summary>Gives a picture its number and its files, the picture's own still empty. The caller writes that one, and saves.</summary>
        public UiMarkPicture Keep(UiMarkPicture picture, List<UiMarkObject> seen)
        {
            TakeAnswers();
            picture.id = _data.nextPicture++;
            picture.file = PictureName(picture.id);
            picture.scenes = UiMarkCapture.OpenScenes();
            picture.mode = Application.isPlaying ? "Play Mode" : "Edit Mode";
            picture.taken = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            Directory.CreateDirectory(Dir);
            File.WriteAllBytes(Dir + picture.file, Array.Empty<byte>());                     // Read() drops pictures without a file
            File.WriteAllText(ObjectsFile(picture.id), JsonUtility.ToJson(new UiMarkObjects { objects = seen }, true));
            _data.pictures.Add(picture);
            return picture;
        }

        public UiMark Add(UiMarkPicture picture, Rect box, int at = 0)
        {
            TakeAnswers();
            var seen = File.Exists(ObjectsFile(picture.id)) ? JsonUtility.FromJson<UiMarkObjects>(File.ReadAllText(ObjectsFile(picture.id))) : new UiMarkObjects();
            var comment = new UiMark
            {
                id = _data.next++, picture = picture.id, at = at, saved = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                box = new[] { Mathf.Round(box.x), Mathf.Round(box.y), Mathf.Round(box.width), Mathf.Round(box.height) },
                objects = UiMarkCapture.Under(seen.objects, box),
            };
            comment.parts = Names(comment.objects);
            _data.items.Add(comment);
            Save();
            return comment;
        }

        public void Remove(UiMark comment)
        {
            _data.items.Remove(comment);
            Keep(comment);
            Save();
        }

        public void Remove(UiMarkPicture picture)
        {
            UiMarkFiles.Drop(Dir + PictureName(picture.id));
            UiMarkFiles.Drop(Dir + ClipName(picture.id) + "/");
            foreach (UiMark c in On(picture.id).ToList())
            {
                _data.items.Remove(c);
                Keep(c);
            }
            _data.pictures.Remove(picture);
            Save();
            // the names come from a file that people edit: only this picture's own files are deleted, whatever is written there
            foreach (string file in new[] { Dir + PictureName(picture.id), ObjectsFile(picture.id) }) if (File.Exists(file)) File.Delete(file);
            string clip = Dir + ClipName(picture.id);
            if (Directory.Exists(clip)) Directory.Delete(clip, true);
        }

        // What was asked for and answered once is not lost: the report of what repeats reads it.
        private void Keep(UiMark deleted)
        {
            if (!string.IsNullOrWhiteSpace(deleted.answer) && !string.IsNullOrWhiteSpace(deleted.text)) _data.old.Add(deleted);
        }

        public void Hide(UiMark comment, bool hidden)
        {
            comment.hidden = hidden;
            Save();
        }

        /// <summary>Shows only this one of them; again: all of them.</summary>
        public void Solo(UiMark one, List<UiMark> among)
        {
            bool alone = !one.hidden && among.Count > 1 && among.All(c => c == one || c.hidden);
            foreach (UiMark c in among) c.hidden = !alone && c != one;
            Save();
        }

        [AgentCommand("marks")]
        public static string List() => List(Load());

        public static string List(UiMarkStore store)
        {
            var text = new StringBuilder();
            foreach (UiMarkPicture p in store.Pictures)
            {
                text.AppendLine($"picture {p.id}: {store.Dir}{p.file}  {p.width}x{p.height}{(p.scale > 1 ? $" (file {p.scale}x)" : "")}  {p.view}  {p.scenes}  {p.mode}  {p.taken}" +
                    (p.live ? "  live" : "") + (p.objectsLater ? ", objects read later" : "") + (string.IsNullOrEmpty(p.clip) ? "" : $"  clip {store.Dir}{p.clip}/ {p.clipFrom} to {p.clipTo} ms"));
                foreach (UiMark c in store.On(p.id))
                    text.AppendLine($"  {c.number}. {(c.done ? "[done] " : "")}{(c.hidden ? "[hidden] " : "")}{(c.at != 0 ? $"[at {c.at} ms] " : "")}{c.text.Replace("\n", " / ")}  | box {c.BoxText} | {string.Join(" ; ", c.objects.Take(3).Select(o => o.path))}");
            }
            return text.Length == 0 ? "no pictures yet" : text.ToString();
        }

        [AgentCommand("marks.picture")]
        public static string PictureCommand()
        {
            UiMarkPicture p = Load().TakePicture(out string problem);
            return p == null ? "failed: " + problem : $"{Real}{p.file} {p.width}x{p.height} {p.scenes} {p.mode}";
        }
    }
}

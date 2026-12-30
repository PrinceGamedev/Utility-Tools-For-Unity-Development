using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace UtilityTools.Ui
{
    /// <summary>For UiMarks: writes pictures without holding up the game. The graphics card hands the pixels over when it is ready,
    /// another thread packs and writes them. The Editor's update is used only while something is waiting.</summary>
    internal static class UiMarkFiles
    {
        private class Job
        {
            public RenderTexture image;
            public string file;
            public bool png;
            public Action done;
            public NativeArray<byte> data;
            public AsyncGPUReadbackRequest request;
            public double asked;
            public byte[] pixels;
            public Task task;
            public Task room;                  // a large picture: makes the memory for it on another thread, then it is read strip by strip
            public int row, rows;              // the strip that is being read
        }

        private const int AtOnce = 4;

        /// <summary>How much of a large picture is read in one update. The tests make it small.</summary>
        public static int StripBytes { get; set; } = 6 * 1024 * 1024;

        private static readonly List<Job> Jobs = new List<Job>();
        private static readonly List<byte[]> Spare = new List<byte[]>();

        /// <summary>Some files are there now.</summary>
        public static event Action Written;
        public static int Left => Jobs.Count;
        /// <summary>The longest this held up the Editor in one update, in ms, since it was set to 0.</summary>
        public static double Worst { get; set; }

        /// <summary>The image must stay as it is until done is called.</summary>
        public static void Write(RenderTexture image, string file, bool png, Action done)
        {
            if (Jobs.Count == 0)
            {
                EditorApplication.update += Step;
                AssemblyReloadEvents.beforeAssemblyReload += Finish;
                EditorApplication.quitting += Finish;
            }
            Jobs.Add(new Job { image = image, file = file, png = png, done = done });
        }

        /// <summary>Writes all that is left, now.</summary>
        public static void Finish()
        {
            while (Jobs.Count > 0)
            {
                Step(true);
                if (Jobs.Count > 0) Thread.Sleep(1);
            }
        }

        /// <summary>Gives up the files whose path starts like this.</summary>
        public static void Drop(string start)
        {
            foreach (Job job in Jobs.FindAll(j => j.file.StartsWith(start, StringComparison.Ordinal)))
            {
                if (job.data.IsCreated)
                {
                    job.request.WaitForCompletion();
                    job.data.Dispose();
                }
                if (job.rows > 0) job.request.WaitForCompletion();
                if (job.task != null) ((IAsyncResult)job.task).AsyncWaitHandle.WaitOne();
                Jobs.Remove(job);
                job.done?.Invoke();
            }
            if (Jobs.Count == 0) Rest();
        }

        public static byte[] Png(RenderTexture image)
        {
            Texture2D copy = Read(image, TextureFormat.RGB24);
            try { return copy.EncodeToPNG(); }
            finally { Object.DestroyImmediate(copy); }
        }

        private static void Step()
        {
            long start = Stopwatch.GetTimestamp();
            Step(false);
            Worst = Math.Max(Worst, (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency);
        }

        private static void Step(bool wait)
        {
            int busy = 0, large = Jobs.FindAll(j => j.png && (j.task != null || j.room != null)).Count;
            bool written = false, asked = false;
            for (int i = 0; i < Jobs.Count; i++)
            {
                Job job = Jobs[i];
                if (job.task != null)
                {
                    if (!job.task.IsCompleted) { busy++; continue; }
                    if (job.task.IsFaulted) Debug.LogWarning($"UI Marks could not write {job.file}: {job.task.Exception?.InnerException?.Message}");
                    if (!job.png) Spare.Add(job.pixels);
                    Jobs.RemoveAt(i--);
                    written = true;
                    job.done?.Invoke();
                }
                else if (job.room != null)
                {
                    busy++;
                    if (!job.room.IsCompleted) { if (!wait) continue; job.room.Wait(); }
                    do ReadStrip(job, wait);
                    while (wait && job.task == null);
                }
                else if (job.data.IsCreated)
                {
                    busy++;
                    if (!job.request.done)
                    {
                        if (wait || EditorApplication.timeSinceStartup - job.asked > 1.0) job.request.WaitForCompletion();
                        else { job.request.Update(); continue; }
                    }
                    Pack(job);
                }
                else if (busy < AtOnce && (!asked || wait) && !(job.png && large > 0))                                    // one a time: each costs a copy on this thread
                {
                    busy++;
                    if (job.png) large++;                                                      // about 100 MB each: one after the other
                    if (job.png)
                    {
                        int size = job.image.width * job.image.height * 4;
                        job.room = Task.Run(() => { job.pixels = new byte[size]; });
                        continue;
                    }
                    asked = true;
                    job.data = new NativeArray<byte>(job.image.width * job.image.height * 4, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
                    job.request = AsyncGPUReadback.RequestIntoNativeArray(ref job.data, job.image, 0, GraphicsFormat.R8G8B8A8_SRGB);
                    job.asked = EditorApplication.timeSinceStartup;
                }
            }
            if (Jobs.Count == 0) Rest();
            if (written) Written?.Invoke();
        }

        private static void Rest()
        {
            EditorApplication.update -= Step;
            AssemblyReloadEvents.beforeAssemblyReload -= Finish;
            EditorApplication.quitting -= Finish;
            Spare.Clear();
        }

        // One strip an update: reading a picture this large at once stops the game for half a second.
        private static void ReadStrip(Job job, bool wait)
        {
            int w = job.image.width, h = job.image.height;
            if (job.rows > 0)
            {
                if (wait || EditorApplication.timeSinceStartup - job.asked > 1.0) job.request.WaitForCompletion();
                else if (!job.request.done) job.request.Update();
                if (!job.request.done) return;
                if (job.request.hasError)
                {
                    Texture2D copy = Read(job.image, TextureFormat.RGBA32);
                    copy.GetRawTextureData<byte>().CopyTo(job.pixels);
                    Object.DestroyImmediate(copy);
                    job.rows = h - job.row;
                }
                else NativeArray<byte>.Copy(job.request.GetData<byte>(), 0, job.pixels, job.row * w * 4, job.rows * w * 4);
                job.row += job.rows;
                job.rows = 0;
            }
            if (job.row == h) { Save(job); return; }
            job.rows = Mathf.Min(h - job.row, Mathf.Max(1, StripBytes / (w * 4)));
            job.request = AsyncGPUReadback.Request(job.image, 0, 0, w, job.row, job.rows, 0, 1, GraphicsFormat.R8G8B8A8_SRGB);
            job.asked = EditorApplication.timeSinceStartup;
        }

        private static void Pack(Job job)
        {
            int size = job.data.Length, spare = Spare.FindIndex(s => s.Length == size);
            job.pixels = spare < 0 ? new byte[size] : Spare[spare];
            if (spare >= 0) Spare.RemoveAt(spare);
            if (job.request.hasError)
            {
                Texture2D copy = Read(job.image, TextureFormat.RGBA32);
                copy.GetRawTextureData<byte>().CopyTo(job.pixels);
                Object.DestroyImmediate(copy);
            }
            else job.data.CopyTo(job.pixels);
            job.data.Dispose();
            Save(job);
        }

        private static void Save(Job job)
        {
            uint w = (uint)job.image.width, h = (uint)job.image.height;                        // Unity objects can't be used on the other thread
            byte[] pixels = job.pixels;
            string file = job.file;
            bool png = job.png;
            job.task = Task.Run(() =>
            {
                byte[] packed = png ? ImageConversion.EncodeArrayToPNG(WithoutAlpha(pixels), GraphicsFormat.R8G8B8_SRGB, w, h)
                                    : ImageConversion.EncodeArrayToJPG(pixels, GraphicsFormat.R8G8B8A8_SRGB, w, h, 0, 85);
                File.WriteAllBytes(file + ".tmp", packed);
                if (File.Exists(file)) File.Delete(file);
                File.Move(file + ".tmp", file);
            });
        }

        // What the game leaves in the alpha channel would make holes in a PNG.
        private static byte[] WithoutAlpha(byte[] rgba)
        {
            var rgb = new byte[rgba.Length / 4 * 3];
            for (int from = 0, to = 0; from < rgba.Length; from += 4, to += 3)
            {
                rgb[to] = rgba[from];
                rgb[to + 1] = rgba[from + 1];
                rgb[to + 2] = rgba[from + 2];
            }
            return rgb;
        }

        private static Texture2D Read(RenderTexture image, TextureFormat format)
        {
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = image;
            var copy = new Texture2D(image.width, image.height, format, false);
            copy.ReadPixels(new Rect(0, 0, image.width, image.height), 0, 0);
            copy.Apply();
            RenderTexture.active = before;
            return copy;
        }
    }
}

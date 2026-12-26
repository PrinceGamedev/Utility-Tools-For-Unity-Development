#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace UtilityTools.AIConsole
{
    /// <summary>
    /// <c>trace/</c>: one text file per Unity session, with every request and what Unity did. Written as things happen, so a
    /// crash loses nothing that was finished. Never needs an agent.
    /// </summary>
    internal static class TraceFile
    {
        internal const string Folder = "trace";
        private const string PathKey = "UtilityTools.AIConsole.TraceFile";
        private const int KeptSessions = 100;
        private static readonly object s_WriteLock = new object();
        private static bool s_Warned;
        private static volatile string s_Path; // for the watchdog thread, which can't ask Unity

        internal static string CurrentPath
        {
            get
            {
                string path = SessionState.GetString(PathKey, "");
                return path.Length > 0 && File.Exists(path) ? path : null;
            }
        }

        private static bool Active => AIBridge.Enabled && !Application.isBatchMode;

        internal static void Unity(Span span)
        {
            if (Active) Append(TraceText.Unity(span) + UnityLogLines());
        }

        /// <summary>While a dialog blocks the main thread only the watchdog can write; Unity may be closed before the dialog is answered.</summary>
        internal static void FromWatchdog(Span span)
        {
            string path = s_Path;
            if (path == null) return;
            try
            {
                lock (s_WriteLock) File.AppendAllText(path, TraceText.Unity(span), new UTF8Encoding(false));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // The main thread writes the dialog again when it has closed.
            }
        }

        /// <summary>Written before anything runs: a request that takes Unity down with it is still in the file.</summary>
        internal static void PickedUp(string detail, long now)
        {
            if (Active) Append(TraceText.Unity(new Span("picked-up", now, now, detail)));
        }

        internal static void Request(RequestTrace trace)
        {
            if (Active) Append(UnityLogLines() + TraceText.Request(trace));
        }

        private static string UnityLogLines() =>
            string.Concat(UnityActivity.ReadUnityLog().Select(line => TraceText.UnityLog(line, DateTime.UtcNow.Ticks)));

        private static void Append(string text)
        {
            try
            {
                s_Path = CurrentPath ?? Begin();
                lock (s_WriteLock) File.AppendAllText(s_Path, text, new UTF8Encoding(false));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                if (s_Warned) return;
                s_Warned = true;
                Debug.LogWarning("[UtilityTools] AI Console trace: " + e.Message);
            }
        }

        private static string Begin()
        {
            string folder = Path.Combine(AIBridge.FullFolder, Folder);
            Directory.CreateDirectory(folder);
            var started = System.Diagnostics.Process.GetCurrentProcess().StartTime;
            string path = Path.Combine(folder, started.ToString("yyyy-MM-dd_HH-mm-ss") + ".txt");
            if (!File.Exists(path))
                File.WriteAllText(path, TraceText.Header(Application.productName, Application.unityVersion, UtilityToolsInfo.Features.AIConsole,
                    $"{SystemInfo.processorType}, {SystemInfo.processorCount} threads, {SystemInfo.systemMemorySize / 1024} GB RAM, {SystemInfo.operatingSystem}",
                    started.ToUniversalTime()), new UTF8Encoding(false));
            SessionState.SetString(PathKey, path);
            foreach (string old in Directory.GetFiles(folder, "????-??-??_??-??-??.txt").OrderByDescending(f => f, StringComparer.Ordinal).Skip(KeptSessions))
                File.Delete(old);
            return path;
        }
    }
}
#endif

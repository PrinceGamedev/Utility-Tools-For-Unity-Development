#if UNITY_EDITOR
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace UtilityTools.AIConsole
{
    /// <summary>
    /// The parts of the multi-agent design that connect keys to the rest of the Editor
    /// (Documentation~/design/agent-resource-keys.md, T2, T7, T8, T9, T4 layer 3):
    /// <list type="bullet">
    /// <item>notes for an agent, delivered with the result of its next command;</item>
    /// <item>compile errors named by the agent holding the broken file;</item>
    /// <item>the user's unsaved scene or prefab counts as the user's key;</item>
    /// <item>holders of a scene hear when a prefab used in it changes;</item>
    /// <item>a held file changed outside Unity (another program, git) is noticed at once.</item>
    /// </list>
    /// </summary>
    [InitializeOnLoad]
    internal static class KeyCoordination
    {
        // ---------- Notes for agents ----------

        private static readonly Dictionary<string, List<string>> s_Inbox = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        internal static void Tell(string agent, string note)
        {
            if (string.IsNullOrEmpty(agent) || agent == KeyEnforcement.User) return;
            if (!s_Inbox.TryGetValue(agent, out var notes)) s_Inbox[agent] = notes = new List<string>();
            if (!notes.Contains(note)) notes.Add(note);
        }

        /// <summary>Called when the agent's batch starts: its notes go into the result of its first command.</summary>
        internal static void Deliver(string agent)
        {
            if (agent == null || !s_Inbox.TryGetValue(agent, out var notes) || notes.Count == 0) return;
            foreach (var note in notes) AICommands.NoteSaveInfo("note: " + note);
            notes.Clear();
        }

        // ---------- Compile errors, by key holder (T7) ----------

        /// <summary>
        /// " — errors in Grid.cs (held by B)", or " — errors in your Grid.cs", from the files of the compile errors.
        /// Pure: <paramref name="holderOf"/> gives the holder of a project-relative path or null.
        /// </summary>
        internal static string WhoseErrors(IEnumerable<string> errorFiles, string agent, Func<string, string> holderOf)
        {
            var parts = new List<string>();
            foreach (var file in errorFiles.Where(f => !string.IsNullOrEmpty(f)).Select(ProjectPath).Distinct(StringComparer.OrdinalIgnoreCase).Take(5))
            {
                string holder = holderOf(file);
                string name = Path.GetFileName(file);
                parts.Add(holder == null ? name : holder == agent ? "your " + name : $"{name} (held by {holder})");
            }

            if (parts.Count == 0) return "";
            bool allOthers = errorFiles.Select(ProjectPath).All(f => { string h = holderOf(f); return h != null && h != agent; });
            return " — errors in " + string.Join(", ", parts) + (allOthers ? "; none in files you hold" : "");
        }

        internal static string ProjectPath(string file)
        {
            if (string.IsNullOrEmpty(file)) return file;
            string f = file.Replace('\\', '/');
            string root = Path.GetFullPath(".").Replace('\\', '/').TrimEnd('/') + "/";
            return f.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? f.Substring(root.Length) : f;
        }

        internal static string CompileErrorOwners(string agent)
        {
            var files = ConsoleStore.CompileIssues.Where(e => e.kind == EntryKind.CompileError).Select(e => e.file).ToList();
            return WhoseErrors(files, agent, ResourceKeyService.HolderOf);
        }

        // ---------- The user's unsaved work (T8) ----------

        /// <summary>The first wanted resource that overlaps a file the user has unsaved changes in, or null. Pure.</summary>
        internal static string UserBusyWith(IEnumerable<string> unsavedFiles, IEnumerable<string> wanted)
        {
            foreach (var w in wanted)
            {
                string r = ResourceKeys.Normalize(w);
                if (r == null) continue;
                foreach (var f in unsavedFiles)
                    if (!string.IsNullOrEmpty(f) && ResourceKeys.Overlaps(r, f)) return f;
            }

            return null;
        }

        /// <summary>Scenes and the open prefab with unsaved changes in the Editor.</summary>
        internal static List<string> UnsavedInEditor()
        {
            var result = new List<string>();
            for (int i = 0; i < EditorSceneManager.sceneCount; i++)
            {
                var scene = EditorSceneManager.GetSceneAt(i);
                if (scene.isDirty && !string.IsNullOrEmpty(scene.path)) result.Add(scene.path);
            }

            var stage = UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && stage.scene.isDirty && !string.IsNullOrEmpty(stage.assetPath)) result.Add(stage.assetPath);
            return result;
        }

        // ---------- Prefabs used in held scenes (T2) ----------

        private static readonly Dictionary<string, HashSet<string>> s_SceneDeps = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Scenes held by agents other than <paramref name="saver"/> that use <paramref name="prefab"/>.</summary>
        internal static List<(string scene, string holder)> ScenesUsing(string prefab, string saver)
        {
            var result = new List<(string, string)>();
            foreach (var h in ResourceKeyService.State.held)
            {
                if (h.agent == saver) continue;
                string file = KeyEnforcement.FileOf(h.resource);
                if (!file.EndsWith(".unity", StringComparison.OrdinalIgnoreCase)) continue;
                if (!s_SceneDeps.TryGetValue(file, out var deps))
                    s_SceneDeps[file] = deps = new HashSet<string>(AssetDatabase.GetDependencies(file, true), StringComparer.OrdinalIgnoreCase);
                if (deps.Contains(prefab) && !result.Any(x => x.Item1 == file && x.Item2 == h.agent)) result.Add((file, h.agent));
            }

            return result;
        }

        internal static void SceneSaved(string scene) => s_SceneDeps.Remove(scene);

        // ---------- Files changed outside Unity (T4 layer 3, T9) ----------

        private static FileSystemWatcher s_Watcher;
        private static readonly ConcurrentQueue<string> s_Touched = new ConcurrentQueue<string>();
        private static readonly Dictionary<string, DateTime> s_Expected = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

        static KeyCoordination()
        {
            if (UnityEngine.Application.isBatchMode) return;
            EditorApplication.update += Update;
            AssemblyReloadEvents.beforeAssemblyReload += () => s_Watcher?.Dispose();
            EditorApplication.quitting += () => s_Watcher?.Dispose();
        }

        /// <summary>Unity itself is about to write this file (an allowed save, a merge, an undo): not a change from outside.</summary>
        internal static void ExpectWrite(string assetPath)
        {
            string r = ResourceKeys.Normalize(assetPath);
            if (r != null) s_Expected[r] = DateTime.UtcNow.AddSeconds(10);
        }

        private static double s_NextCheck;

        private static void Update()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now < s_NextCheck) return;
            s_NextCheck = now + 0.5;

            bool keysHeld = ResourceKeyService.State.held.Count > 0;
            if (keysHeld && s_Watcher == null) StartWatching();
            if (!keysHeld && s_Watcher != null) { s_Watcher.Dispose(); s_Watcher = null; }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            while (s_Touched.TryDequeue(out string path))
            {
                if (!seen.Add(path)) continue;
                if (s_Expected.TryGetValue(path, out var until) && DateTime.UtcNow < until) continue;
                var holders = ResourceKeyService.State.held.Where(h => ResourceKeys.Overlaps(h.resource, path)).Select(h => h.agent).Distinct().ToList();
                if (holders.Count == 0) continue;
                ConsoleCapture.AddMarker($"◆ Keys: {path} was changed outside Unity (another program or git) while held by {string.Join(", ", holders)}");
                foreach (var holder in holders)
                    Tell(holder, $"{path} was changed outside Unity (another program or git); `changes {Quote(path)}` shows what, before you save it again");
            }
        }

        private static void StartWatching()
        {
            try
            {
                string assets = Path.GetFullPath("Assets");
                s_Watcher = new FileSystemWatcher(assets)
                {
                    IncludeSubdirectories = true,
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size
                };
                FileSystemEventHandler on = (sender, e) =>
                {
                    // Only files Unity saves itself (scenes, prefabs, assets): scripts and text are edited directly, by design.
                    if (!UnitySaved(e.FullPath)) return;
                    string full = e.FullPath.Replace('\\', '/');
                    string root = assets.Replace('\\', '/');
                    if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return;
                    s_Touched.Enqueue("Assets" + full.Substring(root.Length));
                };
                s_Watcher.Changed += on;
                s_Watcher.Created += on;
                s_Watcher.Renamed += (sender, e) => on(sender, e);
                s_Watcher.EnableRaisingEvents = true;
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning("[UtilityTools] AI Console could not watch Assets for changes from outside Unity: " + e.Message);
                s_Watcher = null;
            }
        }

        internal static bool UnitySaved(string path) =>
            path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) ||
            path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase) ||
            path.EndsWith(".controller", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".anim", StringComparison.OrdinalIgnoreCase);

        private static string Quote(string s) => s.IndexOf(' ') >= 0 ? "\"" + s + "\"" : s;
    }
}
#endif

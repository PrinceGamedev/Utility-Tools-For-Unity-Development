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
    internal enum SaveVerdict { Allow, AllowCheckParts, Refuse }

    /// <summary>
    /// Step 2 of the multi-agent design: Unity refuses saves that would change what another agent holds, and an
    /// agent must look at what changed before it saves over someone else's change. Decisions are pure
    /// (<see cref="Decide"/>); the hooks below apply them. Experiments E1 and E4 in
    /// Documentation~/design/agent-resource-keys.md showed these hooks catch every route a save can take.
    /// </summary>
    internal static class KeyEnforcement
    {
        internal const string User = "user";

        /// <summary>Who is saving right now: the agent whose batch runs, otherwise the user.</summary>
        internal static string Actor => AICommands.CurrentAgent ?? User;

        // ---------- The decision (pure) ----------

        /// <summary>
        /// May <paramref name="actor"/> save <paramref name="assetPath"/>?
        /// <list type="bullet">
        /// <item>Refused when another agent holds the whole file, a folder around it, or (while the actor holds no
        /// part of it) any part of it.</item>
        /// <item>Allowed with a part check when the actor holds a part and others hold other parts: the save is undone
        /// afterwards if it changed anything inside someone else's part.</item>
        /// <item>Refused when the actor holds the whole file and it changed since the actor last looked
        /// (<paramref name="seenHash"/> ≠ <paramref name="currentHash"/>).</item>
        /// </list>
        /// </summary>
        internal static SaveVerdict Decide(KeyState state, string actor, string assetPath, string currentHash, string seenHash,
                                           DateTime nowUtc, out string reason)
        {
            reason = null;
            string file = ResourceKeys.Normalize(assetPath);
            if (file == null || state == null) return SaveVerdict.Allow;

            var live = state.held.Where(h => h.expiresTicks > nowUtc.Ticks && ResourceKeys.Overlaps(h.resource, file)).ToList();
            var others = live.Where(h => h.agent != actor).ToList();
            var mine = live.Where(h => h.agent == actor).ToList();

            var whole = others.FirstOrDefault(h => !IsPart(h.resource));
            if (whole != null)
            {
                reason = $"{file} is held by {whole.agent}{Task(whole)} until {Clock(whole)}";
                return SaveVerdict.Refuse;
            }

            if (others.Count > 0)
            {
                if (!mine.Any(h => IsPart(h.resource) || ResourceKeys.Contains(h.resource, file)))
                {
                    var o = others[0];
                    reason = $"part {PartOf(o.resource)} of {file} is held by {o.agent}{Task(o)}; claim your own part ({file}#Path) to work beside it";
                    return SaveVerdict.Refuse;
                }

                return SaveVerdict.AllowCheckParts;
            }

            bool holdsWhole = mine.Any(h => !IsPart(h.resource));
            if (holdsWhole && seenHash != null && currentHash != null && seenHash != currentHash)
            {
                reason = $"{file} changed since you last looked; run `changes {Quote(file)}` to see what changed, then save again";
                return SaveVerdict.Refuse;
            }

            return SaveVerdict.Allow;
        }

        /// <summary>Changes from a save that fall inside parts held by others (they are undone).</summary>
        internal static List<AssetChange> IntoOthersParts(IReadOnlyList<AssetChange> changes, string assetPath,
                                                          IReadOnlyList<string> otherParts, IReadOnlyList<string> myParts)
        {
            bool prefab = assetPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase);
            return changes.Where(c =>
            {
                if (c.Kind == "unity") return false; // Unity's own field upgrades belong to nobody
                string path = prefab ? StripRoot(c.Path) : c.Path;
                bool inMine = myParts.Any(p => Inside(path, p));
                return !inMine && otherParts.Any(p => Inside(path, p));
            }).ToList();
        }

        private static bool Inside(string path, string part) =>
            string.Equals(path, part, StringComparison.OrdinalIgnoreCase) || path.StartsWith(part + "/", StringComparison.OrdinalIgnoreCase);

        private static string StripRoot(string path)
        {
            int slash = path.IndexOf('/');
            return slash < 0 ? "" : path.Substring(slash + 1);
        }

        internal static bool IsPart(string resource) => resource.IndexOf('#') > 0;
        internal static string PartOf(string resource) => IsPart(resource) ? resource.Substring(resource.IndexOf('#') + 1) : "";
        internal static string FileOf(string resource) => IsPart(resource) ? resource.Substring(0, resource.IndexOf('#')) : resource;

        private static string Task(KeyHold h) => string.IsNullOrEmpty(h.why) ? "" : $" ({h.why})";
        private static string Clock(KeyHold h) => new DateTime(h.expiresTicks, DateTimeKind.Utc).ToString("HH:mm:ss") + " UTC";
        private static string Quote(string s) => s.IndexOf(' ') >= 0 ? "\"" + s + "\"" : s;

        // ---------- Content revisions ----------

        /// <summary>The file's content hash, ignoring line endings (git may turn LF into CRLF without changing anything).</summary>
        internal static string HashOf(string text)
        {
            // FNV-1a over the characters, skipping '\r': one pass, no copies (a 5 MB prefab in a few ms, also on Mono).
            ulong hash = 14695981039346656037UL;
            foreach (char c in text)
            {
                if (c == '\r') continue;
                hash = (hash ^ c) * 1099511628211UL;
            }

            return hash.ToString("x16");
        }

        internal static bool TryReadAsset(string assetPath, out string text)
        {
            text = null;
            try
            {
                string full = Path.GetFullPath(assetPath);
                if (!File.Exists(full)) return false;
                text = File.ReadAllText(full);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        // ---------- What the hooks do ----------

        private sealed class PendingPartCheck
        {
            public string Actor;
            public string Before;
            public List<string> MyParts;
            public List<string> OtherParts;
            public Dictionary<string, string> OtherHolders;
            public string MergeProblem;
        }

        private static readonly Dictionary<string, (string saver, string before)> s_PrefabBefore =
            new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, PendingPartCheck> s_PartChecks = new Dictionary<string, PendingPartCheck>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, string> s_SavedByAgents = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); // file → agent
        private static bool s_Restoring;

        internal static string[] FilterSaves(string[] paths)
        {
            var state = ResourceKeyService.State;
            if (state.held.Count == 0 || s_Restoring) return paths;
            string actor = Actor;
            var now = DateTime.UtcNow;
            var allowed = new List<string>(paths.Length);
            foreach (var path in paths)
            {
                string file = ResourceKeys.Normalize(path);
                string current = null, seen = null, before = null;
                if (file != null && state.held.Any(h => ResourceKeys.Overlaps(h.resource, file)) && TryReadAsset(path, out before))
                {
                    // The "changed since you looked" check needs the hash only when the saver holds the whole file.
                    seen = KeyRevisions.SeenHash(actor, file);
                    bool holdsWhole = state.held.Any(h => h.agent == actor && !IsPart(h.resource) && ResourceKeys.Overlaps(h.resource, file));
                    if (seen != null && holdsWhole) current = HashOf(before);
                }

                var verdict = Decide(state, actor, path, current, seen, now, out string reason);
                if (verdict == SaveVerdict.Refuse)
                {
                    Refused(actor, path, reason);
                    continue;
                }

                if (verdict == SaveVerdict.AllowCheckParts && before != null)
                {
                    var live = state.held.Where(h => h.expiresTicks > now.Ticks && ResourceKeys.Overlaps(h.resource, file)).ToList();
                    s_PartChecks[file] = new PendingPartCheck
                    {
                        Actor = actor,
                        Before = before,
                        MyParts = live.Where(h => h.agent == actor && IsPart(h.resource)).Select(h => PartOf(h.resource)).ToList(),
                        OtherParts = live.Where(h => h.agent != actor).Select(h => PartOf(h.resource)).ToList(),
                        OtherHolders = live.Where(h => h.agent != actor).GroupBy(h => PartOf(h.resource)).ToDictionary(g => g.Key, g => g.First().agent)
                    };
                }

                if (file != null && actor != User) s_SavedByAgents[file] = actor;
                if (file != null && file.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) && KeyCoordination.ScenesUsing(file, actor).Count > 0 &&
                    (before != null || TryReadAsset(path, out before)))
                    s_PrefabBefore[file] = (actor, before); // to tell the scenes' holders what changed
                KeyCoordination.ExpectWrite(path);
                allowed.Add(path);
            }

            return allowed.ToArray();
        }

        internal static bool IsOpenForEdit(string assetPath, out string message)
        {
            message = "";
            var state = ResourceKeyService.State;
            if (state.held.Count == 0) return true;
            var verdict = Decide(state, Actor, assetPath, null, null, DateTime.UtcNow, out string reason);
            if (verdict != SaveVerdict.Refuse) return true;
            message = reason;
            return false;
        }

        /// <summary>After a save landed: undo it if it reached into someone else's part; remember what the saver saw.</summary>
        internal static void AfterImport(string[] importedAssets)
        {
            if (s_Restoring) return;
            foreach (var path in importedAssets)
            {
                string file = ResourceKeys.Normalize(path);
                if (file == null) continue;
                if (file.EndsWith(".unity", StringComparison.OrdinalIgnoreCase)) KeyCoordination.SceneSaved(file);
                TellScenesAboutPrefab(path, file);

                if (s_PartChecks.TryGetValue(file, out var check))
                {
                    s_PartChecks.Remove(file);
                    if (TryReadAsset(path, out string after))
                    {
                        var hits = IntoOthersParts(AssetDiff.Diff(check.Before, after), path, check.OtherParts, check.MyParts);
                        if (hits.Count > 0 && TryMergeOldCopy(path, file, check, after)) continue;
                        if (hits.Count > 0)
                        {
                            Restore(path, check.Before);
                            var first = hits[0];
                            string part = check.OtherParts.FirstOrDefault(p => Inside(path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) ? StripRoot(first.Path) : first.Path, p)) ?? "";
                            check.OtherHolders.TryGetValue(part, out string holder);
                            string verb = first.Kind.StartsWith("component", StringComparison.Ordinal) || first.Kind == "override" ? "changed" : first.Kind;
                            Refused(check.Actor, path,
                                $"was undone because it also {verb} {first.Path}, inside {part} held by {holder ?? "another agent"}" +
                                (check.MergeProblem != null ? $", and it could not be merged ({check.MergeProblem}). " : ". ") +
                                "Change only your part, loading and saving in one command: a copy kept open between commands overwrites others' work", undone: true);
                            continue;
                        }
                    }
                }

                if (s_SavedByAgents.TryGetValue(file, out string saver) && TryReadAsset(path, out string saved))
                {
                    s_SavedByAgents.Remove(file);
                    KeyRevisions.MarkSeen(saver, file, saved); // the agent's own save is what it has seen
                }
            }
        }

        /// <summary>
        /// The save came from an old copy and would undo others' work in their parts. Instead of undoing it, keep both:
        /// the saver's changes in its part and the others' changes in theirs (<see cref="AssetDiff.TryMerge"/>).
        /// </summary>
        private static bool TryMergeOldCopy(string path, string file, PendingPartCheck check, string after)
        {
            string seen = KeyRevisions.SeenText(check.Actor, file);
            if (seen == null) return false;
            bool prefab = path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase);
            bool OthersOwn(string objectPath)
            {
                string p = prefab ? StripRoot(objectPath) : objectPath;
                return !check.MyParts.Any(m => Inside(p, m)) && check.OtherParts.Any(o => Inside(p, o));
            }

            if (!AssetDiff.TryMerge(seen, check.Before, after, OthersOwn, out string merged, out string problem))
            {
                check.MergeProblem = problem;
                return false;
            }

            Restore(path, merged);
            KeyRevisions.MarkSeen(check.Actor, file, merged);
            s_SavedByAgents.Remove(file);
            var owners = check.OtherHolders.Select(kv => kv.Value + " (" + kv.Key + ")").Distinct();
            string note = $"merged: your save came from an old copy, so it was combined with the changes {string.Join(", ", owners)} saved meanwhile; both are kept";
            ConsoleCapture.AddMarker("◆ Keys: " + check.Actor + "'s save of " + path + " " + note);
            AICommands.NoteSaveInfo(note);
            return true;
        }

        /// <summary>A prefab used in scenes other agents hold was saved: they hear what changed (T2).</summary>
        private static void TellScenesAboutPrefab(string path, string file)
        {
            if (!s_PrefabBefore.TryGetValue(file, out var saved)) return;
            s_PrefabBefore.Remove(file);
            if (!TryReadAsset(path, out string after)) return;
            var changes = AssetDiff.Diff(saved.before, after);
            if (changes.Count == 0) return;
            string summary = AssetDiff.Format(changes, 8).Replace("\n", " ");
            foreach (var (scene, holder) in KeyCoordination.ScenesUsing(file, saved.saver))
                KeyCoordination.Tell(holder, $"prefab {file}, used in your {scene}, was changed by {saved.saver}: {summary}");
        }

        private static void Restore(string assetPath, string content)
        {
            KeyCoordination.ExpectWrite(assetPath);
            s_Restoring = true;
            try
            {
                File.WriteAllText(Path.GetFullPath(assetPath), content);
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            }
            finally
            {
                s_Restoring = false;
            }
        }

        private static void Refused(string actor, string path, string reason, bool undone = false)
        {
            string text = actor == User ? $"Not saved: {reason}." : undone ? $"the save of {path} {reason}" : $"save of {path} refused: {reason}";
            ConsoleCapture.AddMarker("◆ Keys: " + (actor == User ? "your save" : actor + "'s save") + " of " + path + " refused — " + reason);
            if (actor == User)
            {
                Debug.LogWarning("[AI Console] " + text);
                if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.ShowNotification(new GUIContent(text), 6);
            }
            else
            {
                AICommands.NoteRefusedSave(text);
            }
        }
    }

    /// <summary>
    /// What each agent last saw of each file it holds, and a copy of it, so `changes` can say what changed since and a
    /// save over someone else's unseen change is refused. Kept in Library (rebuilt from the keys when missing).
    /// </summary>
    internal static class KeyRevisions
    {
        [Serializable]
        private sealed class Entry
        {
            public string agent;
            public string file;
            public string hash;
        }

        [Serializable]
        private sealed class Store
        {
            public List<Entry> seen = new List<Entry>();
        }

        private static Store s_Store;
        private static string Dir => Path.GetFullPath("Library/UtilityTools/KeySnapshots");
        private static string StorePath => Path.Combine(Dir, "seen.json");

        private static Store Data
        {
            get
            {
                if (s_Store != null) return s_Store;
                try { s_Store = File.Exists(StorePath) ? JsonUtility.FromJson<Store>(File.ReadAllText(StorePath)) : null; }
                catch (Exception) { s_Store = null; }
                return s_Store ?? (s_Store = new Store());
            }
        }

        /// <summary>The copy of <paramref name="file"/> that <paramref name="agent"/> last saw, or null.</summary>
        internal static string SeenText(string agent, string file)
        {
            if (SeenHash(agent, file) == null) return null;
            string path = SnapshotPath(agent, file);
            try { return File.Exists(path) ? File.ReadAllText(path) : null; }
            catch (Exception) { return null; }
        }

        internal static string SeenHash(string agent, string file) =>
            Data.seen.FirstOrDefault(e => e.agent == agent && string.Equals(e.file, file, StringComparison.OrdinalIgnoreCase))?.hash;

        internal static void MarkSeen(string agent, string file, string content)
        {
            if (agent == KeyEnforcement.User) return;
            Data.seen.RemoveAll(e => e.agent == agent && string.Equals(e.file, file, StringComparison.OrdinalIgnoreCase));
            Data.seen.Add(new Entry { agent = agent, file = file, hash = KeyEnforcement.HashOf(content) });
            try
            {
                Directory.CreateDirectory(Dir);
                File.WriteAllText(SnapshotPath(agent, file), content);
                File.WriteAllText(StorePath, JsonUtility.ToJson(Data));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[UtilityTools] AI Console could not keep a snapshot of " + file + ": " + e.Message);
            }
        }

        /// <summary>Gives every held file a "seen" copy (taken when the key was given) and forgets files no longer held.</summary>
        internal static void Sync(KeyState state)
        {
            var held = state.held.Where(h => !h.resource.StartsWith("@", StringComparison.Ordinal) && !h.resource.EndsWith("/", StringComparison.Ordinal))
                .Select(h => (h.agent, file: KeyEnforcement.FileOf(h.resource))).Distinct().ToList();
            bool changed = false;
            foreach (var (agent, file) in held)
            {
                if (SeenHash(agent, file) != null || !KeyEnforcement.TryReadAsset(file, out string content)) continue;
                MarkSeen(agent, file, content);
            }

            foreach (var e in Data.seen.ToList())
            {
                if (held.Any(h => h.agent == e.agent && string.Equals(h.file, e.file, StringComparison.OrdinalIgnoreCase))) continue;
                Data.seen.Remove(e);
                try { File.Delete(SnapshotPath(e.agent, e.file)); } catch (Exception) { }
                changed = true;
            }

            if (changed)
                try { File.WriteAllText(StorePath, JsonUtility.ToJson(Data)); } catch (Exception) { }
        }

        /// <summary>What changed in <paramref name="file"/> since <paramref name="agent"/> last looked; marks it as seen.</summary>
        internal static string Changes(string agent, string file)
        {
            string snapshot = SnapshotPath(agent, file);
            if (!KeyEnforcement.TryReadAsset(file, out string now)) return "no such file: " + file;
            if (SeenHash(agent, file) == null || !File.Exists(snapshot))
            {
                MarkSeen(agent, file, now);
                return "nothing to compare with (you had no key on it); from now on `changes` shows what changes";
            }

            string before = File.ReadAllText(snapshot);
            string result = KeyEnforcement.HashOf(before) == KeyEnforcement.HashOf(now)
                ? "no changes since you last looked"
                : AssetDiff.Format(AssetDiff.Diff(before, now));
            MarkSeen(agent, file, now);
            return result;
        }

        private static string SnapshotPath(string agent, string file)
        {
            var safe = new StringBuilder();
            foreach (char c in agent + "_" + file) safe.Append(char.IsLetterOrDigit(c) || c == '.' || c == '-' ? c : '_');
            return Path.Combine(Dir, safe + ".snap");
        }
    }

    /// <summary>Unity's side: refuses saves and edits of what another agent holds.</summary>
    internal sealed class KeyGuard : AssetModificationProcessor
    {
        private static string[] OnWillSaveAssets(string[] paths)
        {
            var allowed = KeyEnforcement.FilterSaves(paths);
            AgentBoardService.SavedBy(AICommands.CurrentAgent, allowed); // the board shows what each agent saved
            return allowed;
        }

        private static bool IsOpenForEdit(string assetPath, out string message) => KeyEnforcement.IsOpenForEdit(assetPath, out message);
    }

    internal sealed class KeyGuardPostprocessor : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
        {
            if (importedAssets.Length == 0) return;
            UnityActivity.Imported(importedAssets);
            KeyEnforcement.AfterImport(importedAssets);
        }
    }

    internal sealed class ChangesVerb : IInstantVerb
    {
        public string Name => "changes";
        public string Usage => "changes <file> — what changed in a scene or prefab since you last looked";
        public bool ReadOnly => true;

        public AgentVerbResult Start(AgentVerbCall call)
        {
            ResourceKeys.ParseArgs(call.Arg, out var resources, out _, out _);
            if (resources.Count == 0) return AgentVerbResult.Failure("usage: " + Usage);
            string file = ResourceKeys.Normalize(KeyEnforcement.FileOf(resources[0]));
            if (file == null) return AgentVerbResult.Failure("not an asset path: " + resources[0]);
            return AgentVerbResult.Success(KeyRevisions.Changes(call.Agent, file));
        }

        public AgentVerbResult Check(AgentVerbCall call) => AgentVerbResult.Failure("interrupted");
    }
}
#endif

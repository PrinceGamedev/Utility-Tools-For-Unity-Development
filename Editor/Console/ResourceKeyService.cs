#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace UtilityTools.AIConsole
{
    /// <summary>
    /// The Editor side of <see cref="ResourceKeys"/>: keeps the state in <c>keys.json</c> in the AI folder (so agents can
    /// read it and it survives domain reloads and restarts), runs out keys on time, and renews an agent's keys
    /// whenever it sends a command. Main thread only.
    /// </summary>
    [InitializeOnLoad]
    internal static class ResourceKeyService
    {
        internal const string FileName = "keys.json";
        private const double TickSeconds = 1;

        private static KeyState s_State;
        private static double s_NextTick;

        static ResourceKeyService()
        {
            EditorApplication.update += Update;
        }

        internal static KeyState State => s_State ?? (s_State = Load(AIBridge.FullFolder, out _));

        internal static string StatusField => ResourceKeys.StatusField(State);

        internal static string HolderOf(string resource) => ResourceKeys.HolderOf(State, resource, DateTime.UtcNow);

        internal static ClaimOutcome Claim(string agent, string arg, out string text)
        {
            ResourceKeys.ParseArgs(arg, out var resources, out int minutes, out string why);
            string unsaved = KeyCoordination.UserBusyWith(KeyCoordination.UnsavedInEditor(), resources);
            if (unsaved != null)
            {
                // The user's unsaved work counts as the user's key: an agent must not change it underneath them.
                text = $"refused: the user has unsaved changes in {unsaved} — ask them to save or discard them (`ask Save {unsaved}`), then claim again";
                return ClaimOutcome.Refused;
            }

            var outcome = ResourceKeys.Claim(State, agent, resources, minutes, why, DateTime.UtcNow, out text);
            // A key counts as given only once it is on disk: a power cut must not hand it to two agents.
            Save(outcome == ClaimOutcome.Granted ? "◆ Keys: " + agent + " — " + text : null);
            return outcome;
        }

        internal static string Release(string agent, string arg)
        {
            ResourceKeys.ParseArgs(arg, out var resources, out _, out _);
            string text = ResourceKeys.Release(State, agent, resources, DateTime.UtcNow);
            Save("◆ Keys: " + agent + " — " + text);
            return text;
        }

        internal static string Describe(string agent) => ResourceKeys.Describe(State, agent, DateTime.UtcNow);

        /// <summary>Called for every batch an agent sends: its keys last longer and it stays in the line.</summary>
        internal static void Renew(string agent)
        {
            var state = State;
            if (state.held.Count == 0 && state.waiting.Count == 0) return;
            ResourceKeys.Renew(state, agent, DateTime.UtcNow);
            Save(null);
        }

        private static void Update()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now < s_NextTick) return;
            s_NextTick = now + TickSeconds;
            if (!AIBridge.Enabled) return;

            var state = State;
            if (state.held.Count == 0 && state.waiting.Count == 0) return;
            var events = ResourceKeys.Tick(state, DateTime.UtcNow);
            if (events.Count > 0) Save("◆ Keys: " + string.Join("; ", events));
        }

        private static void Save(string marker)
        {
            try
            {
                AIBridge.WriteAtomic(Path.Combine(AIBridge.FullFolder, FileName), JsonUtility.ToJson(State, true), durable: true);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[UtilityTools] AI Console could not save " + FileName + ": " + e.Message);
            }

            try { KeyRevisions.Sync(State); } // a new holder's "seen" copy is taken when it gets the key
            catch (Exception e) { Debug.LogWarning("[UtilityTools] AI Console could not keep key snapshots: " + e.Message); }
            if (!string.IsNullOrEmpty(marker)) ConsoleCapture.AddMarker(marker);
            AgentBoardService.MarkDirty(); // the board shows keys too
            AIBridge.Flush(true); // status.txt shows keys=…
        }

        /// <summary>
        /// Reads keys.json. A file that is missing gives no keys; one that can't be read (zero bytes after a power cut,
        /// broken JSON) is moved aside and also gives no keys — never a guess at who held what.
        /// </summary>
        internal static KeyState Load(string folder, out string problem)
        {
            problem = null;
            string path = Path.Combine(folder, FileName);
            if (!File.Exists(path)) return new KeyState();

            string text;
            try
            {
                text = File.ReadAllText(path);
            }
            catch (Exception e)
            {
                problem = "could not read " + FileName + ": " + e.Message;
                return new KeyState();
            }

            var state = Parse(text, out problem);
            if (problem == null) return state;

            string aside = Path.Combine(folder, "keys.unreadable-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".json");
            try { File.Move(path, aside); }
            catch (Exception) { /* keep going with no keys */ }
            Debug.LogWarning($"[UtilityTools] AI Console: {FileName} was unreadable ({problem}); it was moved to {Path.GetFileName(aside)} and all keys are free.");
            ConsoleCapture.AddMarker("◆ Keys: " + FileName + " was unreadable (" + problem + ") — all keys are free");
            return new KeyState();
        }

        /// <summary>Pure part of <see cref="Load"/>: the state, or an empty one and the reason it was rejected.</summary>
        internal static KeyState Parse(string text, out string problem)
        {
            problem = null;
            if (string.IsNullOrWhiteSpace(text) || text.IndexOf('\0') >= 0)
            {
                problem = text != null && text.IndexOf('\0') >= 0 ? "zero bytes, likely a power cut" : "empty";
                return new KeyState();
            }

            KeyState state;
            try
            {
                state = JsonUtility.FromJson<KeyState>(text);
            }
            catch (Exception e)
            {
                problem = "not valid JSON: " + e.Message;
                return new KeyState();
            }

            if (state == null)
            {
                problem = "not valid JSON";
                return new KeyState();
            }

            state.held = state.held ?? new List<KeyHold>();
            state.waiting = state.waiting ?? new List<KeyRequest>();
            state.held.RemoveAll(h => h == null || string.IsNullOrEmpty(h.agent) || ResourceKeys.Normalize(h.resource) == null);
            state.waiting.RemoveAll(w => w == null || string.IsNullOrEmpty(w.agent) || w.resources == null || w.resources.Count == 0);
            return state;
        }
    }

    internal sealed class ClaimVerb : IInstantVerb
    {
        public string Name => "claim";
        public string Usage => "claim <resource> [<resource> …] [for <minutes>] [why <text>]";
        public bool ReadOnly => true; // changes no asset; works while another agent holds the Editor lease

        public AgentVerbResult Start(AgentVerbCall call)
        {
            var outcome = ResourceKeyService.Claim(call.Agent, call.Arg, out string text);
            return outcome == ClaimOutcome.Refused ? AgentVerbResult.Failure(text) : AgentVerbResult.Success(text);
        }

        public AgentVerbResult Check(AgentVerbCall call) => AgentVerbResult.Failure("interrupted");
    }

    internal sealed class ReleaseVerb : IInstantVerb
    {
        public string Name => "release";
        public string Usage => "release [<resource> …]  (all your keys when none named)";
        public bool ReadOnly => true;

        public AgentVerbResult Start(AgentVerbCall call) => AgentVerbResult.Success(ResourceKeyService.Release(call.Agent, call.Arg));

        public AgentVerbResult Check(AgentVerbCall call) => AgentVerbResult.Failure("interrupted");
    }

    internal sealed class KeysVerb : IInstantVerb
    {
        public string Name => "keys";
        public string Usage => "keys — who holds what, who waits";
        public bool ReadOnly => true;

        public AgentVerbResult Start(AgentVerbCall call) => AgentVerbResult.Success(ResourceKeyService.Describe(call.Agent));

        public AgentVerbResult Check(AgentVerbCall call) => AgentVerbResult.Failure("interrupted");
    }
}
#endif

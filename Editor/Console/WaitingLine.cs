#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;

namespace UtilityTools.AIConsole
{
    /// <summary>
    /// Tells an agent whose request still waits where it stands. Its answer file says <c>state=waiting place=2 of=3</c> until
    /// Unity takes the request, so the agent knows it needs no second one. Main thread only.
    /// </summary>
    internal static class WaitingLine
    {
        internal const string State = "state=waiting";
        /// <summary>Most requests are taken sooner; only a real wait is worth a file.</summary>
        private static readonly TimeSpan Quiet = TimeSpan.FromSeconds(2);

        private static readonly Dictionary<string, string> s_Told = new Dictionary<string, string>(StringComparer.Ordinal);

        internal static string Text(int place, int of, string agent, string runningAgent, LeaseInfo lease)
        {
            string why = lease != null && lease.agent != agent ? "reserved by " + AgentLease.Describe(lease)
                : runningAgent != null ? "working for " + runningAgent
                : "about to take the next request";
            return State + " place=" + place + " of=" + of + "\nUnity is " + why +
                   ". You keep your place: don't send this again, its answer comes in this file. To leave the line, delete your file in queue/.\n";
        }

        /// <summary>Brings the answer files of the waiting requests up to date. <paramref name="lease"/> is null when free.</summary>
        internal static void Update(string folder, IReadOnlyList<AgentRequest> pending, string runningAgent, LeaseInfo lease, DateTime nowUtc)
        {
            if (pending.Count == 0 && s_Told.Count == 0) return;
            var waiting = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < pending.Count; i++)
            {
                var request = pending[i];
                if (request.Legacy) continue; // results.txt is shared: it still holds the answer before this one
                waiting.Add(request.Name);
                if (nowUtc - request.WrittenUtc < Quiet) continue;

                string text = Text(i + 1, pending.Count, request.Agent, runningAgent, lease);
                if (s_Told.TryGetValue(request.Name, out string told) && told == text) continue;
                AIBridge.WriteAtomic(AgentQueue.ResultsPath(folder, false, request.Name), text);
                s_Told[request.Name] = text;
            }

            ForgetOthers(folder, waiting);
        }

        /// <summary>Unity takes the request: from here on its answer file belongs to the batch.</summary>
        internal static void Taken(string request) => s_Told.Remove(request);

        /// <summary>A request its agent took back must not leave a file that says it still waits.</summary>
        private static void ForgetOthers(string folder, HashSet<string> waiting)
        {
            var gone = new List<string>();
            foreach (string name in s_Told.Keys)
                if (!waiting.Contains(name)) gone.Add(name);

            foreach (string name in gone)
            {
                s_Told.Remove(name);
                string path = AgentQueue.ResultsPath(folder, false, name);
                if (File.Exists(path) && File.ReadAllText(path).StartsWith(State, StringComparison.Ordinal)) File.Delete(path);
            }
        }
    }
}
#endif

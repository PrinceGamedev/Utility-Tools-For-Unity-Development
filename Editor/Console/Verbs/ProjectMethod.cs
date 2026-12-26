#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace UtilityTools.AIConsole
{
    /// <summary>Calls the project's own static methods for <c>run</c> and <c>call</c>.</summary>
    internal static class ProjectMethod
    {
        private const int MaxProblems = 3;

        /// <summary>
        /// The return value as text (<c>ok</c> for none). When the method throws, the exception is logged like any other,
        /// so errors.md has its frames, and the failure names the project line it came from.
        /// </summary>
        internal static AgentVerbResult Call(MethodInfo method, params object[] args)
        {
            object value;
            ConsoleCapture.Drain();
            int before = ConsoleStore.LastId;
            try
            {
                value = method.Invoke(null, args);
            }
            catch (TargetInvocationException e) when (e.InnerException != null)
            {
                Debug.LogException(e.InnerException);
                return AgentVerbResult.Failure(Describe(e.InnerException));
            }

            ConsoleCapture.Drain();
            return AgentVerbResult.Success((value == null ? "ok" : value.ToString()) + Problems(ConsoleStore.Entries, before));
        }

        /// <summary>
        /// The warnings and errors logged after entry <paramref name="before"/>. A method that returns nothing can only say
        /// "stop Play Mode first" in the log, and "ok" alone would hide that it did nothing.
        /// </summary>
        internal static string Problems(IReadOnlyList<ConsoleEntry> entries, int before)
        {
            var found = new List<ConsoleEntry>();
            for (int i = entries.Count - 1; i >= 0 && entries[i].id > before; i--)
                if (entries[i].IsError || entries[i].IsWarning) found.Add(entries[i]);
            if (found.Count == 0) return "";

            found.Reverse();
            var lines = found.Take(MaxProblems).Select(e => (e.IsError ? "error: " : "warning: ") + AIFormat.Clip(AgentQueue.Summary(e.message), 120));
            return " — logged " + string.Join("; ", lines) + (found.Count > MaxProblems ? $"; and {found.Count - MaxProblems} more" : "");
        }

        /// <summary>"NullReferenceException: message (Assets/Grid.cs:12 Grid.Build)", plus the root cause when it is another exception.</summary>
        internal static string Describe(Exception e)
        {
            var root = e.GetBaseException();
            string text = root == e ? Headline(e, 160) : Headline(e, 60) + " — caused by " + Headline(root, 80);
            return TryGetProjectFrame(e, out var frame)
                ? $"{text} ({frame.File}:{frame.Line} {StackTraceParser.ShortMethod(frame.Method)})"
                : text;
        }

        // One line and short, so the file and line after it stay in the answer instead of moving to out/.
        private static string Headline(Exception e, int maxMessage) =>
            e.GetType().Name + ": " + AIFormat.Clip(AgentQueue.Summary(e.Message), maxMessage);

        /// <summary>The project frame closest to where the root cause was thrown.</summary>
        private static bool TryGetProjectFrame(Exception e, out StackFrameInfo frame)
        {
            if (e.InnerException != null && TryGetProjectFrame(e.InnerException, out frame)) return true;
            return StackTraceParser.TryGetFirstUserFrame(StackTraceParser.Parse(e.StackTrace), out frame);
        }
    }
}
#endif

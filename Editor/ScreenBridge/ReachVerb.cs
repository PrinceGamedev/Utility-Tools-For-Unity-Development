using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;

namespace UtilityTools.AIConsole
{
    /// <summary>
    /// <c>reach &lt;button&gt;</c>: waits until a finger on that button of the running game would really hit it, for a few seconds without a
    /// break, or names what lies over it. Games open popups, tutorials and offers by themselves; a test that taps into one of them fails
    /// for a reason that has nothing to do with what it tests. Only what is on top counts, so it needs to know nothing about the game.
    /// </summary>
    [InitializeOnLoad]
    internal sealed class ReachVerb : IAgentVerb
    {
        internal const double UnknownAfter = 10, KnownAfter = 1, GiveUpAfter = 180;

        static ReachVerb() => AgentVerbs.Register(new ReachVerb());

        public string Name => "reach";
        public string Usage => "reach <name or end of the path of a button> [| <seconds without a break, 3> [| <covers to report at once> [| <covers to wait for>]]]";
        public bool ReadOnly => false;

        /// <summary>What was asked for.</summary>
        internal readonly struct Order
        {
            public readonly string Button;
            public readonly double Quiet;
            public readonly string[] Known, Waits;

            public Order(string arg)
            {
                string[] parts = (arg ?? "").Split('|');
                Button = parts[0].Trim();
                Quiet = parts.Length > 1 && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out double s) ? Math.Max(0, Math.Min(60, s)) : 3;
                Known = Names(parts, 2);
                Waits = Names(parts, 3);
            }

            private static string[] Names(string[] parts, int i) =>
                parts.Length > i ? parts[i].Split(',').Select(n => n.Trim()).Where(n => n.Length > 0).ToArray() : Array.Empty<string>();
        }

        public AgentVerbResult Start(AgentVerbCall call)
        {
            if (new Order(call.Arg).Button.Length == 0) return AgentVerbResult.Failure("usage: " + Usage);
            if (!EditorApplication.isPlaying) return AgentVerbResult.Failure("the game is not running: `play` first");
            Application.runInBackground = true; // the person works in another window: a game that stops there would never get to its start screen
            return AgentVerbResult.Running;
        }

        public AgentVerbResult Check(AgentVerbCall call)
        {
            if (!EditorApplication.isPlaying) return AgentVerbResult.Failure("the game was stopped");
            var order = new Order(call.Arg);
            bool there = Look(order.Button, out string cover);
            string data = call.Data;
            var result = Judge(order, there, cover, call.Elapsed.TotalSeconds, ref data);
            call.Data = data;
            return result;
        }

        /// <summary>
        /// One look: is the button there, and what covers it (null: nothing). <paramref name="data"/> remembers since when it is free, or covered,
        /// so that a popup which opens a second later is still found.
        /// </summary>
        internal static AgentVerbResult Judge(Order order, bool there, string cover, double now, ref string data)
        {
            string state = !there ? "missing" : cover == null ? "free" : order.Waits.Any(cover.Contains) ? "loading" : "covered";
            string[] before = (data ?? "").Split('@');
            double since = before.Length == 2 && before[0] == state ? double.Parse(before[1], CultureInfo.InvariantCulture) : now;
            data = state + "@" + since.ToString("R", CultureInfo.InvariantCulture);

            if (state == "free" && now - since >= order.Quiet) return AgentVerbResult.Success(order.Button + " can be tapped");
            if (state == "covered" && now - since >= (order.Known.Any(cover.Contains) ? KnownAfter : UnknownAfter)) return AgentVerbResult.Failure("covered by " + cover);
            if (now < GiveUpAfter) return AgentVerbResult.Running;
            return AgentVerbResult.Failure(state == "missing" ? "no active object named " + order.Button + " in the running game" : order.Button + " never stayed free" + (cover != null ? ", last covered by " + cover : ""));
        }

        private static bool Look(string button, out string cover)
        {
            cover = null;
            var events = EventSystem.current;
            if (events == null) return false;

            bool there = false;
            foreach (var rect in Parts())
            {
                if (!Is(rect, button)) continue;
                var canvas = rect.GetComponentInParent<Canvas>();
                if (canvas == null) continue;
                there = true;
                string top = Above(rect, canvas.rootCanvas, events);
                if (top == null)
                {
                    cover = null;
                    return true; // several have this name: one that can be tapped is enough
                }
                cover = top;
            }

            return there;
        }

        private static RectTransform[] Parts() =>
#if UNITY_2022_2_OR_NEWER
            UnityEngine.Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
#else
            UnityEngine.Object.FindObjectsOfType<RectTransform>();
#endif

        private static bool Is(Transform t, string button) =>
            t.name == button || button.IndexOf('/') >= 0 && PathOf(t).EndsWith("/" + button.TrimStart('/'), StringComparison.Ordinal);

        /// <summary>What a finger on the middle of the part hits instead of it, or null.</summary>
        internal static string Above(RectTransform part, Canvas canvas, EventSystem events)
        {
            Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var finger = new PointerEventData(events) { position = RectTransformUtility.WorldToScreenPoint(camera, part.TransformPoint(part.rect.center)) };
            var hits = new List<RaycastResult>();
            events.RaycastAll(finger, hits);
            if (hits.Count == 0) return "nothing (it takes no taps, or lies outside the screen)";
            var top = hits[0].gameObject.transform;
            return top.IsChildOf(part) ? null : PathOf(top);
        }

        private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
    }
}

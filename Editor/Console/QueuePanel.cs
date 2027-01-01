#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace UtilityTools.AIConsole
{
    /// <summary>
    /// "Who is using Unity", at the top of the AI Console: who works now, who is next, how the last tests ended.
    /// Green works, yellow waits, red failed or stands still, grey is free; every agent keeps a colour of its own.
    /// </summary>
    internal sealed class QueuePanel : VisualElement
    {
        private static readonly Color[] s_AgentColors =
        {
            new Color(0.35f, 0.64f, 1f), new Color(0.77f, 0.52f, 1f), new Color(1f, 0.55f, 0.35f), new Color(0.2f, 0.78f, 0.78f),
            new Color(1f, 0.47f, 0.7f), new Color(0.62f, 0.72f, 0.25f), new Color(0.6f, 0.62f, 1f), new Color(0.82f, 0.64f, 0.4f)
        };

        private readonly Label _status;
        private readonly VisualElement _rows;
        private string _shown;

        internal QueuePanel()
        {
            AddToClassList("aic-queue");
            var head = new VisualElement();
            head.AddToClassList("aic-queue__head");
            var title = new Label("Who is using Unity");
            title.AddToClassList("aic-queue__title");
            head.Add(title);
            _status = new Label();
            _status.AddToClassList("aic-queue__status");
            head.Add(_status);
            Add(head);
            _rows = new VisualElement();
            Add(_rows);
        }

        /// <summary>Looks again. Only draws when something changed.</summary>
        internal void Refresh() => Show(QueueModel.Build(Facts()));

        internal void Show(QueueView view)
        {
            string shown = Signature(view);
            if (shown == _shown) return;
            _shown = shown;

            _status.text = view.Status;
            foreach (QueueColor c in Enum.GetValues(typeof(QueueColor))) _status.EnableInClassList("aic-queue__status--" + Class(c), c == view.Color);

            _rows.Clear();
            var names = new[] { view.Now }.Concat(view.Next).Concat(view.Finished).Where(r => !string.IsNullOrEmpty(r?.Agent)).Select(r => r.Agent);
            var colors = Colors(names);
            if (view.Now != null) Section("Now", new[] { view.Now }, colors, false);
            Section("Next", view.Next, colors, true);
            Section("Finished", view.Finished, colors, false);
        }

        private void Section(string title, IReadOnlyList<QueueRow> rows, Dictionary<string, Color> colors, bool numbered)
        {
            if (rows.Count == 0) return;
            var label = new Label(title);
            label.AddToClassList("aic-queue__section");
            _rows.Add(label);
            for (int i = 0; i < rows.Count; i++) _rows.Add(Row(rows[i], colors, numbered && rows[i].Agent.Length > 0 ? (i + 1).ToString() : ""));
        }

        private static VisualElement Row(QueueRow row, Dictionary<string, Color> colors, string number)
        {
            var box = new VisualElement { tooltip = (row.Agent.Length > 0 ? row.Agent + ": " : "") + row.What + "\n" + row.Note };
            box.AddToClassList("aic-queue__row");
            box.AddToClassList("aic-queue__row--" + Class(row.Color));

            if (row.Done >= 0)
            {
                var bar = new VisualElement { pickingMode = PickingMode.Ignore };
                bar.AddToClassList("aic-queue__bar");
                bar.style.width = Length.Percent(row.Done * 100f);
                box.Add(bar);
            }

            if (number.Length > 0) box.Add(Text(number, "aic-queue__number"));
            if (row.Agent.Length > 0)
            {
                var agent = Text(row.Agent, "aic-queue__agent");
                agent.style.backgroundColor = colors[row.Agent];
                box.Add(agent);
            }

            box.Add(Text(row.What, "aic-queue__what"));
            box.Add(Text(row.Note, "aic-queue__note"));
            return box;
        }

        private static Label Text(string text, string style)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList(style);
            return label;
        }

        /// <summary>The same agent has the same colour after a reload too; two that are shown together never share one while there are enough.</summary>
        internal static Dictionary<string, Color> Colors(IEnumerable<string> agents)
        {
            var colors = new Dictionary<string, Color>(StringComparer.Ordinal);
            var taken = new HashSet<int>();
            foreach (string agent in agents.Distinct().OrderBy(a => a, StringComparer.Ordinal))
            {
                int i = 17;
                foreach (char ch in agent) i = (i * 31 + ch) & 0xffff;
                i %= s_AgentColors.Length;
                for (int tries = 0; tries < s_AgentColors.Length && taken.Contains(i); tries++) i = (i + 1) % s_AgentColors.Length;
                taken.Add(i);
                colors[agent] = s_AgentColors[i];
            }

            return colors;
        }

        private static string Class(QueueColor color) => color.ToString().ToLowerInvariant();

        private static string Signature(QueueView v) => v.Status + v.Color + "\n" + string.Join("\n",
            new[] { v.Now }.Concat(v.Next).Append(null).Concat(v.Finished).Select(r => r == null ? "-" : r.Agent + "|" + r.What + "|" + r.Note + "|" + r.Color + "|" + r.Done.ToString("0.00")));

        private static QueueFacts Facts()
        {
            string folder = AIBridge.FullFolder;
            var now = DateTime.UtcNow;
            var lease = AgentLease.Load(folder);
            if (!AgentLease.IsActive(lease, now)) lease = null;
            return new QueueFacts
            {
                Now = Unix(now),
                Lease = lease,
                LeaseSince = lease != null && DateTimeOffset.TryParse(lease.taken, out var taken) ? Unix(taken.UtcDateTime) : Unix(now),
                RunningAgent = AICommands.CurrentAgent,
                RunningSince = AICommands.CurrentSince > 0 ? Unix(new DateTime(AICommands.CurrentSince, DateTimeKind.Utc)) : Unix(now),
                RunningCommands = AICommands.CurrentCommands,
                Waiting = AgentQueue.Pending(folder).Select(r => (r.Agent, Commands(r.Path))).ToList(),
                Plans = TestRunPlan.Load(folder),
                AsksUser = AICommands.TryGetPendingAsk(out _),
                CompileErrors = ConsoleStore.CompileErrorCount
            };
        }

        private static IReadOnlyList<string> Commands(string path)
        {
            try { return File.ReadAllLines(path).Where(l => l.Trim().Length > 0 && !l.StartsWith("session ", StringComparison.Ordinal)).ToList(); }
            catch (IOException) { return Array.Empty<string>(); } // taken just now
        }

        private static double Unix(DateTime utc) => (utc - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
    }
}
#endif

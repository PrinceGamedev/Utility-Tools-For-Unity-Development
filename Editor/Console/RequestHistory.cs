#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace UtilityTools.AIConsole
{
    /// <summary>
    /// The lines of <c>history.jsonl</c>: when each request was written, picked up and answered, and how long each command
    /// took. The answers in <c>results/</c> are short and deleted after a day, so this is what a look back at the day uses.
    /// </summary>
    internal static class RequestHistory
    {
        private const int MaxCommandLength = 80;

        internal readonly struct Entry
        {
            public readonly string Command;
            public readonly bool Ok;
            public readonly long Ticks;

            public Entry(string command, bool ok, long ticks)
            {
                Command = command;
                Ok = ok;
                Ticks = ticks;
            }
        }

        internal static string Line(int batch, string agent, string request, long writtenTicks, long pickedUpTicks, long doneTicks,
            IReadOnlyList<Entry> commands, IReadOnlyList<KeyValuePair<string, double>> waits = null, IReadOnlyList<KeyValuePair<string, double>> work = null)
        {
            int failed = 0;
            foreach (var c in commands)
                if (!c.Ok) failed++;

            var sb = new StringBuilder(256);
            sb.Append("{\"t\":\"").Append(AIFormat.Iso(doneTicks)).Append("\",\"batch\":").Append(batch);
            sb.Append(",\"agent\":").Append(Text(agent)).Append(",\"request\":").Append(Text(request));
            sb.Append(",\"commands\":").Append(commands.Count).Append(",\"failed\":").Append(failed);
            sb.Append(",\"written\":\"").Append(AIFormat.Iso(writtenTicks)).Append("\",\"picked_up\":\"").Append(AIFormat.Iso(pickedUpTicks)).Append('"');
            sb.Append(",\"wait_s\":").Append(Seconds(pickedUpTicks - writtenTicks)).Append(",\"run_s\":").Append(Seconds(doneTicks - pickedUpTicks));
            sb.Append(",\"cmds\":[");
            for (int i = 0; i < commands.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append("{\"c\":").Append(Text(AIFormat.Clip(commands[i].Command, MaxCommandLength))).Append(",\"s\":").Append(Seconds(commands[i].Ticks));
                if (!commands[i].Ok) sb.Append(",\"failed\":true");
                sb.Append('}');
            }

            sb.Append(']');
            Causes(sb, "waited_for", waits);
            Causes(sb, "worked_on", work);
            return sb.Append('}').ToString();
        }

        /// <summary>Seconds per cause; the words are explained at the top of every trace file.</summary>
        private static void Causes(StringBuilder sb, string name, IReadOnlyList<KeyValuePair<string, double>> causes)
        {
            if (causes == null) return;
            sb.Append(",\"").Append(name).Append("\":[");
            for (int i = 0; i < causes.Count; i++)
                sb.Append(i > 0 ? "," : "").Append("{\"why\":").Append(Text(causes[i].Key)).Append(",\"s\":")
                    .Append(causes[i].Value.ToString("0.000", CultureInfo.InvariantCulture)).Append('}');
            sb.Append(']');
        }

        private static string Seconds(long ticks) =>
            Math.Max(0, TimeSpan.FromTicks(ticks).TotalSeconds).ToString("0.0", CultureInfo.InvariantCulture);

        private static string Text(string value)
        {
            var sb = new StringBuilder("\"");
            foreach (char ch in value ?? "")
            {
                if (ch == '"' || ch == '\\') sb.Append('\\').Append(ch);
                else if (ch < ' ') sb.Append(' ');
                else sb.Append(ch);
            }

            return sb.Append('"').ToString();
        }
    }
}
#endif

#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace UtilityTools.AIConsole
{
    /// <summary>
    /// Unity writes how long its own work took to its log (Editor.log): every asset refresh with what was imported, compiled and
    /// reloaded, and every imported file. The log has no clock times, so this says what happened since the last look, not when.
    /// </summary>
    internal static class UnityLogReader
    {
        private const int MaxRead = 4 * 1024 * 1024;
        private const int SlowestImports = 3;
        private const int SlowestSteps = 3;

        private static readonly Regex Refresh = new Regex(@"^Asset Pipeline Refresh(?: \(id=\w+\))?: Total: ([\d.]+) seconds(?: - Initiated by (.+))?$", RegexOptions.Compiled);
        private static readonly Regex Imports = new Regex(@"^\s+Imports: total=(\d+)", RegexOptions.Compiled);
        private static readonly Regex Changes = new Regex(@"^\s+Asset File Changes: new=(\d+), changed=(\d+), moved=(\d+), deleted=(\d+)", RegexOptions.Compiled);
        private static readonly Regex Import = new Regex(@"^Start importing (.+) using Guid\(\w+\).* in ([\d.]+) seconds", RegexOptions.Compiled);
        private static readonly Regex ReloadTotal = new Regex(@"^Domain Reload Profiling:(?: (\d+)ms)?\s*$", RegexOptions.Compiled);
        private static readonly Regex ReloadStep = new Regex(@"^(\t+)(\w[\w.]*) \((\d+)ms\)", RegexOptions.Compiled);

        /// <summary>The complete lines added since <paramref name="offset"/>, which moves on. Starts over when the log is a new, shorter file.</summary>
        internal static string ReadNew(string path, ref long offset)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (stream.Length < offset) offset = 0;
                if (stream.Length - offset > MaxRead) offset = stream.Length - MaxRead;
                if (stream.Length == offset) return "";
                stream.Seek(offset, SeekOrigin.Begin);
                var bytes = new byte[stream.Length - offset];
                int read = 0, got;
                while (read < bytes.Length && (got = stream.Read(bytes, read, bytes.Length - read)) > 0) read += got;
                int end = Array.LastIndexOf(bytes, (byte)'\n', Math.Max(0, read - 1)) + 1;
                offset += end;
                return Encoding.UTF8.GetString(bytes, 0, end);
            }
        }

        /// <summary>One line for each script reload, and for each refresh that did something, with the files imported before it.</summary>
        internal static List<string> Describe(string log)
        {
            var found = new List<string>();
            var imported = new List<(string file, double seconds)>();
            string[] lines = log.Replace("\r\n", "\n").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                var import = Import.Match(lines[i]);
                if (import.Success)
                {
                    imported.Add((import.Groups[1].Value, Number(import.Groups[2].Value)));
                    continue;
                }

                var reload = ReloadTotal.Match(lines[i]);
                if (reload.Success)
                {
                    found.Add(DescribeReload(reload.Groups[1].Value, Block(lines, i)));
                    continue;
                }

                var refresh = Refresh.Match(lines[i]);
                if (!refresh.Success) continue;
                string text = DescribeRefresh(refresh, Block(lines, i), imported);
                imported.Clear();
                if (text != null) found.Add(text);
            }

            return found;
        }

        private static List<string> Block(string[] lines, int header) =>
            lines.Skip(header + 1).TakeWhile(l => l.StartsWith("\t", StringComparison.Ordinal)).ToList();

        private static string DescribeReload(string total, List<string> block)
        {
            var all = block.Select(l => ReloadStep.Match(l)).Where(m => m.Success).ToList();
            // Unity 2021 has the total on the first line of the block, and every step one level deeper.
            int level = 2; // the steps inside the main ones; deeper lines are parts of these
            if (total.Length == 0)
            {
                if (all.Count == 0) return "script-reload total=not-known";
                total = all[0].Groups[3].Value;
                level = 3;
            }

            var steps = all.Where(m => m.Groups[1].Length == level)
                .OrderByDescending(m => Number(m.Groups[3].Value)).Take(SlowestSteps).Select(m => m.Groups[2].Value + "=" + Seconds(m.Groups[3].Value));
            return "script-reload total=" + Seconds(total) + " slowest_steps: " + string.Join(" ", steps);
        }

        /// <summary>
        /// Unity also prints a compile and a reload time here. They are left out: they cover only a part of each, and the trace
        /// has both measured in full.
        /// </summary>
        private static string DescribeRefresh(Match refresh, List<string> block, List<(string file, double seconds)> imported)
        {
            var imports = First(Imports, block);
            var changes = First(Changes, block);
            bool idle = imported.Count == 0 && (imports == null || imports.Groups[1].Value == "0") && Number(refresh.Groups[1].Value) < 1;
            if (idle) return null;

            var text = new StringBuilder();
            text.Append("asset-refresh total=").Append(refresh.Groups[1].Value).Append("s started_by=\"").Append(refresh.Groups[2].Success ? refresh.Groups[2].Value.Trim() : "not-known").Append('"');
            text.Append(imports == null ? " imports=not-known" : " imports=" + imports.Groups[1].Value);
            if (changes != null)
                text.Append($" files_new={changes.Groups[1].Value} files_changed={changes.Groups[2].Value} files_moved={changes.Groups[3].Value} files_deleted={changes.Groups[4].Value}");
            foreach (var file in imported.OrderByDescending(f => f.seconds).Take(SlowestImports))
                text.Append($" slow_import=\"{file.file}\" {file.seconds.ToString("0.00", CultureInfo.InvariantCulture)}s");
            return text.ToString();
        }

        private static Match First(Regex regex, List<string> lines) => lines.Select(l => regex.Match(l)).FirstOrDefault(m => m.Success);

        private static double Number(string text) => double.Parse(text, CultureInfo.InvariantCulture);

        private static string Seconds(string milliseconds) => (Number(milliseconds) / 1000).ToString("0.00", CultureInfo.InvariantCulture) + "s";
    }
}
#endif

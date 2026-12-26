#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace UtilityTools.Workflow
{
    internal enum WorkflowFileState
    {
        /// <summary>Not in the project.</summary>
        Missing,
        /// <summary>Same as the package's file.</summary>
        Current,
        /// <summary>Installed by the package and not edited since; the package has a newer one.</summary>
        Outdated,
        /// <summary>The project's own file, or an edited copy. Never overwritten or deleted.</summary>
        Yours
    }

    /// <summary>
    /// Copies the package's workflow files (commands, agents, rules) into a project's <c>.claude</c> folder and keeps them
    /// current. What it wrote is recorded with a hash, so a file someone edited or already had is always left alone.
    /// Works on two folders and knows nothing about Unity's project, so tests can run it anywhere.
    /// </summary>
    internal sealed class WorkflowInstaller
    {
        internal const string RecordPath = "workflow/installed.json";

        [Serializable]
        private sealed class InstallRecord
        {
            public string version;
            public List<InstalledFile> files = new List<InstalledFile>();
        }

        [Serializable]
        private sealed class InstalledFile
        {
            public string path;
            public string hash;
        }

        internal sealed class Report
        {
            public readonly List<string> Written = new List<string>();
            public readonly List<string> Kept = new List<string>();
            public readonly List<string> Removed = new List<string>();
            /// <summary>The record could not be read, so files that differ from the package can't be told from edited ones.</summary>
            public bool RecordWasDamaged;
            public bool Changed => Written.Count > 0 || Removed.Count > 0;
        }

        private readonly string m_Source;
        private readonly string m_Target;
        private readonly string m_Version;

        /// <param name="source">The package's folder with the files.</param>
        /// <param name="target">The project's <c>.claude</c> folder.</param>
        public WorkflowInstaller(string source, string target, string version)
        {
            m_Source = Path.GetFullPath(source);
            m_Target = Path.GetFullPath(target);
            m_Version = version;
        }

        public bool IsInstalled => File.Exists(InTarget(RecordPath));

        /// <summary>Every file of the package with its state in the project, sorted by path.</summary>
        public List<KeyValuePair<string, WorkflowFileState>> States()
        {
            var recorded = ReadRecord(out _);
            return PackageFiles().Select(p => new KeyValuePair<string, WorkflowFileState>(p, StateOf(p, recorded))).ToList();
        }

        /// <summary>
        /// Writes missing and outdated files. <paramref name="restoreDeleted"/>: also bring back files that were installed
        /// and then deleted from the project; an automatic update leaves them out.
        /// </summary>
        public Report Install(bool restoreDeleted)
        {
            var report = new Report();
            var recorded = ReadRecord(out report.RecordWasDamaged);
            var package = PackageFiles();
            try
            {
                foreach (string path in package)
                {
                    var state = StateOf(path, recorded);
                    if (state == WorkflowFileState.Yours)
                    {
                        report.Kept.Add(path);
                        continue;
                    }

                    if (state == WorkflowFileState.Missing && recorded.ContainsKey(path) && !restoreDeleted) continue;

                    // The project had the same file before the package came: it stays the project's. Only when the record was
                    // damaged is it taken as installed, or an unlucky merge would end all updates.
                    if (state == WorkflowFileState.Current && !recorded.ContainsKey(path) && !report.RecordWasDamaged) continue;

                    byte[] wanted = File.ReadAllBytes(InSource(path));
                    if (state != WorkflowFileState.Current)
                    {
                        string target = InTarget(path);
                        Directory.CreateDirectory(Path.GetDirectoryName(target));
                        File.WriteAllBytes(target, wanted);
                        report.Written.Add(path);
                    }

                    recorded[path] = Hash(wanted);
                }

                foreach (string path in recorded.Keys.Except(package).ToList())
                {
                    if (DeleteIfUnchanged(path, recorded[path])) report.Removed.Add(path);
                    recorded.Remove(path);
                }
            }
            finally
            {
                // Also after a failed copy: what was written must be known as the package's, not as the project's own.
                WriteRecord(recorded);
            }

            return report;
        }

        /// <summary>Deletes what the package installed and nobody edited. The game's own files stay.</summary>
        public Report Uninstall()
        {
            var report = new Report();
            var recorded = ReadRecord(out report.RecordWasDamaged);
            if (report.RecordWasDamaged) return report;
            foreach (var file in recorded)
            {
                if (DeleteIfUnchanged(file.Key, file.Value)) report.Removed.Add(file.Key);
                else if (File.Exists(InTarget(file.Key))) report.Kept.Add(file.Key);
            }

            if (IsInstalled) File.Delete(InTarget(RecordPath));
            DeleteFolderIfEmpty(Path.GetDirectoryName(InTarget(RecordPath)));
            return report;
        }

        private WorkflowFileState StateOf(string path, Dictionary<string, string> recorded)
        {
            string target = InTarget(path);
            if (!File.Exists(target)) return WorkflowFileState.Missing;
            string current = Hash(File.ReadAllBytes(target));
            if (current == Hash(File.ReadAllBytes(InSource(path)))) return WorkflowFileState.Current;
            return recorded.TryGetValue(path, out string installed) && installed == current
                ? WorkflowFileState.Outdated
                : WorkflowFileState.Yours;
        }

        private List<string> PackageFiles()
        {
            if (!Directory.Exists(m_Source)) return new List<string>();
            return Directory.GetFiles(m_Source, "*", SearchOption.AllDirectories)
                .Select(f => f.Substring(m_Source.Length + 1).Replace('\\', '/'))
                .Where(p => !p.EndsWith(".meta", StringComparison.Ordinal) && !p.Contains("__pycache__/"))
                .OrderBy(p => p, StringComparer.Ordinal)
                .ToList();
        }

        private bool DeleteIfUnchanged(string path, string installedHash)
        {
            string target = InTarget(path);
            if (!File.Exists(target) || Hash(File.ReadAllBytes(target)) != installedHash) return false;
            File.Delete(target);
            DeleteFolderIfEmpty(Path.GetDirectoryName(target));
            return true;
        }

        private void DeleteFolderIfEmpty(string folder)
        {
            while (folder != null && folder.Length > m_Target.Length && Directory.Exists(folder) &&
                   !Directory.EnumerateFileSystemEntries(folder).Any())
            {
                Directory.Delete(folder);
                folder = Path.GetDirectoryName(folder);
            }
        }

        private Dictionary<string, string> ReadRecord(out bool damaged)
        {
            damaged = false;
            var files = new Dictionary<string, string>();
            string file = InTarget(RecordPath);
            if (!File.Exists(file)) return files;
            try
            {
                var record = JsonUtility.FromJson<InstallRecord>(File.ReadAllText(file));
                if (record?.files == null) return files;
                foreach (var f in record.files)
                    if (IsInside(f.path)) files[f.path] = f.hash;
            }
            catch (ArgumentException)
            {
                damaged = true;
            }

            return files;
        }

        private void WriteRecord(Dictionary<string, string> recorded)
        {
            var record = new InstallRecord { version = m_Version };
            foreach (var f in recorded.OrderBy(f => f.Key, StringComparer.Ordinal))
                record.files.Add(new InstalledFile { path = f.Key, hash = f.Value });
            string file = InTarget(RecordPath);
            string text = JsonUtility.ToJson(record, true) + "\n";
            if (File.Exists(file) && File.ReadAllText(file).Replace("\r\n", "\n") == text) return;
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, text, new UTF8Encoding(false));
        }

        /// <summary>The record is a file in the project that anyone can edit; it must not lead to a delete outside the folder.</summary>
        private bool IsInside(string path)
        {
            if (string.IsNullOrEmpty(path) || path.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || Path.IsPathRooted(path)) return false;
            return InTarget(path).StartsWith(m_Target + Path.DirectorySeparatorChar, StringComparison.Ordinal);
        }

        private string InSource(string path) => Path.Combine(m_Source, path);

        private string InTarget(string path) => Path.GetFullPath(Path.Combine(m_Target, path));

        /// <summary>Line endings don't count: git may change them on checkout.</summary>
        private static string Hash(byte[] content)
        {
            string text = Encoding.UTF8.GetString(content).Replace("\r\n", "\n");
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "").ToLowerInvariant();
        }
    }
}
#endif

#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UtilityTools.AIConsole;

namespace UtilityTools.Workflow
{
    /// <summary>
    /// Connects <see cref="WorkflowInstaller"/> to this project: where the files are, updates after a package update, and
    /// the agent command. Nothing is written until someone sets the workflow up.
    /// </summary>
    [InitializeOnLoad]
    internal static class WorkflowSetup
    {
        private const string PackageFolder = "Workflow~";
        internal const string ProjectFolder = ".claude";
        private const string CheckedKey = "UtilityTools.Workflow.Checked";

        static WorkflowSetup()
        {
            EditorApplication.delayCall += UpdateOncePerPackage;
        }

        /// <summary>Null when the package was copied without its workflow folder.</summary>
        internal static WorkflowInstaller Create()
        {
            string root = PackageRoot();
            string source = root == null ? null : Path.Combine(root, PackageFolder);
            return source != null && Directory.Exists(source)
                ? new WorkflowInstaller(source, ProjectFolder, UtilityToolsInfo.Features.AgentWorkflow)
                : null;
        }

        private static string PackageRoot() =>
            UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(WorkflowSetup).Assembly)?.resolvedPath;

        /// <summary>A package update always gets a new folder, so the files are compared once per folder, not on every script reload.</summary>
        private static void UpdateOncePerPackage()
        {
            string root = PackageRoot();
            if (root == null || SessionState.GetString(CheckedKey, "") == root) return;
            SessionState.SetString(CheckedKey, root);
            if (!ConsoleProjectSettings.instance.agentAutoUpdate) return;

            var installer = Create();
            if (installer == null || !installer.IsInstalled) return;
            try
            {
                var report = installer.Install(restoreDeleted: false);
                if (report.Changed) Debug.Log("[UtilityTools] Agent workflow updated: " + Describe(report));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("[UtilityTools] Could not update the agent workflow: " + e.Message);
            }
        }

        [AgentCommand("workflow.setup", "workflow.setup: installs or updates the shared commands, agents and rules in .claude/")]
        private static string SetUp()
        {
            var installer = Create() ?? throw new InvalidOperationException("this copy of Utility Tools has no " + PackageFolder + " folder");
            string text = Describe(installer.Install(restoreDeleted: true));
            // Not left to the update after a reload: Unity puts that off while it is in the background, and the rule "only this workflow" is in there.
            var told = AIConsole.AgentSetup.UpdateOutdated();
            return told.Count == 0 ? text : text + "; section updated in " + string.Join(", ", told);
        }

        internal static string Describe(WorkflowInstaller.Report report)
        {
            string text = $"{report.Written.Count} written, {report.Removed.Count} removed";
            if (report.Kept.Count > 0) text += ", kept yours (they get no updates): " + string.Join(", ", report.Kept);
            if (report.RecordWasDamaged)
                text += $". {ProjectFolder}/{WorkflowInstaller.RecordPath} could not be read, probably after a merge. Files you did not edit but " +
                        "that are listed as yours: delete them, then press Update. To remove everything, press Update first.";
            return text;
        }
    }
}
#endif

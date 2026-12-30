#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace UtilityTools.Workflow
{
    /// <summary>Project Settings → Utility Tools → Agent Workflow.</summary>
    internal static class WorkflowSettingsPage
    {
        private static List<KeyValuePair<string, WorkflowFileState>> s_States;
        private static bool s_Installed;
        private static bool s_ShowFiles;
        private static string s_LastResult;

        [SettingsProvider]
        private static SettingsProvider CreatePage() =>
            new SettingsProvider("Project/Utility Tools/Agent Workflow", SettingsScope.Project)
            {
                label = "Agent Workflow",
                activateHandler = (_, __) => { s_LastResult = null; Refresh(); },
                guiHandler = _ => Draw(),
                keywords = new HashSet<string>(new[] { "agent", "workflow", "claude", "commands", "skills", "rules", "review" })
            };

        private static void Refresh()
        {
            var installer = WorkflowSetup.Create();
            s_States = installer?.States();
            s_Installed = installer != null && installer.IsInstalled;
        }

        private static void Draw()
        {
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField(
                "Installs the shared way of working for Claude Code into " + WorkflowSetup.ProjectFolder + "/: the commands /project-setup, " +
                "/ui-setup, /new-feature, /review-work and /team-review, the agents behind them, and the rules they follow. Commit the folder to share it " +
                "with the team. Files you edited, and files you already had, are never overwritten.", EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.Space(6);

            if (s_States == null)
            {
                EditorGUILayout.HelpBox("This copy of Utility Tools has no workflow files. Install it through the Package Manager.", MessageType.Info);
                return;
            }

            int Count(WorkflowFileState state) => s_States.Count(s => s.Value == state);
            EditorGUILayout.LabelField("Status", !s_Installed ? "not installed"
                : $"{Count(WorkflowFileState.Current)} current, {Count(WorkflowFileState.Outdated)} outdated, " +
                  $"{Count(WorkflowFileState.Missing)} missing, {Count(WorkflowFileState.Yours)} yours");

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(s_Installed ? "Update" : "Set up", GUILayout.Width(100)))
                    Run(i => i.Install(restoreDeleted: true));
                using (new EditorGUI.DisabledScope(!s_Installed))
                    if (GUILayout.Button(new GUIContent("Remove", "Deletes the installed files you didn't edit. The game's own files, such as project.md and the ratings, stay."),
                            GUILayout.Width(100)))
                        Run(i => i.Uninstall());
            }

            if (s_LastResult != null) EditorGUILayout.HelpBox(s_LastResult, MessageType.None);
            if (s_Installed) EditorGUILayout.LabelField("Next: start Claude Code in this Unity project's folder and run /project-setup once, so it learns this game.", EditorStyles.miniLabel);

            s_ShowFiles = EditorGUILayout.Foldout(s_ShowFiles, "Files", true);
            if (!s_ShowFiles) return;
            foreach (var file in s_States)
                EditorGUILayout.LabelField(file.Key, file.Value == WorkflowFileState.Yours ? "yours (kept)" : file.Value.ToString().ToLowerInvariant());
        }

        private static void Run(Func<WorkflowInstaller, WorkflowInstaller.Report> action)
        {
            try
            {
                s_LastResult = WorkflowSetup.Describe(action(WorkflowSetup.Create()));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                s_LastResult = "Failed: " + e.Message;
            }

            Refresh();
        }
    }
}
#endif

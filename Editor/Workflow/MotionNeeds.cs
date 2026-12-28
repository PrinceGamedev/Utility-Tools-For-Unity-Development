#if UNITY_EDITOR && !(UTILITYTOOLS_UGUI && DOTWEEN)
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace UtilityTools.Workflow
{
    /// <summary>
    /// All animation of the agent workflow is played by DOTween, which can't come with this package. Without it (or without Unity UI) the motion assemblies are not
    /// compiled, and this says what to do instead of leaving unknown commands behind.
    /// </summary>
    [InitializeOnLoad]
    internal static class MotionNeeds
    {
        private const string SaidKey = "UtilityTools.Workflow.MotionNeeds";

        static MotionNeeds()
        {
            EditorApplication.delayCall += () =>
            {
                if (!File.Exists(Path.Combine(WorkflowSetup.ProjectFolder, WorkflowInstaller.RecordPath)) || SessionState.GetBool(SaidKey, false)) return;
                SessionState.SetBool(SaidKey, true);
                Debug.LogError("[UtilityTools] " + Missing());
            };
        }

        internal static string Missing()
        {
#if !UTILITYTOOLS_UGUI
            return "The agent workflow's animations need Unity UI. Install the package com.unity.ugui (Package Manager, Unity UI).";
#else
            return Type.GetType("DG.Tweening.DOTween, DOTween") != null
                ? "DOTween is in this project but not set up, so its DOTWEEN define is missing and the agent workflow's animations are off. Open Tools > Demigiant > DOTween Utility Panel and press \"Setup DOTween\"."
                : "DOTween is missing. Every animation of the agent workflow is played by it. Install it from the Asset Store (DOTween, free, or DOTween Pro), then press \"Setup DOTween\" in its panel.";
#endif
        }

        [AgentCommand("ui.build", "ui.build: not available, this project misses something it needs")]
        private static string BuildUi(string _) => throw new InvalidOperationException(Missing());

        [AgentCommand("motion.build", "motion.build: not available, this project misses something it needs")]
        private static string BuildMotion(string _) => throw new InvalidOperationException(Missing());

        [AgentCommand("ui.shot", "ui.shot: not available, this project misses something it needs")]
        private static string Shoot(string _) => throw new InvalidOperationException(Missing());
    }
}
#endif

#if UNITY_EDITOR
using System;
using UnityEditor;

namespace UtilityTools.AIConsole
{
    /// <summary>
    /// While agents work, scripts changed during Play Mode are loaded after it ends. Loaded into a running game they empty every
    /// static field, and most games then hang. Two ways lead there: Unity's window getting the focus, and the import Unity does by
    /// itself while it enters Play Mode, when a script was saved in those seconds. The second can't be prevented, only its reload.
    /// </summary>
    [InitializeOnLoad]
    internal static class PlayModeScripts
    {
        // all of them survive the reload at the start of Play Mode
        private const string WantedKey = "UtilityTools.AIConsole.HoldScripts";
        private const string RefreshKey = "UtilityTools.AIConsole.HoldScripts.Refresh";
        private const string ReloadKey = "UtilityTools.AIConsole.HoldScripts.Reload";
        private const string StarterKey = "UtilityTools.AIConsole.HoldScripts.Starter";

        /// <summary>
        /// Why <paramref name="agent"/> can't import now. Unity either stops the game for an import that changes scripts or reloads
        /// it, as its preference says. Nobody may be told to stop a game that isn't theirs.
        /// </summary>
        internal static string NotNow(string agent) => NotNow(agent, SessionState.GetString(StarterKey, ""));

        internal static string NotNow(string agent, string starter) =>
            "not during Play Mode: changed scripts would stop or break the running game" +
            (starter == agent ? " — `stop` first, then `refresh`"
                : (starter.Length > 0 ? ", which " + starter + " started" : ", which the user started") + " — don't stop it, wait until it is over");

        /// <summary>True while scripts are kept from loading into the running game.</summary>
        internal static bool Holding => SessionState.GetBool(ReloadKey, false);

        /// <summary>True when changed scripts wait for the end of Play Mode.</summary>
        internal static bool ScriptsWait => Holding && EditorApplication.isCompiling;

        static PlayModeScripts()
        {
            EditorApplication.playModeStateChanged += OnChange;
            EditorApplication.update += FreeWhenPlayNeverBegan;
            // Runs right after the reload that starts Play Mode: from here on no other one.
            if (EditorApplication.isPlayingOrWillChangePlaymode) HoldReload();
        }

        private static void OnChange(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingEditMode)
            {
                bool wanted = ConsoleProjectSettings.instance.aiHoldScriptsInPlay && AgentsWork();
                SessionState.SetBool(WantedKey, wanted);
                SessionState.SetString(StarterKey, AICommands.CurrentAgent ?? "");
                if (wanted) Hold(RefreshKey, AssetDatabase.DisallowAutoRefresh);
            }
            else if (change == PlayModeStateChange.EnteredPlayMode) HoldReload(); // no reload happened: it is off in the project's settings
            else if (change == PlayModeStateChange.EnteredEditMode) Free();
        }

        private static bool AgentsWork() => AICommands.CurrentAgent != null || AgentBoardService.AnyActive;

        private static void HoldReload()
        {
            if (SessionState.GetBool(WantedKey, false)) Hold(ReloadKey, EditorApplication.LockReloadAssemblies);
        }

        /// <summary>Unity can refuse to enter Play Mode after saying it will, without another event.</summary>
        private static void FreeWhenPlayNeverBegan()
        {
            // While the game is stopping only isPlaying is still true.
            if (!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isPlaying && SessionState.GetBool(WantedKey, false)) Free();
        }

        private static void Free()
        {
            SessionState.EraseBool(WantedKey);
            Release(ReloadKey, EditorApplication.UnlockReloadAssemblies);
            Release(RefreshKey, AssetDatabase.AllowAutoRefresh);
        }

        // Unity counts these calls, so each one is made once and undone once.
        private static void Hold(string key, Action hold)
        {
            if (SessionState.GetBool(key, false)) return;
            SessionState.SetBool(key, true);
            hold();
        }

        private static void Release(string key, Action free)
        {
            if (!SessionState.GetBool(key, false)) return;
            SessionState.EraseBool(key);
            free();
        }
    }
}
#endif

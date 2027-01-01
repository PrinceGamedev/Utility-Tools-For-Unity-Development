#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;

namespace UtilityTools.AIConsole
{
    /// <summary>Personal settings — UserSettings/UtilityToolsConsole.asset (not committed by default).</summary>
    [FilePath(File, FilePathAttribute.Location.ProjectFolder)]
    internal sealed class ConsoleUserSettings : ScriptableSingleton<ConsoleUserSettings>
    {
        private const string File = "UserSettings/UtilityToolsConsole.asset";
        internal const string ScriptGuid = "06fd9423c46f45b4a9acc8614c4fa7a0"; // of this file
        private static bool s_Linked;

        /// <summary>This file must keep the name of its class: see <see cref="SettingsFile"/>.</summary>
        public new static ConsoleUserSettings instance
        {
            get
            {
                if (!s_Linked)
                {
                    s_Linked = true;
                    SettingsFile.LinkScript(File, ScriptGuid);
                }

                return ScriptableSingleton<ConsoleUserSettings>.instance;
            }
        }

        public bool pauseOnError;
        public bool clearOnPlay = true;
        public bool collapse;
        public bool follow = true;
        public bool showTimeline = true;
        /// <summary>The "Who is using Unity" panel.</summary>
        public bool showQueue = true;
        public bool showEngineFrames;
        public RowDensity density = RowDensity.Compact;
        public float detailHeight = 260f;
        public float detailWidth = 420f;
        public DetailsDock detailsDock = DetailsDock.Auto;
        public bool detailsOpen = true;
        public bool systemsOpen = true;
        public RailMode railMode = RailMode.Expanded;

        /// <summary>Text size step 0–5 (11 → 18 px); scales rows, details, chips and the side strip.</summary>
        public int textSize = 2;

        // Tag filter (persisted): selected tags and whether a log must have all of them or any.
        public List<string> tagFilter = new List<string>();
        public bool tagMatchAll;

        /// <summary>"Not now" on the AI agent setup card.</summary>
        public bool agentSetupDismissed;
        public string search = "";
        public bool showLog = true, showWarning = true, showError = true;
        public string sortMode = "time";
        public List<ChannelUserSetting> overrides = new List<ChannelUserSetting>();

        public static event Action Changed;

        public void SaveAndNotify()
        {
            Save(true);
            Changed?.Invoke();
        }

        /// <summary>Persist UI preferences without re-applying channel settings.</summary>
        public void SaveQuiet() => Save(true);

        public ChannelOverride GetOverride(string channel)
        {
            for (int i = 0; i < overrides.Count; i++)
                if (overrides[i].name == channel) return overrides[i].mode;
            return ChannelOverride.Default;
        }

        public void SetOverride(string channel, ChannelOverride mode)
        {
            overrides.RemoveAll(o => o.name == channel);
            if (mode != ChannelOverride.Default) overrides.Add(new ChannelUserSetting { name = channel, mode = mode });
        }
    }
}
#endif

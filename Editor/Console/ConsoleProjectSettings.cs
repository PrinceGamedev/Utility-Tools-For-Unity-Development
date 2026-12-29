#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UtilityTools.Logging;

namespace UtilityTools.AIConsole
{
    /// <summary>Team settings — ProjectSettings/UtilityToolsConsole.asset (commit it).</summary>
    [FilePath(File, FilePathAttribute.Location.ProjectFolder)]
    internal sealed class ConsoleProjectSettings : ScriptableSingleton<ConsoleProjectSettings>
    {
        private const string File = "ProjectSettings/UtilityToolsConsole.asset";
        internal const string ScriptGuid = "a9d7ebb05ad64db9910b94e766ae802a"; // of this file
        private static bool s_Linked;

        /// <summary>This file must keep the name of its class: see <see cref="SettingsFile"/>.</summary>
        public new static ConsoleProjectSettings instance
        {
            get
            {
                if (!s_Linked)
                {
                    s_Linked = true;
                    SettingsFile.LinkScript(File, ScriptGuid);
                }

                return ScriptableSingleton<ConsoleProjectSettings>.instance;
            }
        }

        // Logging
        public LogLevel globalMinLevel = LogLevel.Verbose;
        public bool richTextTags = true;
        public List<ChannelSetting> channels = new List<ChannelSetting>();
        public List<TagSetting> tags = new List<TagSetting>();

        // Logs in builds: which tags each kind of player build keeps
        public BuildLogRules devBuildLogs = new BuildLogRules();
        public BuildLogRules releaseBuildLogs = new BuildLogRules();

        // Capture
        public int maxEntries = 10000;

        // AI bridge
        public bool aiFilesEnabled = true;
        public string aiFolder = "Logs/AIConsole";
        public int aiMaxFileMB = 8;
        public bool aiIncludeInfoLogs = true;
        public int aiTopGroups = 10;
        public int aiUserFrames = 3;

        // AI agents: commands.txt and the managed section in CLAUDE.md / AGENTS.md
        public bool aiCommandsEnabled = true;
        public bool aiAllowMenuCommands;
        public bool aiAllowCallCommands;
        public bool aiAllowDialogAnswers;
        /// <summary>While agents work, scripts changed during Play Mode load after it: see <see cref="PlayModeScripts"/>.</summary>
        public bool aiHoldScriptsInPlay = true;
        /// <summary>Dialogs answered the same way every time (the user chose that over fixing their cause).</summary>
        public List<DialogRule> dialogRules = new List<DialogRule>();
        public bool agentAutoUpdate = true;

        public static event Action Changed;

        public void SaveAndNotify()
        {
            Save(true);
            Changed?.Invoke();
        }

        public ChannelSetting Find(string channel)
        {
            for (int i = 0; i < channels.Count; i++)
                if (channels[i].name == channel) return channels[i];
            return null;
        }

        public TagSetting FindTag(string tag)
        {
            for (int i = 0; i < tags.Count; i++)
                if (string.Equals(tags[i].name, tag, StringComparison.OrdinalIgnoreCase)) return tags[i];
            return null;
        }

        public ChannelSetting GetOrAdd(string channel)
        {
            var s = Find(channel);
            if (s == null)
            {
                s = new ChannelSetting { name = channel };
                channels.Add(s);
            }

            return s;
        }
    }
}
#endif

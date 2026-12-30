#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UtilityTools.Logging;

namespace UtilityTools.AIConsole
{
    [Serializable]
    internal sealed class ChannelSetting
    {
        public string name;
        public bool enabled = true;
        public LogLevel minLevel = LogLevel.Verbose;
        public string color; // empty = channel's own colour
    }

    internal enum ChannelOverride { Default, On, Off }

    /// <summary>Which logs one kind of player build keeps (Project Settings → Logs in builds).</summary>
    [Serializable]
    internal sealed class BuildLogRules
    {
        public bool filter;                                  // off = the build keeps every log
        public List<string> tags = new List<string>();       // tags and systems that are kept
        public bool keepUntagged = true;                     // logs without a [Tag] (third-party code)
        public bool keepErrors = true;                       // errors, asserts and exceptions always pass

        public bool Has(string tag)
        {
            for (int i = 0; i < tags.Count; i++)
                if (string.Equals(tags[i], tag, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public void Set(string tag, bool keep)
        {
            tags.RemoveAll(t => string.Equals(t, tag, StringComparison.OrdinalIgnoreCase));
            if (keep) tags.Add(tag);
        }

        /// <summary>"UI, GA + untagged + errors" — for the build log line and the settings page.</summary>
        public string Describe()
        {
            if (!filter) return "every log";
            var parts = new List<string>();
            if (tags.Count > 0) parts.Add(string.Join(", ", tags));
            if (keepUntagged) parts.Add("untagged");
            if (keepErrors) parts.Add("errors");
            return parts.Count == 0 ? "no logs" : string.Join(" + ", parts);
        }
    }

    /// <summary>A tag colour picked in the window by 1.3.0; tags are now defined in code (LogTag).</summary>
    [Serializable]
    internal sealed class TagSetting
    {
        public string name;
        public string color;
    }

    [Serializable]
    internal sealed class ChannelUserSetting
    {
        public string name;
        public ChannelOverride mode;
    }

    internal enum RowDensity { Compact, Comfortable }

    /// <summary>Where the details pane docks. Auto = right when the window is wide, bottom otherwise.</summary>
    internal enum DetailsDock { Auto, Bottom, Right }

    /// <summary>Side strip: icons + names, icons only, or hidden (a thin edge to bring it back).</summary>
    internal enum RailMode { Expanded, Compact, Hidden }

    /// <summary>Applies project + personal settings to live <see cref="LogChannel"/>s.</summary>
    [InitializeOnLoad]
    internal static class ChannelConfig
    {
        static ChannelConfig()
        {
            LogChannel.Registered += OnRegistered;
            LogTag.Registered += _ => ForgetColors();
            ConsoleProjectSettings.Changed += ApplyAll;
            ConsoleUserSettings.Changed += ApplyAll;
            EditorApplication.delayCall += ApplyAll; // settings singletons load lazily; apply once ready
        }

        private static void OnRegistered(LogChannel channel)
        {
            ForgetColors();
            // Channels may be created from static initializers on any thread; settings are main-thread only.
            if (System.Threading.Thread.CurrentThread.ManagedThreadId == ULog.MainThreadId) Apply(channel);
            else EditorApplication.delayCall += () => Apply(channel);
        }

        // Snapshot for ULog.TagColor, which can run on any thread (settings are main-thread only).
        private static volatile Dictionary<string, string> s_TagColors =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public static void ApplyAll()
        {
            ForgetColors();
            var project = ConsoleProjectSettings.instance;
            ULog.MinLevel = project.globalMinLevel;
            ULog.RichTextTags = project.richTextTags;

            var colors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in project.tags)
                if (!string.IsNullOrEmpty(t.name) && !string.IsNullOrEmpty(t.color)) colors[t.name] = LogChannel.NormalizeHex(t.color);
            s_TagColors = colors;
            ULog.TagColor = tag => LogTag.Find(tag)?.ColorHex ??
                                   (s_TagColors.TryGetValue(tag, out var c) ? c : LogChannel.ColorFromName(tag));

            foreach (var channel in LogChannel.All) Apply(channel);
        }

        private static void Apply(LogChannel channel)
        {
            var s = ConsoleProjectSettings.instance.Find(channel.Name);
            bool enabled = s?.enabled ?? true;
            switch (ConsoleUserSettings.instance.GetOverride(channel.Name))
            {
                case ChannelOverride.On: enabled = true; break;
                case ChannelOverride.Off: enabled = false; break;
            }

            channel.Enabled = enabled;
            channel.MinLevel = s?.minLevel ?? LogLevel.Verbose;
            if (!string.IsNullOrEmpty(s?.color)) channel.ColorHex = LogChannel.NormalizeHex(s.color);
        }

        /// <summary>
        /// Colour for a tag or system: the <see cref="LogTag"/> defined in code, else an older colour from
        /// project settings, else the configured channel colour, else the live channel's colour, else a
        /// stable colour generated from the name.
        /// </summary>
        public static string ColorFor(string system)
        {
            if (string.IsNullOrEmpty(system)) return null;
            if (s_ColorCacheStale)
            {
                s_ColorCacheStale = false;
                s_ColorCache.Clear();
            }

            if (!s_ColorCache.TryGetValue(system, out var color))
            {
                color = ResolveColor(system);
                s_ColorCache[system] = color;
            }

            return color;
        }

        // ColorFor runs for every tag chip and row; the lookup below walks tags, settings and channels.
        // Main thread only; the flag may be raised from any thread (tags and channels can be created anywhere).
        private static readonly Dictionary<string, string> s_ColorCache = new Dictionary<string, string>(StringComparer.Ordinal);
        private static volatile bool s_ColorCacheStale;

        private static void ForgetColors() => s_ColorCacheStale = true;

        private static string ResolveColor(string system)
        {
            var code = LogTag.Find(system);
            if (code != null) return code.ColorHex;
            var tag = ConsoleProjectSettings.instance.FindTag(system);
            if (!string.IsNullOrEmpty(tag?.color)) return LogChannel.NormalizeHex(tag.color);
            var s = ConsoleProjectSettings.instance.Find(system);
            if (!string.IsNullOrEmpty(s?.color)) return LogChannel.NormalizeHex(s.color);
            foreach (var c in LogChannel.All)
                if (c.Name == system) return c.ColorHex;
            return LogChannel.ColorFromName(system);
        }
    }
}
#endif

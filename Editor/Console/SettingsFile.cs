#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using UnityEditor;

namespace UtilityTools.AIConsole
{
    /// <summary>
    /// Makes settings files readable from the moment Unity starts. Unity finds the class of a saved object through its link to
    /// a script, and only a class in a source file of its own name has one. Without the link Unity can still find the class by
    /// name after a domain reload, but not in the first domain of a session: there it loaded something else, and every setting
    /// silently had its default until scripts were next compiled. A dialog open at startup was then never answered.
    /// Files saved before the classes had their own source files are given the link here.
    /// </summary>
    internal static class SettingsFile
    {
        private const string NoLink = "m_Script: {fileID: 0}";

        internal static void LinkScript(string file, string scriptGuid)
        {
            try
            {
                if (!File.Exists(file)) return;
                string text = File.ReadAllText(file);
                string linked = WithLink(text, scriptGuid);
                // The package may be a copy in Assets/ whose scripts have other GUIDs: then the link would lead nowhere.
                if (linked == text || string.IsNullOrEmpty(AssetDatabase.GUIDToAssetPath(scriptGuid))) return;
                File.WriteAllText(file, linked, new UTF8Encoding(false));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // Read-only or in use: the settings load as before, and the next session tries again.
            }
        }

        internal static string WithLink(string text, string scriptGuid)
        {
            int at = text.IndexOf(NoLink, StringComparison.Ordinal);
            return at < 0
                ? text
                : text.Substring(0, at) + "m_Script: {fileID: 11500000, guid: " + scriptGuid + ", type: 3}" + text.Substring(at + NoLink.Length);
        }
    }
}
#endif

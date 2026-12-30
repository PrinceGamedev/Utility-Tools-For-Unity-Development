#if UNITY_EDITOR
using System.Globalization;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace UtilityTools.AIConsole
{
    /// <summary>Tells the trace when a player build starts: before the project's own build steps.</summary>
    internal sealed class BuildStartWatch : IPreprocessBuildWithReport
    {
        public int callbackOrder => int.MinValue;

        public void OnPreprocessBuild(BuildReport report)
        {
            UnityActivity.BuildStarted();
            EditorWatchdog.BuildStarts((report.summary.options & BuildOptions.Development) != 0);
        }
    }

    /// <summary>And when it ends: after the project's own build steps.</summary>
    internal sealed class BuildEndWatch : IPostprocessBuildWithReport
    {
        public int callbackOrder => int.MaxValue;

        public void OnPostprocessBuild(BuildReport report) => UnityActivity.BuildFinished(string.Format(CultureInfo.InvariantCulture,
            "platform={0} errors={1} warnings={2}", report.summary.platform, report.summary.totalErrors, report.summary.totalWarnings));
    }
}
#endif

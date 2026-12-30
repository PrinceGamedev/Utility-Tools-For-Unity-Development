using System;
using System.IO;

namespace UtilityTools.Ui
{
    /// <summary>For UiMarks: tells the agent that the person is ready. marks.py wait unity ends when the file is there.</summary>
    internal static class UiMarkSend
    {
        private const string Sent = "Logs/Marks/unity.sent", Waiting = "Logs/Marks/unity.waiting";

        /// <summary>True when an agent is waiting right now. If not, the file stays for the next one that waits.</summary>
        public static bool Send()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Sent));
            File.WriteAllText(Sent + ".tmp", $"{{\"time\": \"{DateTime.Now:HH:mm:ss}\", \"answer\": \"\"}}");
            if (File.Exists(Sent)) File.Delete(Sent);
            File.Move(Sent + ".tmp", Sent);
            return File.Exists(Waiting) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(Waiting)).TotalSeconds < 8;
        }
    }
}

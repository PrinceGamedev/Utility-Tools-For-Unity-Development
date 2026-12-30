#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace UtilityTools.AIConsole
{
    /// <summary>The wording of the trace file. Every word that names a cause is explained in <see cref="Legend"/>, at the top of each file.</summary>
    internal static class TraceText
    {
        internal const int Format = 1;

        internal const string Legend =
@"HOW TO READ THIS FILE
Two kinds of entries, in the order they finished:
  REQUEST   one request file of an agent. AGENT CALLED is what the agent sent. UNITY REACTED is what happened to it.
  UNITY     something Unity did, whoever caused it: an agent, a person or Unity itself.
Clock times are UTC. ""+3.2s"" is counted from the moment the agent's file was written (in UNITY REACTED).
Under ""waited"" and under each command, the parts follow each other and add up to the total. Each moment has one cause.

WHY A REQUEST WAITED
  unity-not-running    the file was written before this Unity was started
  unity-starting       Unity was opening the project
  dialog               a dialog box was open; nothing runs until it is answered
  other-request        Unity was working on another request (whose, and its commands, are given)
  lease                another agent had reserved the Editor
  reload               Unity was reloading scripts
  compile              Unity was compiling
  tests                Unity was running tests
  build                Unity was building the game
  play-mode-change     Unity was entering or leaving Play Mode
  unity-gave-no-turn   Unity's main thread was busy for 1 s or more, and none of the above explains it. ""during it"" says what Unity
                       reported in that time, ""right after"" what had just ended: hints, not the measured cause
  console-check        normal: the console looks for new files 4 times a second, and takes a moment between commands (at most 0.6 s)
  not-known            none of these. The recorder is missing something: see MISSING DATA

WHAT A COMMAND'S TIME WENT TO
  command-itself       inside the call: Unity was doing what the command asked (for refresh: importing)
  console-watching     the call had returned, and the console was waiting to be sure the work is over. For refresh and compile it
                       waits up to 2.5 s to see whether a compile starts. Never more than 3 s at a stretch: longer is not-known
  person               waiting for a person's answer (ask)
  asked-to-wait        the agent sent `wait`
  compile, reload, tests, build, play-mode-change, dialog, unity-gave-no-turn, not-known   as above
""between"" and ""before the answer"" are times of 0.1 s or more in which none of the request's own commands ran.

WHAT UNITY DID
  compile    assemblies = the ones the compiler finished, with their errors and warnings
  reload     number = how many script reloads this Unity session has had
  dialog     from when the console saw it until it last saw it (it looks twice a second, and first after 1 s). No answer given
             here = a person clicked it
  import     the files Unity reported as imported. The moment it reported them; how long it took is in the unity-log line
  dialog-opened  a dialog appeared. The `dialog` entry with its duration follows when it has closed. None follows = Unity was closed with it open
  picked-up  Unity took this request. No REQUEST entry with its name further down = Unity closed or crashed while working on it
  unity-log  Unity's own numbers from its log, added when the console next reads it. The log has no clock times: a line is about work
             that was over by this moment, usually the entries just above. Two Unitys can share one log; then a line may be the other's

NOT RECORDED: when the agent read its answer. ""after its last answer"" is the time until it wrote its next request.

MISSING DATA
Can't this file answer a question? Don't guess. Write the question and the missing data in missing-data.txt beside this file.
It is then added to the recorder (Editor/Console/Trace in Utility Tools), so the next session has it.
";

        internal static string Header(string project, string unity, string console, string computer, DateTime startedUtc) =>
            $"AI CONSOLE TRACE  format={Format}\nproject      {project}\nunity        {unity}\nai console   {console}\ncomputer     {computer}\n" +
            $"unity began  {Clock(startedUtc.Ticks)}\n\n{Legend.Replace("\r\n", "\n")}\n{new string('=', 100)}\n";

        internal static string Unity(Span span) =>
            $"\nUNITY     {Clock(span.from)}  {span.kind,-18} {(span.to > span.from ? Seconds(span.Seconds) : "-"),9}  {OneLine(span.detail)}\n";

        internal static string UnityLog(string line, long now) => $"\nUNITY     {Clock(now)}  {"unity-log",-18} {"-",9}  {OneLine(line)}\n";

        internal static string Request(RequestTrace r)
        {
            var sb = new StringBuilder();
            sb.Append($"\nREQUEST {r.Number}  {r.File}\n  AGENT CALLED\n");
            Field(sb, "agent", r.Agent);
            Field(sb, "session code", string.IsNullOrEmpty(r.SessionCode) ? "none given" : r.SessionCode);
            Field(sb, "written", Clock(r.Written));
            Field(sb, "after its last answer", r.PreviousAnswer == 0 ? "first request in this Unity session"
                : r.PreviousAnswer > r.Written ? "written before that answer" : Seconds(TimeSpan.FromTicks(r.Written - r.PreviousAnswer).TotalSeconds));
            Field(sb, "commands", r.Steps.Count.ToString(CultureInfo.InvariantCulture));
            foreach (var step in r.Steps) sb.Append($"      {step.Number}. {OneLine(step.Text)}\n");

            sb.Append("  UNITY REACTED\n");
            Field(sb, "waited", Took(r.Written, r.PickedUp));
            Parts(sb, r.Written, r.Waits);
            Field(sb, "picked up", After(r.Written, r.PickedUp));
            long previous = r.PickedUp;
            foreach (var step in r.Steps)
            {
                if (step.Started == 0)
                {
                    sb.Append($"    {step.Number}. not started: {OneLine(step.Result)}\n");
                    continue;
                }

                Gap(sb, r.Written, "between", previous, step.Started, step.Before);
                sb.Append($"    {step.Number}. started {After(r.Written, step.Started)}  took {Took(step.Started, step.Ended)}  {(step.Ok ? "ok" : "FAILED")}: {OneLine(step.Result)}\n");
                Parts(sb, r.Written, step.Parts);
                previous = step.Ended;
            }

            Gap(sb, r.Written, "before the answer", previous, r.Answered, r.After);
            Field(sb, "answered", After(r.Written, r.Answered));
            sb.Append("  END\n");
            return sb.ToString();
        }

        private static void Gap(StringBuilder sb, long zero, string name, long from, long to, List<Span> parts)
        {
            if (to - from < TimeSpan.TicksPerSecond / 10) return;
            Field(sb, name, Took(from, to));
            Parts(sb, zero, parts);
        }

        private static void Parts(StringBuilder sb, long zero, List<Span> parts)
        {
            if (parts == null || parts.Count == 0) return;
            foreach (var p in parts)
                sb.Append($"         {After(zero, p.from),10}  {Seconds(p.Seconds),9}  {p.kind,-18} {OneLine(p.detail)}".TrimEnd()).Append('\n');
        }

        private static void Field(StringBuilder sb, string name, string value) => sb.Append($"    {name,-22} {value}\n");

        internal static string Clock(long ticks) => new DateTime(ticks, DateTimeKind.Utc).ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
        private static string After(long zero, long ticks) => "+" + Seconds(TimeSpan.FromTicks(ticks - zero).TotalSeconds);
        private static string Took(long from, long to) => Seconds(TimeSpan.FromTicks(Math.Max(0, to - from)).TotalSeconds);
        private static string Seconds(double seconds) => seconds.ToString("0.000", CultureInfo.InvariantCulture) + "s";
        private static string OneLine(string text) => (text ?? "").Replace('\r', ' ').Replace('\n', ' ');
    }
}
#endif

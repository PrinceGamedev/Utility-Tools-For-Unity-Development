using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using UtilityTools.AIConsole;

namespace UtilityTools.Tests
{
    public class TraceTests
    {
        private static readonly long Zero = new DateTime(2026, 12, 26, 13, 0, 0, DateTimeKind.Utc).Ticks;
        private static long At(double seconds) => Zero + TimeSpan.FromSeconds(seconds).Ticks;
        private static Span Known(string kind, double from, double to, string detail = "") => new Span(kind, At(from), At(to), detail);
        private static string Show(IEnumerable<Span> parts) => string.Join(" ", parts.Select(p => $"{p.kind}:{p.Seconds:0.0}"));

        // ---------- Waits ----------

        [Test]
        public void AWait_IsDividedAmongItsCauses_AndAddsUp()
        {
            var parts = RequestTrace.ExplainWait("b_1.txt", At(0), At(10), new[]
            {
                Known(UnityActivity.Request, -5, 4, "agent=a"), Known(UnityActivity.Compile, 3, 6), Known(UnityActivity.Reload, 6, 9.7)
            });
            Assert.AreEqual("other-request:4.0 compile:2.0 reload:3.7 console-check:0.3", Show(parts));
            Assert.AreEqual(10, parts.Sum(p => p.Seconds), 0.0001);
            Assert.AreEqual("agent=a", parts[0].detail);
        }

        [Test]
        public void ADialog_ExplainsTheWait_AlsoWhenAnotherRequestOpenedIt() =>
            Assert.AreEqual("other-request:1.0 dialog:3.0 other-request:1.0", Show(RequestTrace.ExplainWait("b_1.txt", At(0), At(5), new[]
            {
                Known(UnityActivity.Request, -1, 5), Known(UnityActivity.Dialog, 1, 4)
            })));

        [Test]
        public void AGapWithoutACause_IsNotKnown_AndNeverBlamedOnSomethingElse() =>
            Assert.AreEqual("compile:1.0 not-known:4.0", Show(RequestTrace.ExplainWait("b_1.txt", At(0), At(5), new[] { Known(UnityActivity.Compile, -1, 1) })));

        [Test]
        public void ALease_OnlyExplainsTheWaitOfTheRequestItKeptBack()
        {
            var lease = new[] { Known(UnityActivity.Lease, 0, 3, "request=b_1.txt held_by=a task=\"\"") };
            Assert.AreEqual("lease:3.0", Show(RequestTrace.ExplainWait("b_1.txt", At(0), At(3), lease)));
            Assert.AreEqual("not-known:3.0", Show(RequestTrace.ExplainWait("c_1.txt", At(0), At(3), lease)));
        }

        [Test]
        public void NoWait_HasNoParts() => Assert.IsEmpty(RequestTrace.ExplainWait("b_1.txt", At(1), At(1), new Span[0]));

        // ---------- Commands ----------

        private static string Steps(string command, double returned, double ended, params Span[] known) =>
            Show(RequestTrace.ExplainStep(new RequestTrace.Step { Text = command, Started = At(0), Returned = At(returned), Ended = At(ended) }, known));

        [Test]
        public void ARefresh_ShowsImportingCompilingReloadingAndWatching() =>
            Assert.AreEqual("command-itself:1.0 console-watching:0.5 compile:2.0 reload:3.0 console-watching:0.5",
                Steps("refresh", 1, 7, Known(UnityActivity.Compile, 1.5, 3.5), Known(UnityActivity.Reload, 3.5, 6.5)));

        [Test]
        public void WaitingOnPurposeAndForAPerson_AreNotTheConsolesTime()
        {
            Assert.AreEqual("asked-to-wait:5.0", Steps("wait 5", 0, 5));
            Assert.AreEqual("person:60.0", Steps("ask Look at the shop", 0, 60));
        }

        [Test]
        public void ACommandThatEndedInsideItsCall_IsAllItsOwn() => Assert.AreEqual("command-itself:2.0", Steps("run x", 2.1, 2));

        [Test]
        public void AStallAfterTheCall_IsNotBlamedOnTheConsole() =>
            Assert.AreEqual("command-itself:1.0 console-watching:0.5 unity-gave-no-turn:20.0 console-watching:0.5",
                Steps("refresh", 1, 22, Known(UnityActivity.NoTurn, 1.5, 21.5)));

        [Test]
        public void LongTimeWithoutAnyEvent_IsNotKnown() => Assert.AreEqual("command-itself:1.0 not-known:59.0", Steps("refresh", 1, 60));

        [Test]
        public void ADialogWhileUnityStarts_IsShown() =>
            Assert.AreEqual("unity-starting:5.0 dialog:60.0 unity-starting:5.0", Show(RequestTrace.ExplainWait("b_1.txt", At(0), At(70), new[]
            {
                Known(UnityActivity.Starting, 0, 70), Known(UnityActivity.Dialog, 5, 65)
            })));

        [Test]
        public void TimeBetweenCommandsAndBeforeTheAnswer_IsExplainedToo()
        {
            var trace = Example();
            trace.Steps.Add(new RequestTrace.Step { Number = 2, Text = "status", Result = "ok", Ok = true, Started = At(33), Returned = At(33), Ended = At(33) });
            trace.Answered = At(48);
            trace.ExplainGaps(new[] { Known(UnityActivity.Compile, 3, 13), Known(UnityActivity.Reload, 13, 33), Known(UnityActivity.Request, 33, 48, "agent=b") });
            Assert.AreEqual(47, trace.Work.Sum(p => p.Seconds), 0.0001, "everything from the pick-up to the answer");
            string text = TraceText.Request(trace);
            StringAssert.Contains("    between                30.000s\n            +3.000s    10.000s  compile\n           +13.000s    20.000s  reload\n    2. started", text);
            StringAssert.Contains("    before the answer      15.000s\n           +33.000s    15.000s  other-request      agent=b\n    answered", text);
        }

        // ---------- Unity's log ----------

        private const string Log =
            "Start importing Assets/Art/big.png using Guid(aa11) (TextureImporter) -> (artifact id: 'x') in 2.5010000 seconds\n" +
            "Start importing Assets/Art/small.png using Guid(aa12) (TextureImporter) -> (artifact id: 'y') in 0.0100000 seconds\n" +
            "Asset Pipeline Refresh (id=bd14): Total: 3.481 seconds - Initiated by StopAssetImportingV2(ForceSynchronousImport | ForceDomainReload)\n" +
            "\tSummary:\n\t\tImports: total=2 (actual=2, local cache=0, cache server=0)\n" +
            "\t\tScripting: domain reloads=1, domain reload time=1052 ms, compile time=2 ms, other=0 ms\n" +
            "\t\tAsset File Changes: new=2, changed=1, moved=0, deleted=0\n" +
            "Asset Pipeline Refresh (id=6a09): Total: 0.009 seconds - Initiated by RefreshV2(NoUpdateAssetOptions)\n" +
            "Domain Reload Profiling: 3323ms\n\tBeginReloadAssembly (741ms)\n\t\tCreateAndSetChildDomain (229ms)\n\tFinalizeReload (2289ms)\n" +
            "\t\tSetupLoadedEditorAssemblies (710ms)\n\t\t\tBeforeProcessingInitializeOnLoad (320ms)\n\t\tAwakeInstancesAfterBackupRestoration (915ms)\n" +
            "Refreshing native plugins\n";

        [Test]
        public void UnitysLog_GivesRefreshesWithTheSlowestImports_AndReloadsWithTheSlowestSteps()
        {
            var lines = UnityLogReader.Describe(Log);
            CollectionAssert.AreEqual(new[]
            {
                "asset-refresh total=3.481s started_by=\"StopAssetImportingV2(ForceSynchronousImport | ForceDomainReload)\" imports=2 files_new=2 files_changed=1 " +
                "files_moved=0 files_deleted=0 slow_import=\"Assets/Art/big.png\" 2.50s slow_import=\"Assets/Art/small.png\" 0.01s",
                "script-reload total=3.32s slowest_steps: AwakeInstancesAfterBackupRestoration=0.92s SetupLoadedEditorAssemblies=0.71s CreateAndSetChildDomain=0.23s"
            }, lines, "a refresh that did nothing is left out, and Unity's partial reload time is not shown beside the full one");
        }

        [Test]
        public void UnitysLog_IsUnderstoodInTheFormOfUnity2021()
        {
            CollectionAssert.AreEqual(new[]
            {
                "asset-refresh total=5.430s started_by=\"not-known\" imports=12",
                "script-reload total=0.94s slowest_steps: SetupLoadedEditorAssemblies=0.50s CreateAndSetChildDomain=0.05s"
            }, UnityLogReader.Describe("Asset Pipeline Refresh: Total: 5.430 seconds\n\tSummary:\n\t\tImports: total=12 (actual=12)\n" +
                "Domain Reload Profiling:\n\tReloadAssembly (939ms)\n\t\tBeginReloadAssembly (120ms)\n\t\t\tCreateAndSetChildDomain (50ms)\n" +
                "\t\tEndReloadAssembly (700ms)\n\t\t\tSetupLoadedEditorAssemblies (500ms)\n\t\t\t\tProcessInitializeOnLoadAttributes (300ms)\n"));
        }

        [Test]
        public void UnitysLog_IsReadOnce_AndOnlyInWholeLines()
        {
            string file = Path.GetTempFileName();
            try
            {
                long offset = 0;
                File.WriteAllText(file, "one\ntw");
                Assert.AreEqual("one\n", UnityLogReader.ReadNew(file, ref offset));
                File.AppendAllText(file, "o\n");
                Assert.AreEqual("two\n", UnityLogReader.ReadNew(file, ref offset));
                Assert.AreEqual("", UnityLogReader.ReadNew(file, ref offset));
                File.WriteAllText(file, "new\n"); // Unity started a new log
                Assert.AreEqual("new\n", UnityLogReader.ReadNew(file, ref offset));
            }
            finally
            {
                File.Delete(file);
            }
        }

        // ---------- The file ----------

        private static RequestTrace Example()
        {
            var step = new RequestTrace.Step { Number = 1, Text = "refresh", Result = "compiled\n(2s)", Ok = true, Started = At(1), Returned = At(2), Ended = At(3) };
            step.Parts = RequestTrace.ExplainStep(step, new Span[0]);
            return new RequestTrace
            {
                Number = 7, Agent = "ui-1", SessionCode = "s1", File = "ui-1_5.txt", Written = At(0), PickedUp = At(1), Answered = At(3.05), PreviousAnswer = At(-12.5),
                Waits = RequestTrace.ExplainWait("ui-1_5.txt", At(0), At(1), new[] { Known(UnityActivity.Compile, -1, 1, "assemblies=Core") }),
                Steps = { step }
            };
        }

        [Test]
        public void ARequest_ShowsTheCallAndTheReaction()
        {
            Assert.AreEqual(@"
REQUEST 7  ui-1_5.txt
  AGENT CALLED
    agent                  ui-1
    session code           s1
    written                2026-12-26 13:00:00.000
    after its last answer  12.500s
    commands               1
      1. refresh
  UNITY REACTED
    waited                 1.000s
            +0.000s     1.000s  compile            assemblies=Core
    picked up              +1.000s
    1. started +1.000s  took 2.000s  ok: compiled (2s)
            +1.000s     1.000s  command-itself
            +2.000s     1.000s  console-watching
    answered               +3.050s
  END
".Replace("\r\n", "\n"), TraceText.Request(Example()));
        }

        [Test]
        public void ARefusedRequest_SaysThatItsCommandsNeverStarted()
        {
            var trace = Example();
            trace.Steps[0] = new RequestTrace.Step { Number = 1, Text = "refresh", Result = "refused: name in use" };
            StringAssert.Contains("1. not started: refused: name in use", TraceText.Request(trace));
        }

        [Test]
        public void EveryCauseIsExplainedInTheLegend()
        {
            var words = new[] { typeof(UnityActivity), typeof(RequestTrace) }
                .SelectMany(t => t.GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
                .Where(f => f.IsLiteral && f.IsAssembly && f.FieldType == typeof(string)).Select(f => (string)f.GetRawConstantValue()).ToList();
            CollectionAssert.Contains(words, UnityActivity.Lease);
            foreach (string word in words) StringAssert.Contains("  " + word + " ", TraceText.Legend.Replace(",", " "), word);
        }

        [Test]
        public void TheSummary_AddsTheCausesUp()
        {
            var trace = Example();
            string line = RequestHistory.Line(1, "ui-1", "ui-1_5.txt", trace.Written, trace.PickedUp, trace.Answered,
                new[] { new RequestHistory.Entry("refresh", true, TimeSpan.FromSeconds(2).Ticks) }, RequestTrace.Sum(trace.Waits), RequestTrace.Sum(trace.Steps[0].Parts));
            string report = TimeReport.Build(TimeReport.Read(new[] { line }, DateTime.MinValue, null, out int untimed), "test", untimed);
            StringAssert.Contains("| compile | 1.0 s | 100% |", report);
            StringAssert.Contains("| console-watching | 1.0 s | 50% |", report);
        }

        [Test]
        public void TimeWithoutACause_IsPointedOut()
        {
            string line = RequestHistory.Line(1, "a", "a_1.txt", At(0), At(5), At(5), new RequestHistory.Entry[0],
                RequestTrace.Sum(RequestTrace.ExplainWait("a_1.txt", At(0), At(5), new Span[0])), null);
            StringAssert.Contains("5.0 s has no known cause", TimeReport.Build(TimeReport.Read(new[] { line }, DateTime.MinValue, null, out int untimed), "test", untimed));
        }
    }
}

# Running the tests

## In the Test Runner

Package tests only compile when your project marks the package as testable. Add this to your project's
`Packages/manifest.json`:

```json
"testables": [ "com.utilitytools.core" ]
```

Then run them from **Window → General → Test Runner → EditMode**.

## From an agent

With the line above in place, an agent runs them through the AI Console:

```
test editmode UtilityTools
```

The result is `passed=… failed=…` with the names of failing tests, and the full report in
`Logs/AIConsole/tests/`.

## The agent workflow's scripts

They have their own tests, outside Unity. Run the ones for what you changed:

| `python Tests~/…` | Covers |
|---|---|
| `test_unity.py` | The one wait and the shared test run, with a pretend Unity |
| `test_job.py` | `job_time.py`, `finish.py` and `repeats.py`, with made-up session records |
| `test_team_log.py` | The ratings |
| `test_tasks.py` | The board: order, cards, the steps up, reviews, two Seniors at once |
| `test_areas.py` | Areas: sorting files, learning, a rule that exists already, new areas, suggestions |
| `test_index.py` | The index names every command, script and library moment, and stays short |
| `test_rules.py` | The written rules a page is checked for, with the corrections that led to them |
| `test_marks.py` | Marks on a page: format, server, Send, answers |
| `test_ui_tools.py` | `psd.py`, `measure.py`, `scene_diff.py` (needs `numpy`, `pillow`; `opencv-python` for one test) |
| `test_library.py`, `test_preview.py`, `test_logic.py`, `test_phone.py` | The library, the preview pages, C# logic on the page, the phone check |

## What they cover

| Test file | Covers |
|-----------|--------|
| `AIConsoleTests`, `CompileIssueTests` | Capture, grouping, the files agents read |
| `AgentQueueTests`, `AgentVerbTests`, `CallVerbTests` | The request queue and commands |
| `ProjectMethodTests` | What `run` and `call` report when a method throws; the short status of an ok answer |
| `AgentLeaseTests`, `WaitingLineTests` | The Editor lease, its line, and what a waiting agent reads |
| `AgentSetupTests` | The managed section in agent files, including its size budget |
| `ResourceKeysTests` | Keys: overlaps, the line, no deadlock, expiry, and a 2-hour random simulation of 6 agents |
| `KeyEnforcementTests`, `AssetMergeTests` | Refusing saves, "look before you write", merging old copies, the object-level diff |
| `KeyCoordinationTests` | Compile errors by holder, the user's unsaved scene |
| `EditorWatchdogTests`, `DialogMemoryTests` | Blocked / busy status, answering a real dialog box, remembered answers |
| `WriteAtomicTests` | Answers are never left stuck when an agent reads them at the wrong moment |
| `LogFilterTests`, `LogTagTests` | ULog tags and build filters |
| `TraceTests` | The trace: waits divided among their causes, Unity's log, the wording and its legend |
| `TimeReportTests` | The `times` report: totals, loops, slower compiles |
| `WorkflowInstallerTests` | Installing, updating and removing the agent workflow without touching edited files; the files it ships |
| `UiToolTests` | `ui.check` on a phone and a tablet, UI Marks, Send (needs Unity UI) |
| `ButtonEditorTests` | The `[Button]` attribute |
| `VersioningTests` | Version numbers match across files |

The live experiments for several agents (stress test, crashes, power cuts, real agents) were run on a real project; how
they were run and what they measured is in the [design document](design/agent-resource-keys.md).

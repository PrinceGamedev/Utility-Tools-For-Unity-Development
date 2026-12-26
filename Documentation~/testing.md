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

## The rating script

`Workflow~/workflow/scripts/team_log.py` has its own tests, outside Unity: `python Tests~/test_team_log.py`

## What they cover

| Test file | Covers |
|-----------|--------|
| `AIConsoleTests`, `CompileIssueTests` | Capture, grouping, the files agents read |
| `AgentQueueTests`, `AgentVerbTests`, `CallVerbTests` | The request queue and commands |
| `ProjectMethodTests` | What `run` and `call` report when a method throws; the short status of an ok answer |
| `AgentLeaseTests` | The Editor lease |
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
| `ButtonEditorTests` | The `[Button]` attribute |
| `VersioningTests` | Version numbers match across files |

The live experiments for several agents (stress test, crashes, power cuts, real agents) were run on a real project; how
they were run and what they measured is in the [design document](design/agent-resource-keys.md).

# The trace: why something was slow

`Logs/AIConsole/trace/` has one text file for each Unity session, named after the moment Unity started. The console writes it by itself.
No agent is involved, so it costs no tokens. Hand a file (or a few) to an agent when something was slow, and it has facts instead of guesses.

## What is in it

Each request has two sides:

```
REQUEST 6  blocked_1.txt
  AGENT CALLED
    agent                  blocked
    session code           c-blocked
    written                2026-12-26 13:04:02.383
    after its last answer  first request in this Unity session
    commands               1
      1. refresh
  UNITY REACTED
    waited                 3.581s
            +0.000s     0.330s  console-check
            +0.330s     3.001s  lease              request=blocked_1.txt held_by=holder task="long check"
            +3.332s     0.003s  console-check
            +3.335s     0.062s  other-request      agent=holder request=holder_2.txt commands="lease release"
            +3.396s     0.185s  console-check
    picked up              +3.581s
    1. started +3.584s  took 2.501s  ok: imported; no script changes (2.5s)
            +3.584s     0.018s  command-itself
            +3.602s     2.483s  console-watching
    answered               +6.144s
  END
```

Between the requests, `UNITY` lines list what Unity did, whoever caused it: compiles with their assemblies and errors, script reloads with their
slowest steps, imports with the slowest files, Play Mode changes, test runs, builds and dialogs.

Every word is explained at the top of each file.

## What you can rely on

- **The parts add up.** Every moment of a wait has exactly one cause.
- **Causes come from Unity's events and its log**, not from an estimate.
- **A crash is visible.** Each request gets a `picked-up` line before anything runs. No `REQUEST` entry after it means Unity went down with it.
- **`not-known` means just that.** The console never fills a gap with a likely cause.
- **Not recorded:** when an agent read its answer, and what the agent did in between.

`times` adds the same causes up over hours or days. See [Commands](commands.md).

## When data is missing

Write the question and the data it needs in `trace/missing-data.txt`. The recorder is then extended (`Editor/Console/Trace`), so the next session
has it. A new cause always gets its word in the legend and a test.

The last 100 sessions are kept. `Logs/` is usually not in git, so copy a file elsewhere to keep or share it. Files name agents, commands, assets and
dialogs of your project; look through one before you share it publicly.

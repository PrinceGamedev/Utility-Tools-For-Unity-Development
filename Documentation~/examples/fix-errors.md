# Example: an agent fixes compile and runtime errors

The everyday loop, and the one the [benchmarks](../benchmarks.md) measured. The errors below are real ones from the
benchmark runs, shown as v2.1 prints them.

## The prompt

> Fix the errors in the project.

Or for a runtime problem:

> Play the scene for 10 seconds and fix whatever breaks.

## 1. The agent reads one line

`Logs/AIConsole/status.txt` after a script was broken:

```
state=compile-failed mode=edit compile=failed compile_errors=5 errors=0 warnings=0 queue=0 lease=free …
- Assets/__TokBench/TokBenchBroken.cs:5:18 error CS0103: The name 'TB_r1_n5_C0' does not exist in the current context
- Assets/__TokBench/TokBenchBroken.cs:6:18 error CS0103: The name 'TB_r1_n5_C1' does not exist in the current context
…
```

The first line says the state, and the lines under it list the current errors with file, line and column. In most
cases the agent needs nothing else. It doesn't read `Editor.log`, and old errors never show up here.

## 2. It fixes the code and asks Unity to compile

It edits the script, then writes a request file `Logs/AIConsole/queue/<agent>_<n>.txt`:

```
session s7f3k
refresh
```

Unity writes the answer to `Logs/AIConsole/results/<same name>`:

```
state=done batch=4 … agent=fix-2210 request=fix-2210_1.txt
#1 refresh -> done: compiled (3.2s)
status: state=ok mode=edit compile=ok … compile_errors=0 errors=0 warnings=0 …
```

If the fix broke something else, the answer says `compile failed: N error(s)` and lists them under the status, so the
next try starts at once.

## 3. Runtime errors: play, wait, stop, read

```
session s7f3k
play
wait 10
stop
```

The answer ends with the status. When something threw, the status lists the newest error groups:

```
state=errors mode=edit compile=ok compile_errors=0 errors=3 …
- error ×2 LevelLoader: level data missing for TB_r6_k200_E2 (Assets/__TokBench/Editor/TokBenchCmd.cs:33)
- exception InvalidOperationException: Board state invalid after merge TB_r6_k200_E1 (Assets/__TokBench/Editor/TokBenchCmd.cs:34)
```

Repeats are grouped (`×2`), and each line points at the first frame in your own code. For the full stack trace, the
agent reads `errors.md`.

## 4. When it can't make the bug happen: ask you

Some bugs need a person: a tap at the right moment, a device, a level only you know how to reach. The agent sends:

```
session s7f3k
ask Start level 3 and drop a block on the left edge until the board freezes, then press Done
```

You do it and press **Done**, adding a note if you want. The agent gets back something like:

```
user=done note="froze on the 3rd block" logs=#1840..#1873
```

Those are exactly the logs written while you reproduced it, so the agent reads only those instead of a whole session.

## The difference it makes

In the benchmark, agents reading `Editor.log` gave the right error count in 25 of 72 runs, because the log still
holds errors that were fixed or cleared. With the AI Console they were right in 72 of 72 runs, with 63% fewer tokens (73% fewer
since v2.1).
Details: [Benchmarks](../benchmarks.md).

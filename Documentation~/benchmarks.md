# Benchmarks

Everything on this page was **measured**, not estimated: real AI agents, a real Unity 6 game project, real token
counts. Where a result is weak or has a catch, it says so.

## The short version

| Question | Answer |
|---|---|
| Do agents get the right answer? | **72/72 correct** with the AI Console, **25/72** reading Unity's log |
| Does it save tokens? | **−63%** billed tokens per task (299K vs 804K), and **−73%** with v2.1 (215K) |
| Does it save time? | Agents need **2.8 turns** per task instead of **8.4** |
| Does it show stale errors? | **0 of 120** checks, against 118 of 120 for a grep of the log |
| Does it slow the Editor down? | **No measurable difference** in open time, reload time, CPU or memory |

![Correct answers by log size](images/benchmarks/accuracy-by-log-size.svg)

---

## 1. Agents answering a real question

**Setup.** Each agent got one question about a Unity project: *"How many errors does the project have right now, and
what are they?"* It got one of two ways to find out:

- **AI Console:** it reads the files the package writes (`Logs/AIConsole/status.txt` and the files that status points to).
- **Raw:** it reads Unity's `Editor.log`, using any tool it likes (`grep`, `tail`, reading the file).

The test grid was **3 models** (Claude Haiku, Sonnet, Opus) × **2 effort levels** (low, high) × **2 ways** (AI Console,
raw) × **3 log sizes** (tiny, medium, large) × **4 repeats** = **144 runs**. Token counts come from the agents' own
usage records.

### What the logs were

A script drove a real Unity project the way a developer works:

1. Break a script (1, 5 or 20 compile errors).
2. Fix it.
3. Throw runtime errors and exceptions (10, 200 or 2,000).
4. Clear the Console.
5. Repeat.

Each log size is the same session stopped at a different point:

| Log size | Editor.log | Rounds | Errors present **now** | Old errors (already fixed or cleared) still in the log |
|---|---|---|---|---|
| Tiny | 170 KB | 1 | 5 compile errors | 1 |
| Medium | 27 MB | 6 | 3 runtime errors (2 distinct) | 202 |
| Large | 63 MB | 12 | 5 runtime errors (2 distinct) | 415 |

Every error message carries a unique marker (like `TB_r6_k200_E1`), so the scoring could check exactly which errors
an answer listed.

### The exact question

Every agent got the same prompt, pointing either at the AI Console's folder or at `Editor.log`:

> Question: are there errors in the project right now? List every error that is present now (compile errors, and
> runtime errors or exceptions in the current state). Do not list errors from earlier that were already fixed or
> cleared.
>
> … write your answer … first line `ERRORS_NOW=<number>`, then one line per error with its exact message.

An answer counted as **correct** when its number matched either the error count or the distinct count (3 or 2 on the
medium log), and it listed **no** old errors.

### One real run, both ways (medium log)

**With the AI Console**, the agent read `status.txt`:

```
state=errors mode=edit compile=ok compile_errors=0 errors=3 warnings=0 queue=0 lease=free …
```

`errors=3`, so it read `errors.md`, which lists only the current errors, grouped:

```
## Errors (2 groups, 3 total, newest first)
- #11782 ×2 error LevelLoader: level data missing for TB_r6_k200_E2
  at Assets/__TokBench/Editor/TokBenchCmd.cs:33 TokBenchCmd:Error (string,int)
- #11715 exception InvalidOperationException: Board state invalid after merge TB_r6_k200_E1
  at Assets/__TokBench/Editor/TokBenchCmd.cs:34 TokBenchCmd:Error(String, Int32)
```

It answered ✅:

```
ERRORS_NOW=3
error LevelLoader: level data missing for TB_r6_k200_E2 (x2)
InvalidOperationException: Board state invalid after merge TB_r6_k200_E1
```

**With the raw log**, the agent searched 27 MB of `Editor.log` and answered ❌:

```
ERRORS_NOW=4
LevelLoader: level data missing for TB_r6_k10_E0      ← cleared earlier, not present now
LevelLoader: level data missing for TB_r6_k200_E0
InvalidOperationException: Board state invalid after merge TB_r6_k200_E1
LevelLoader: level data missing for TB_r6_k200_E2
```

The log has no line saying *"the Console was cleared here"*, so an error from before the clear looks just as current
as the others. On the large log the same mistake grows: a raw Opus agent answered `ERRORS_NOW=9`, counting errors
from earlier in the round. The two most common raw answers were "4 instead of 3" (18 runs) and "9 instead of 5"
(17 runs).

### Correct answers

| Log size | AI Console | Raw Editor.log |
|---|---|---|
| Tiny | 24/24 | 24/24 |
| Medium | 24/24 | 1/24 |
| Large | 24/24 | 0/24 |
| **All** | **72/72** | **25/72** |

The raw agents weren't careless. `Editor.log` has no record of the Console being cleared or of an error being fixed,
so errors fixed earlier in the session still look current. Bigger, older logs make it worse.

### Tokens and turns

![Tokens per task by model](images/benchmarks/tokens-by-model.svg)

| | AI Console | Raw Editor.log | Difference |
|---|---|---|---|
| Billed input tokens per task | 299K | 804K | −63% |
| Tokens of new content read | 9.8K | 43.9K | −78% |
| Turns (tool calls) | 4.0 | 8.4 | −52% |
| Output tokens | 1.0K | 3.9K | −73% |

Every model and effort level got cheaper:

| Model | AI Console | Raw | Correct (console / raw) |
|---|---|---|---|
| Haiku | 327K | 936K | 24/24 · 9/24 |
| Sonnet | 273K | 711K | 24/24 · 8/24 |
| Opus | 298K | 764K | 24/24 · 8/24 |

"Billed input tokens" includes the agent's own system prompt and tools, which are resent every turn. That is why
fewer turns save more than a smaller file does.

## 2. Each version got cheaper

![Tokens over versions](images/benchmarks/tokens-over-versions.svg)

In v2.1, `status.txt` started listing the current error lines itself, so an agent usually finishes after one read.
Measured on 24 more runs (3 models × 2 efforts × compile and runtime errors × 2 repeats):

| | v2.0 | v2.1 |
|---|---|---|
| Correct | 48/48 | 24/24 |
| Turns per task | 4.0 | 2.8 |
| Billed input tokens | 300K | 215K (−28%) |
| Tokens of new content read | 9.8K | 11.1K (+13%) |

The catch: the status file is a little longer, so agents read slightly more new text. They still pay less overall,
because each turn they skip resends the whole conversation.

## 3. What reading the error state costs

**Setup.** A real project was driven through 10 rounds (clean, 1/5/20 compile errors, fixes, 10/200/2,000 runtime
errors) × 12 repeats = **120 checks**. Each check measured how many tokens each way of reading costs, using four
tokenizers (`o200k`, `cl100k`, `p50k`, `r50k`). The tokenizers rank the methods the same way, and their counts differ by at most about 20%. The table uses `o200k`. Logs grew from 50 KB to 62 MB.

| Way of reading | Tokens (median) | Times the AI Console's cost (median) |
|---|---|---|
| **AI Console** (`status.txt` + `errors.md` when needed) | **~170** | 1× |
| Last 200 lines of `Editor.log` | ~4,700 | 29× |
| `grep` the log for errors | ~26,000 | 138× |
| Read the whole log | ~8,300,000 | ~39,000× |

![Old errors shown](images/benchmarks/old-errors-shown.svg)

Cheap isn't enough if it's wrong. `grep` and the whole log showed errors that had already been fixed in 118 of 120
checks. The AI Console showed them in none.

## 4. Does the package slow Unity down?

**Setup.** The same game project was opened 3 times with the package installed and 3 times without it (runtime-only
build of the same code), after warm-up launches. Results are medians.

| | Installed | Not installed |
|---|---|---|
| Open the project | 31.2 s | 32.1 s |
| Script reload | 13.4 s | 13.4 s |
| Idle CPU (all cores, %) | 113 | 113 |
| Memory | 3.4 GB | 3.4 GB |
| Threads / handles | +1 / +24 | — |

The difference is within run-to-run noise. In that project, about 10 of the 13 reload seconds come from one of the
project's own packages, not from this one.

## 5. Speed and size

| | |
|---|---|
| A simple command (status, read, select) | ~0.3 s |
| `refresh` with a script compile | ~15 s (Unity's compile time) |
| Enter Play Mode, wait, stop | ~18 s (Unity's own time) |
| Package code | 17,481 C# lines in 78 files |
| Code that ships in your game builds | 1,004 lines (`[Button]`, ULog, `[AgentCommand]`); everything else is Editor-only |
| Tests | 242 passing EditMode tests |

## Test machine

Windows 10, 32 GB RAM, 28 logical CPUs, Unity 6000.1, a mid-size 2D puzzle game project. Agents: Claude Haiku 5.5,
Sonnet 5.5 and Opus 5.5, December 2026.

## Limits of these tests

- One project, one machine, one OS. Other projects and machines will give other absolute numbers; the gaps between
  the methods should hold.
- The agent question was about errors. Other tasks (play-testing, scene edits) weren't benchmarked this way.
- Only Claude models were tested as agents. The files are plain text, so other agents should behave alike, but that
  wasn't measured.

Results from other projects, machines or agents are very welcome: open an issue with your numbers.

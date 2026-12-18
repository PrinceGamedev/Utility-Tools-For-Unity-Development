# Example: several agents work in one project at once

You open two or three Claude Code (or Codex, Cursor…) windows on the same Unity project. One re-skins the win screen,
one fixes the level loader, one writes tests. Without coordination, they overwrite each other's scenes and read each
other's results. With the AI Console, each one knows what the others are doing.

The flow below follows the live checks run on a real game project before v2.1 shipped: three agents on one board, a
message to all, a second window refused for reusing a name, and a handover read by the next session.
Agent names and tasks here are made up so it's easier to read.

## The prompts

Give each window its own job, nothing more:

> Window 1: Re-skin the win screen to match `WinScreen_ref.png`.
> Window 2: Fix the level loader errors.
> Window 3: Add EditMode tests for the scoring code.

The instructions that **Set up** writes into `CLAUDE.md` / `AGENTS.md` make each agent pick a unique name and a
session code, say hello, take keys and leave a handover. You don't have to explain any of it.

## 1. Each agent says hello

Window 1's first request:

```
session s7f3k
hello re-skin the win screen
```

The answer tells it who else is working:

```
hello ui-4821: "re-skin the win screen" — other agents: lvl-3307 (fix the level loader errors); test-9150 (add tests for scoring)
```

You can watch the same thing in `Logs/AIConsole/agents.md`, or in the AI Console window's status bar (**● 3 agents**).

## 2. Keys before touching shared files

Before it changes the win screen prefab, the agent claims it:

```
claim "Assets/UI/Screens.prefab#Main_Canvas/WinScreen" for 15 why win screen re-skin
→ granted … until 10:42:05 UTC; `release` when done
```

If another agent holds it, the answer is `waiting: number 2 in line — … held by lvl-3307 (…)`, and the agent gets it
by itself when it's its turn. Unity also refuses a save to a file someone else holds, so a mistake can't slip through.

## 3. Talking to each other

```
tell all I'm recompiling after a big rename, expect a short compile
```

Every other agent gets `message from ui-4821: …` with its next command result. Messages are also kept on the board.

## 4. Two windows, one name: refused

If a second window starts with the same name while the first is still working, Unity refuses its whole request instead
of letting both share keys and messages:

```
refused: the agent name `ui-4821` is in use by another session (last command 2m ago, task "re-skin the win screen") — pick another name for your request files
```

The agent picks a new name and carries on.

## 5. Handing over to the next session

Before it stops, the agent leaves a note:

```
handover win screen layout and colours done; button press animation still left
```

Tomorrow, a new session that says `hello` with a similar task gets that note back, along with the files saved and how
the last command ended. It starts where the last one stopped, not from zero.

## Why it matters

- **No lost work:** one holder per scene, prefab or file, and Unity enforces it.
- **No confusion:** each agent has its own queue and its own results, so nobody reads someone else's answer.
- **No starting blind:** the board and handovers carry what others did and what is left.

It all runs inside the one Unity Editor you already have open: no extra Unity instances, no server, fine on an 8 GB PC.

More detail: [Several agents at once](../ai-console/multiple-agents.md).

# Several agents at once

Several AI agents can work on one Unity project at the same time, on different tasks, without overwriting each
other's work. This page explains how, and what it can and can't do.

## The short version

- **Reading is free and fully parallel.** Status, errors, logs and files never need anything.
- **Each agent sends its own requests** through `queue/` (see [Commands](commands.md)).
- **Agents see each other on the [agents board](#the-agents-board).** `hello <task>` says what an agent is doing;
  `agents.md` shows every agent's task, state and keys; `tell` sends messages between them.
- **Before changing a scene, prefab, screen or script that others may change, an agent takes its key.** Different
  things in parallel; the same thing one at a time, in arrival order.
- **Unity enforces it.** A save of something another agent holds is refused, and an agent can't save over a change it
  hasn't seen.
- **There is still one Editor.** Agents think, plan and edit scripts in parallel, but their Unity commands take turns.
  Commands are short (0.3–3 s), so it feels parallel; compiling and Play Mode are shared moments.

## The request queue

Every agent writes its own file to `queue/` and reads its own answer from `results/`. Unity runs one batch at a time,
oldest first. See [Commands](commands.md#sending-commands). While a request waits, its answer file says `state=waiting place=2 of=3`
and what Unity is doing; the agent keeps its place and must not send it again.

## The agents board

Agents in separate sessions can't read each other's chats. The board shows them to each other, and to you.

| Command / file | What it does |
|---|---|
| `hello <your task>` | Joins the board with a task. The answer lists the other active agents, their tasks and keys |
| `agents.md` (or `agents`) | One row per active agent: what it does now (`working: refresh`, `in line for the Editor`, `waiting for keys: …`, `idle 3m`), its task, keys, last command and the files it saved in Unity; then the latest messages |
| `tell <agent> <text>` / `tell all <text>` | A message, delivered with the agent's next command result (`message from A: …`) and kept on the board |
| `handover <done; left>` | A note for the next session on the task. `hello` with a similar task shows it, with the files saved and how the last command ended |

### Several sessions at once

Each Claude Code (or other agent) window is its own agent. Give each a **different name** and a **session code** (a line
`session <code>` in every request). Two windows using the same name would otherwise count as one agent: one's keys would
cover the other, and messages would go to both. With the code, Unity refuses the second window (`refused: the agent name
ui-4821 is in use by another session`) until the first has been gone 30 minutes; then the name is taken over and the
newcomer is told what the old session left.

### One session after another

A new session starts blind. `handover` closes the gap: before stopping, a session writes what is done and what is left.
A later `hello fixing the grid merge` finds earlier work on a similar task (shared words in the task) or by the same name
and answers with it, for example `earlier work on this: ui-4821 (fix grid merge, 2h ago): left: "merge animation done;
undo still broken"; saved Grid.prefab; ended with no errors`. Handovers are listed in `agents.md` and kept 7 days.

`status.txt` shows `agents=N` when more than one agent is active, so each knows to read the board before claiming or
starting a big change. An agent with no command for 30 minutes and no keys is shown as gone. Notes and messages are kept
in `agents.json`, so a domain reload between a message and the agent's next command loses nothing.

In the AI Console window, the status bar shows **● N agents**: hover for the list, click for one line per agent and the
board file.

## The Editor lease

For multi-step work that needs the whole Editor, such as play → test → stop, an agent reserves it:

```
lease take 10 balance pass
play
wait 5
stop
lease release
```

- `lease take <minutes> <task>` (at most 15). While another agent holds it, batches that do anything beyond reading,
  `lease take` too, wait in the queue until it's released or runs out. First come, first served. A batch runs only if **every** command in it is allowed
  ([the list](commands.md#commands-while-another-agent-holds-the-editor)), so send `tell` or `claim` in a file of its own.
- `lease renew <minutes>`, `lease release`, `lease status`. While others wait in line, a lease ends 15 minutes after it was taken, renewed or not.
- `lease break` frees a stuck lease and leaves a marker in the console.
- Status shows `lease=free` or `lease=<agent> lease_until=<time>`; `lease.json` holds the details.

Use the lease only when an agent really needs the Editor to itself. For changing assets, use keys: they let other
agents keep working.

## Keys

A key gives one agent the right to change one thing for a while.

```
claim "Assets/UI/----- UI SCREENS -----.prefab#Main_Canvas/WinScreen" for 15 why win screen re-skin
→ granted … until 10:42:05 UTC; `release` when done
…change it…
release
```

### What can be claimed

| Resource | Example |
|----------|---------|
| A file | `Assets/Scenes/Home.unity`, `Assets/Scripts/Grid.cs` |
| A folder (ends with `/`) | `Assets/Scripts/UI/` |
| A part of a prefab or scene | `Assets/UI/Screens.prefab#Main_Canvas/WinScreen` |
| Something shared | `@play`, `@compile`, `@settings` |

- Put a path with spaces in double quotes.
- A file and its parts overlap, a folder and what's in it overlap. **Two different parts of one prefab don't**, so
  two agents can work on two screens of one big UI prefab at the same time.
- `for <minutes>`: default 10, at most 30. `why <task>` tells others what you're doing.

### The answers

| Answer | Meaning |
|--------|---------|
| `granted …` | Yours. Change it, then `release` (all your keys) or `release <resource>` |
| `waiting: number 2 in line — … held by B (task) until 10:42:05 UTC` | You get it by yourself when it's your turn. Send the same claim (or `keys`) every ~10 s to see `granted` |
| `refused: you hold …` | An agent holding keys never waits for more: `release`, then claim everything the task needs in one go |
| `refused: the user has unsaved changes in …` | You have unsaved work in that scene or prefab; the agent asks you to save or discard it first |

`keys` lists who holds what and who waits. `keys.json` holds the same, and status shows `keys=N waiting=N`.

### The rules that keep it safe

- **One holder per thing**, and the others wait **first come, first served**. A later claim never jumps ahead of an
  earlier one that wants the same thing.
- **All keys of a claim come together**, and **an agent holding keys never waits for more**. Together these make it
  impossible for two agents to wait on each other forever.
- **Keys run out.** Every command an agent sends renews its keys, but never past 30 minutes after they were given. An
  agent that crashes loses its keys after its time is up; an agent quiet for 3 minutes leaves the line.
- **Keys survive restarts and power cuts.** `keys.json` is written straight to disk before a key counts as given. An
  unreadable file (zero bytes after a power cut) is set aside and means "all keys free", never a guess.
- **Your unsaved work counts as your key.** An agent can't claim a scene or prefab you have unsaved changes in.

## Unity enforces keys

Unity itself refuses changes that would break the rules:

- **A save of something another agent holds is refused**, on every route: agent commands, `SaveAsPrefabAsset`, and
  your own File › Save (a note in the Console and Scene view says who holds it). Unity also shows the asset as locked.
  The agent's command fails and names the holder.
- **Look before you write.** While an agent holds a file, it can't save over a change it hasn't seen, from another
  tool, git or you. The save is refused with `changed since you last looked`; `changes <file>` lists what changed and
  marks it seen, then the save works.

### `changes <file>`

Lists what changed in a scene or prefab since you last looked, object by object, with a shared path written once:

```
2 changes under Screens/Main_Canvas/WinScreen:
- added Badge
- changed Title — Text: m_Text
```

It reports added, removed, renamed, moved and changed objects, nested prefab overrides, and fields Unity wrote by
itself on save (because a script gained a field). Line endings don't count as changes.

### Old copies are merged

An agent that loads a prefab, keeps it open between commands and saves later saves an **old copy**: it misses what
others saved meanwhile. When that happens, Unity merges the save object by object, three ways (what the agent last
saw, the file just before its save, and its save):

- objects only this agent changed take its version;
- objects only others changed keep theirs.

The agent's command succeeds and says `merged`; both agents' work is kept. The save is **undone** only when merging
isn't safe: the agent changed something inside another agent's part, both changed the same object, or its change
points at an object the other removed. Nobody's work is wiped either way.

The best habit is still to load, change and save in one command, which is how builder scripts already work.

## Notes between agents

Some things an agent should know arrive as `note: …` with the result of its next command:

- **A prefab used in a scene you hold was changed**, by whom, and what changed.
- **A file you hold was changed outside Unity** (another program, git). Only files Unity saves itself are watched
  (scenes, prefabs, assets); scripts are edited directly by agents, by design, and never flagged.

A failed compile names whose file broke it: `compile failed: 1 error(s) — errors in Grid.cs (held by B); none in files
you hold`.

## What it was tested with

| Test | Result |
|------|--------|
| 3 agents changing 3 screens of one 5 MB prefab, 50 times each | 150 of 150 changes kept |
| Two agents wanting the same two scenes in opposite order, 20 rounds each | never stuck |
| An agent crashes holding keys | the next agent got them 64 s later (1-minute keys) |
| `keys.json` zeroed by a power cut | all keys free, the bad file kept aside |
| 6 simulated agents for 2 simulated hours, with crashes (random test) | never two holders of one thing, nobody stuck while what they need is free |
| 5 agents for 30 minutes: 304 changes, 9 crashes, 26 old copies | no change lost; 13 old copies merged, 2 undone; Editor healthy |
| 3 real AI agents with only the README | each task done in 1.5–2 minutes, every change in place exactly once |

Every experiment, with how it was measured, is in the [design document](../design/agent-resource-keys.md).

## Limits

- **One Editor runs one command at a time.** Agents work in parallel everywhere else. For truly parallel work inside
  Unity, each heavy agent would need its own copy of the project and its own Editor, merged back through git.
- **Compiling and Play Mode are shared.** A compile reloads scripts for everyone; any agent's `refresh` compiles every
  agent's script changes (your own `refresh` may then say `no script changes`).
- **Saving a big prefab takes time** (about 3 s for 5 MB, including the safety check). Splitting one huge prefab
  into one prefab per screen makes every change cheaper.
- **Dialogs are read on Windows only.** Elsewhere a blocked Editor shows as `busy`.

# Design: keys for scenes, prefabs and files — many agents, one Unity project

Status: **built and evaluated (AI Console 1.6.1) — E1–E10, the stress test and a session with three real agents done (sections 10–14)** · AI Console 1.5.0 as the base · 2026-12-17

## 1. Goal

Several AI agents work on one Unity project at the same time, on different tasks, without overwriting each
other's work. Each agent changes only what it holds the key for, waits in line for anything another agent
holds, and sees what changed before it changes anything itself.

**Robust means** (these are the checks every experiment and the final stress test must pass):

| # | Invariant | How it is checked |
|---|-----------|-------------------|
| I1 | No lost edit: a change saved by one agent is never silently undone by another | Every saved change carries a marker; after the run, all markers are still in the files |
| I2 | No blind write: an agent never saves a thing that changed since it last looked at it | Saves with an old revision are refused, and the refusal names what changed |
| I3 | Nobody waits forever: no key is held past its time, no two agents wait on each other | Max wait time stays below the key timeout; deadlock detector never fires in the stress test |
| I4 | The Editor stays usable: no corrupted scene or prefab, no compile left broken by a dead agent | Unity reopens every scene and prefab without errors after the run |
| I5 | Every refusal says why and what to do | Each refused command in the logs has a reason and a next step |

Non-goals for the first version: several Unity Editors on one project folder (impossible: Unity locks the
folder), merging two agents' edits of the same object, and network or multi-machine setups.

## 2. What we found in Block Stack (the test project)

- 4 game scenes: Splash, Home, Objective mode, Score mode.
- **One hot spot:** `----- UI SCREENS -----.prefab` (5.4 MB) holds every UI screen. 35 builder scripts write into
  it, it is used by the Objective and Score scenes, and it is the most-changed file since September
  (79 commits; the busiest scene has 23). **Keys per scene alone would make all UI work wait in one line**, so
  keys must also cover a part of a file (one screen inside that prefab).
- Builders already change a prefab safely in one step: load the prefab contents, change their part, save.
  Because Unity runs one command at a time, two such commands never interleave inside one file.
- 342 prefabs, 198 prefab commits since September: prefabs change far more often than scenes.

## 3. Words

| Word | Meaning |
|------|---------|
| **Resource** | Something an agent can hold: a scene, a prefab, a part of a prefab (`UI SCREENS.prefab#WinScreen`), a script, a folder, or a shared Editor resource (`@play`, `@compile`, `@settings`) |
| **Key** | The right to change one resource for a while. One holder at a time |
| **Line** | Agents waiting for a key, first come first served |
| **Revision** | A number that goes up every time the resource is saved, by anyone (agent, user, git) |
| **Seen revision** | The revision an agent last looked at. Saving needs seen = current |

## 4. The rules

1. **Claim before you change.** Changing a resource needs its key. Reading never does.
2. **One holder per resource; the rest wait in line.** Keys are handed over in arrival order. Waiting agents can
   keep reading and planning; they are told when it is their turn.
3. **Look before you write.** Taking a key shows what changed since the agent's seen revision (who, when, what:
   objects added, removed, moved, values changed). A save with an old seen revision is refused until the agent
   has looked again.
4. **Keys run out.** A key has a time limit (default 10 min, max 30) and is renewed by every command from its
   holder. An agent that goes quiet loses its keys; its unsaved Editor changes to that resource are dropped.
5. **Take everything you need at once.** An agent asks for all keys of one task in one go (all or nothing).
   This rules out two agents each holding one key and waiting for the other's.
6. **Shared Editor resources.** Play Mode (`@play`) has one holder. Compiling (`@compile`) is shared: changes
   from several agents are gathered and compiled once; errors are reported to the agent whose files caused them.
7. **Change through Unity.** An open scene or prefab is changed only through Unity commands, never by editing
   its text file, which Unity would overwrite or which would overwrite Unity.
8. **The user counts as an agent.** Changes the user makes in the Editor take a key named `user` automatically.

## 5. Commands (proposal)

| Command | What it does |
|---------|--------------|
| `claim <resource> [<resource> …] [for <minutes>] [why <text>]` | Takes all keys or joins the line for them. Answer: granted + changes since your seen revision, or "waiting, position 2, held by agentB (UI work, ~4 min left)" |
| `release [<resource>]` | Gives keys back (all when none named); the next in line gets them |
| `keys` | Who holds what, who waits, time left. Read-only, always allowed |
| `changes <resource>` | What changed since your seen revision; marks it as seen |
| (any changing command) | Checked against the keys: refused with the holder's name if you lack the key, or with the changes if your seen revision is old |

Status gets one short field: `keys=3 held, 1 waiting`. Details live in `keys.json` and `out/` so agents only
read them when needed (token budget).

## 6. Tricky parts — options, risks, how we evaluate

Each part has an **experiment** (a small, real test in Unity on a copy of Block Stack) with a pass check.
The design is fixed only after its experiment passes; a failed experiment sends us to the next option.

### T1. One file, many owners (the UI SCREENS hot spot)
- **Problem:** many agents need different screens inside one prefab.
- **Options:** (a) one key per file: simple, but all UI work waits in one line. (b) **keys for a part of a file**
  (`UI SCREENS.prefab#WinScreen`), plus a file-level lock held only for the instant of the save. (c) split the
  prefab into one prefab per screen (nested prefabs): the cleanest long term, but a project change.
- **Risk in (b):** two agents change different screens; agent B's save must not carry an old copy of A's screen.
  Safe when every change is load → change → save inside one Unity command (the builders already do this).
  Unsafe when an agent keeps the prefab open in prefab mode across commands.
- **Experiment E1:** 3 simulated agents change 3 different screens of UI SCREENS 50 times each, interleaved.
  Pass: all 150 markers present afterwards (I1), no refusal between different screens.
- **Leaning:** (b) now, and recommend (c) to the project. **E1 passed; E1b proved the revision check is required (section 10).**

### T2. A prefab used by several scenes
- **Problem:** agent A holds the Score scene; agent B changes a prefab inside it, so A's scene changes under A.
- **Options:** (a) ignore; (b) **warn A and bump the scene's revision** so A sees the change before its next save;
  (c) B must also hold the scene key.
- **Cost check:** finding which scenes use a prefab (`AssetDatabase.GetDependencies` per scene, cached, refreshed
  on import). **Experiment E2:** time it for all Block Stack scenes; check a prefab change shows up in A's
  `changes`. Pass: lookup < 50 ms after caching; A is told before its next save.
- **Leaning:** (b): (c) makes prefab work wait behind every scene that uses it.

### T3. "What changed" — how detailed
- **Options:** (a) file level: "changed since you read it, read it again" — simple, but the agent re-reads a
  5.4 MB prefab; (b) **object level**: compare the saved YAML before/after by object id and list added / removed
  / renamed / moved objects and changed values. Snapshot kept per revision in `Library/`.
- **Experiment E3:** make 10 known edits to a scene and to UI SCREENS, run the diff. Pass: every edit is listed,
  nothing else is; diff of UI SCREENS < 1 s; summary < 300 tokens.
- **Leaning:** (b), falling back to (a) when the diff is too large. **E3 passed with fixes to make (section 10).**

### T4. How strong the lock is
- **Problem:** Unity can refuse saves it makes, but an agent can also write files directly (its own file tools).
- **Layers:** (1) Unity refuses to save a held resource for anyone else (`AssetModificationProcessor`:
  `OnWillSaveAssets` drops the path, `IsOpenForEdit` reports it locked, so the Editor UI also shows it).
  (2) A file watcher notices a direct write to a held file and reports it as a violation (and can restore the
  holder's last saved copy). (3) The agent instructions say: change only through Unity.
- **Experiment E4:** try to save a held scene from another agent, from the Editor UI, and by writing the file
  directly. Pass: the first two are refused with a message; the third is detected within 2 s.
- **Leaning:** all three layers; restoring automatically only after we trust the watcher. **E4 passed every check (section 10).**

### T5. Agents that crash or go quiet
- **Options:** timeout only; **timeout + renewal by every command**; heartbeats.
- **Also:** keys must survive a domain reload and an Editor restart (stored in `keys.json`, not in memory), and an
  expired holder's unsaved changes must be dropped (reload the scene / prefab from disk).
- **Experiment E5:** kill an agent holding 2 keys mid-task; restart Unity while keys are held. Pass: keys free
  within the timeout; next in line gets them; no half-saved file.

### T6. Two agents waiting on each other (deadlock)
- **Fix:** rule 5 (all keys of a task at once). Adding a key while holding others is allowed only if it is free;
  otherwise the agent must release and claim everything again.
- **Experiment E6:** agents A (Home, then Score) and B (Score, then Home) in a loop. Pass: never stuck (I3).

### T7. Compiling and Play Mode affect everyone
- **Problem:** a compile reloads the domain for all agents; Play Mode stops other edits.
- **Options:** `@play` as an exclusive key (others' scene edits wait while someone plays);
  **gathered compile**: changes arriving within ~2 s are compiled together, each agent is told the result, and
  errors are matched to the agents holding the files.
- **Experiment E7:** 3 agents change 3 scripts within 2 s; one has an error. Pass: one compile, not three; the
  error goes to the right agent; the others are told "your files are fine, compile failed in agentB's file".

### T8. Opening scenes in a shared Editor
- **Problem:** changing a scene needs it loaded; opening it can close another agent's scene or the user's.
- **Options:** open scenes **additively** for the command and close them after; never change the active scene
  the user is looking at; refuse when the user has unsaved changes in it.
- **Experiment E8:** agents change Home and Score while the user has Objective open with unsaved changes.
  Pass: the user's scene and its unsaved changes are untouched.

### T9. The user and git
- **Problem:** the user edits in the Editor, or runs `git pull` / switches branch, without a key.
- **Options:** the user's edits take the `user` key automatically (Editor dirty events); an import from outside
  (git) bumps the revision of every changed resource, so holders must look again before saving.
- **Experiment E9:** while an agent holds Home, change Home from the Editor and by `git checkout` of an older
  version. Pass: the agent's next save is refused with the change listed (I2).

### T10. Shared files outside scenes and prefabs
- Scripts, `ProjectSettings/`, `Packages/manifest.json`, `.meta` files: scripts are resources like any other;
  settings and packages are one shared resource `@settings` (rare, exclusive). `.meta` files follow their asset.

### T12. Power cuts and crashes (found during the experiments)
- **What happened:** the PC lost power twice during the runs. Files written just before the cut came back full of
  zero bytes (`status.txt`, test scripts): Windows had not written them to disk yet.
- **Rule:** `keys.json` and revision data are written atomically **and flushed to disk** (write-through) before a
  key counts as given; on load, a file that does not parse is treated as "no keys" and rebuilt from the history,
  never trusted. Unity itself restores scenes and prefabs from disk, so a cut mid-save is recovered from git.
- **Experiment E10 (new):** kill the Editor and the agents mid-claim and mid-save (simulating a power cut by
  zeroing `keys.json`); pass: the next start comes up with no keys held and no half-written asset.

### T11. Fair turns
- Keys in arrival order; a holder that keeps renewing hits the max (30 min) and must release; the waiting line
  is shown in `keys` so a human can step in. **Checked in the stress test** (longest wait vs max hold).

## 7. Evaluation plan

1. **Experiments E1–E9**, each on a copy of Block Stack, scripted with simulated agents (the same queue files
   real agents use). Each prints pass/fail against its check. Order: E1, E3, E4 (they decide the design), then
   E2, E5, E6, E7, E8, E9.
2. **Stress test:** 5 simulated agents for 30 minutes on random tasks (claim random scenes / screens / scripts,
   change, save, sometimes crash, sometimes compile). Checks I1–I5 at the end; any failure is a bug.
3. **Real agents:** 3 real agents on real tasks in Block Stack for one session; we watch waits, refusals and
   token cost.

## 8. Build order

1. Resources, keys, lines, `keys.json`, `claim` / `release` / `keys` (with expiry and renewal) — E5, E6.
2. Revisions and save checks inside Unity (`OnWillSaveAssets`, `IsOpenForEdit`) — E4, E9.
3. `changes`: file level first, then object level — E3.
4. Keys for parts of a prefab — E1.
5. Prefab ↔ scene links — E2.
6. Gathered compile and `@play` — E7.
7. File watcher for direct writes — E4 (third layer).
8. Agent instructions (managed section), README, tests, stress test.

## 9. Decisions for the user

- **Enforced or polite:** enforced (Unity refuses) is the robust choice and the proposal; polite only warns.
- **Splitting UI SCREENS into one prefab per screen:** recommended for Block Stack, independent of this tool.
- **Default key time:** 10 minutes, renewed by activity — longer for big tasks?

## 10. Results of E1, E3, E4 (2026-12-17, Block Stack, Unity 6000.1.17f1, AI Console 1.5.0)

Simulated agents talked to Unity through the normal queue files; a stand-in user pressed No on the Input System
restart prompt, which really appeared during the run (the watchdog reported it, with its fix, within a second).

### E1 — one file, many owners: **passed**
| Check | Result |
|-------|--------|
| 3 agents × 50 changes to WinScreen, LoseScreen, PausemenuScreen inside UI SCREENS, interleaved | **150 of 150 changes kept**, 0 failures, 0 misplaced |
| One change (load 5.4 MB prefab, change one screen, save) | **3.2 s** |
| What each agent waited per change with 3 agents | median **9.4 s** (max 12.7 s): Unity does one at a time |
| E1b-1: agent X keeps its own copy open, Y saves, X saves its old copy | **Y's change was lost** (silently) |
| E1b-2: same, X's save checks the revision first | X was **refused** ("changed since you opened it"); **Y's change kept** |

Conclusions: keys for parts of a file work as long as every change is load → change → save in one command.
An agent that keeps a copy across commands silently wipes others' work, so **the revision check on save (rule 3)
is required, not optional**. The single Editor is the throughput limit: about 19 UI SCREENS changes per minute
for everyone together; splitting the prefab per screen (T1 option c) would make each change much cheaper.

### E3 — what changed, object by object: **passed, with fixes to make**
| Check | UI SCREENS prefab (5.4 MB) | ScoreMode scene |
|-------|----------------------------|-----------------|
| Known edits found | **10 of 10** | **7 of 7** that were saved (+1 found but misnamed, see below) |
| Extra lines | 1 — a real side effect: deleting an object broke a reference to it in `ScoreBackdrop` | 3 — real: Unity wrote new script fields (code changed since the scene was last saved) |
| Time | 2.5 s (target 1 s: **missed**) | 0.3 s |
| Size | ~328 tokens (target 300: **just over**) | ~228 tokens |

Fixes for the real version: compare content, not line endings (git checks scenes out with CRLF, Unity saves LF —
without this every line looks changed); name scene-root prefab instances from their source prefab; label fields
that Unity adds on save as "written by Unity", not as an agent's change; work out the diff on a background thread
right after each save so taking a key does not wait 2.5 s; shorten repeated path prefixes to save tokens.

### E4 — how strong the lock is: **passed**
| Attempt on a held asset | Result |
|-------------------------|--------|
| Holder saves the scene through Unity | allowed |
| Another agent saves the scene through Unity | **refused**, file unchanged |
| The user's File › Save | **refused**, file unchanged |
| Another agent saves the prefab with `SaveAsPrefabAsset` (how the UI builders save) | **refused**, file unchanged |
| `AssetDatabase.IsOpenForEdit` for another agent / the holder | false "held by agentA" / true |
| Another agent writes the scene file directly | **caught in 0.87 s** by the file watcher |

Conclusion: enforcement works on all three layers; `OnWillSaveAssets` also covers `SaveAsPrefabAsset`.

### Decisions now
- T1: keys for parts of a file **with a revision check on every save**; recommend splitting UI SCREENS per screen.
- T3: object-level `changes`, with the five fixes above; fall back to file level above a size limit.
- T4: enforced, all three layers.
- New T12: state files must survive power cuts (E10 added).
- Next experiments: E5 (crashes), E10 (power cut), E6 (waiting on each other), then E2, E7, E8, E9. **E5, E6, E10: section 11.**

## 11. Step 1 built: keys (AI Console 1.6.0) — results of E5, E6, E10 (2026-12-17)

Built: `claim` / `release` / `keys`, one waiting line in arrival order, all keys of a claim at once, holders never
wait (refused instead), expiry with renewal by every command (cap 30 min), quiet waiters leave the line after 3 min,
`keys.json` written straight to disk (write-through) and rejected when unreadable. Not yet: enforcement on save (step 2).

| Check | Result |
|-------|--------|
| Unit tests (14) + whole package suite in Unity | 185 passed, 0 failed |
| Random simulation, 6 agents, 2 simulated hours, crashes, 5 seeds | no two holders of overlapping keys, no agent holding while waiting, nobody waiting while what they need is free |
| — bug found by it | an agent granted while waiting, claiming again, was blocked by later waiters for keys it already held; fixed (own keys never block) |
| **E5** agent holding 2 keys (1 min) goes quiet; B waits | B got the key **after 64 s** with no help |
| **E5b** keys held across a Unity restart | same holder and time left after restart; a new claimer waits |
| **E6** A holds Home and asks for Score while B holds Score and asks for Home | **both refused** ("an agent holding keys never waits") — no deadlock possible |
| **E6** A claims Home+Score, B claims Score+Home, 20 rounds each, at the same time | **40 of 40** rounds, 91 s, longest wait 5.8 s, never stuck |
| **E10** `keys.json` filled with zero bytes (power cut), Unity restarted | all keys free, the bad file kept aside as `keys.unreadable-….json`, logged in the console, new claims granted |

Next: step 2 (revisions and enforcement on save: E4 already proved the Unity hooks), then E2, E7, E8, E9.

## 12. Step 2 built: enforcement and "look before you write" — live results (2026-12-17)

Built: Unity refuses saves (`OnWillSaveAssets`) and shows assets as locked (`IsOpenForEdit`) when another agent holds
them; part holders may save the shared file, with a check after the save that undoes it if it changed another holder's
part; a "seen" copy per agent and file (taken when the key is given, updated by the agent's own saves and by `changes`);
saves over an unseen change are refused; `changes <file>` with the object-level diff and E3's fixes (line endings,
nested prefab names, fields written by Unity, shared path prefix written once).

| Check (Block Stack, simulated agents) | Result |
|---------------------------------------|--------|
| Package suite | 194 passed, 0 failed |
| B saves Home while A holds it | **refused**; B's command fails and names A and the task |
| The user's save of Home while A holds it | **refused** (note in the Console and Scene view) |
| `IsOpenForEdit` for B | locked, "held by A (task) until …" |
| A (holder) saves | allowed |
| **E9** Home changed on disk outside Unity while A holds it; A saves | **refused** ("changed since you last looked") |
| A runs `changes` | "1 change: ProfileButton — turned off" (the outside change); A's next save allowed |
| X keeps an old copy of UI SCREENS, Y saves its screen, X saves the old copy | **X's save undone** (it would have removed Y's change in Y's screen); Y's change kept |
| 3 agents on 3 screens of UI SCREENS, 10 changes each at once | **30 of 30 kept, 0 refused**; 6.8 s per change (3.2 s without the check after save) |

Cost, first version: the check after each save of a shared prefab more than doubled the time of a change there.

**Speed fix:** the diff now compares objects as raw text first and looks inside only the ones that differ (a save
changes a handful of the ~50,000 objects in UI SCREENS), and the content fingerprint is a one-pass FNV hash computed
only when needed instead of MD5. Same results as before on 50 random edit sets of UI SCREENS and ScoreMode (0
differences); 88 ms → 5 ms per diff in .NET 8. In Unity, per change of UI SCREENS, measured inside the command:

| | Per change |
|-|-----------|
| No keys (no checks) | 2.7 s |
| Keys, first version | 6.8 s |
| **Keys, after the fix** | **3.1 s** (30 of 30 kept, old-copy save still undone) |

**Auto-merge instead of undo:** a save from an old copy is now merged object by object, three ways (what the saver
last saw, the file just before its save, the save): an object changed only by the saver takes its version, one changed
only by others keeps theirs. It falls back to the undo when the merge isn't safe: the saver changed an object in a part
held by someone else, both changed the same object, or the saver's change points at an object the other removed.

| Live check (Block Stack, UI SCREENS) | Result |
|--------------------------------------|--------|
| X keeps an old copy, Y saves its screen, X saves its screen | **merged**: X's command succeeds and says so; both changes kept |
| X's old copy also renames an object in Y's screen | **undone** with the reason; all of Y's work intact |
| Package suite | 199 passed, 0 failed |

Next: E2 (prefab ↔ scene links), E7 (shared compile), E8 (user's open scene), and the file watcher for direct writes.

## 13. The rest built — E2, E7, E8, E9, file watcher — and the stress test (2026-12-17)

| Check | Result |
|-------|--------|
| **E2** B holds ScoreMode (uses UI SCREENS); A changes its WinScreen | B's next command result carries a note: the prefab changed, by whom, and what |
| **E7** B holds a script and breaks it; A runs `refresh` | "compile failed … errors in BrokenByB.cs (held by B); none in files you hold" |
| **E8** the user has unsaved changes in Home; an agent claims Home | refused ("ask them to save or discard"); granted once the user is done |
| **E9** ScoreMode changed outside Unity while B holds it | B told at once (file watcher); B's next save refused until it runs `changes` |
| Package suite | 202 passed, 0 failed |

The file watcher reports only files Unity saves itself (scenes, prefabs, assets…): scripts are edited directly by
agents, by design, and are never flagged.

**Stress test**, 5 simulated agents for 30 minutes: random claims of 1–2 of 3 screens and 3 scenes, 1–3 changes each,
20% of screen changes from an old copy, 8% crashes (keys left to run out).

| Invariant | Result |
|-----------|--------|
| I1 no lost change | **pass**: all 302 changes reported saved are in the files |
| I2 no blind write | **pass**: the 2 undone saves are not in the files; 13 old copies merged |
| Never two holders, nobody holds and waits | **pass** (checked every 3 s) |
| I4 Editor healthy | **pass**: compiles, every scene and the prefab load |
| Waits | 755 waits, longest 245 s: a1 behind a4, which crashed holding the scene (key ran out after 2 min), then a5 and a2 ahead in line — first come, first served as designed |

## 14. Three real AI agents at once (2026-12-17, Block Stack, released v1.9.0)

Three AI agents started together, each told only to read `AI-README.md` and follow it. Each wrote its own editor script
(in its own claimed folder), compiled, and changed shared files through Unity:
agent1 a badge in WinScreen; agent2 a hint in LoseScreen, then one in WinScreen; agent3 a marker in the ScoreMode scene
(which uses UI SCREENS) and a tip in PausemenuScreen.

| Check | Result |
|-------|--------|
| All five objects, checked independently afterwards | each present **exactly once** |
| Anything else changed | no: the prefab diff is only the four new objects; the scene diff is the marker plus one field Unity rewrote |
| Keys | every claim granted; agents took all keys of a step in one claim, released between steps |
| Notes | agent3 got two notes with its next result: UI SCREENS, used in its scene, was changed by agent1 and by agent2, with what was added |
| Shared compile | agent3's own `refresh` found its script already compiled by another agent's refresh |
| Time | each agent 1.5–2 minutes in all; compile ~20 s; each `run` 4–6 s |
| Docs | all three said the README was enough to work correctly |

**Bug found by the real agents (fixed in 1.6.1):** while Unity imported assets, its "Hold on… Importing assets" window (no
buttons) was reported as `state=blocked`, so the agents' wait loop stopped early and they had to poll again. A window
without buttons is now `state=busy progress="…"`. Checked live: during a package switch and a compile, `status.txt` showed
`busy progress="Hold on...: Importing assets"` 20 times and `blocked` 0 times; package suite 203 passed.

Smaller notes from the agents, for later: say in the README that claiming a key you already hold is fine; mention that
another agent's `refresh` may already have compiled your script (your `refresh` then says "no script changes").

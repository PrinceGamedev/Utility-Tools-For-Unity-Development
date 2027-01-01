# Changelog

All notable changes to this package are documented here. Both the package and each feature follow
[Semantic Versioning](https://semver.org/) — see [VERSIONING.md](VERSIONING.md).

`## [x.y.z]` is the **package** release you install. Inside each release, `### Feature x.y.z` is that
**feature's** own version; features not listed are unchanged.

## [Unreleased]

### Agent Workflow 1.0.0
**New: teach agents how you work once, for every project.** Commands, agents and rules for Claude Code, installed into `.claude/` from
**Project Settings › Utility Tools › Agent Workflow** or with `run workflow.setup`. See [Agent workflow](Documentation~/agent-workflow.md).
- Commands `/project-setup`, `/mockup`, `/animation-lab`, `/particle-lab`, `/ui-setup`, `/new-feature`, `/phone-check`, `/review-work` and `/team-review`; agents by area (below).
- Designs, motions and particles are chosen on a browser page with the game's own art: several versions, slow motion, every state and screen shape, ratings.
- **What was picked is built from its data, not written again in C#.** `run ui.build` makes a screen as a prefab with every state and moment, `run motion.build` the motion for things that exist already. The new `MotionPlayer`
  gives them to **DOTween**, which plays every animation; particles are drawn with the page's own formulas, in any canvas and in the world. Without DOTween or Unity UI the Console and the commands say what to install. `run ui.shot` and `film.py compare` prove it against the page.
- **A screen's logic is written once, in C#.** A preview page runs the same file as Unity (`IScreen`), turned into JavaScript on your computer by Unity's own C# compiler. What can't be exactly the same is refused with its line.
- **Game tests no longer fail because of a popup the game opens by itself.** `unity.py tests` begins when the start button can be tapped, takes known popups away and stops at once at an unknown one. It doesn't repeat a test that passed while nothing it
  touches changed, allows one run per agent, leaves other agents' games alone and restores the save a killed run left changed.
- From a game's own working rules: how to ask the artist for a whole screen (an export list that says which layers stay separate, and why), a move is worked out to its end before it is shown, one page for each system.
- **Only one way of working (mandatory).** Where the workflow is installed, the section in `CLAUDE.md` and `AGENTS.md` says so: no other skills, plugins or agents for planning, building, design, motion, tests and review, unless you name one.
  `finish.py` finds the ones that were used, and those that lie in the project; `/project-setup` moves what they know about the game before it proposes to remove them.
- A library of motion, particle and UI pieces and of rated chains, `.claude/library/`. Every rating makes it better: chains are ranked, improvements are explained, weak ones are dropped. A project keeps what it learned in one file,
  and `lib.py merge` takes that file into the package for everybody.
- Agents get only the tools they need and one page with every command, so they start with far less to read.
- `/phone-check` measures frames, hitches, each marked effect, errors, memory and heat on an Android phone, without anything in the game.
- Rules for team work, testing, review and UI: work is checked piece by piece, an agent stops after 2 failed tries and the lead takes over, and big work is reviewed by an agent that isn't told how it was made.
- Every piece of work is rated by whoever checked it. The report shows each agent by area, what to improve, who to reuse and who to replace.
- Files you edited or already had are never overwritten or deleted.
- **One developer for each role, on Opus.** Gameplay, events, data, ui, motion and performance each have one agent that builds a whole piece alone; several screens at once → the same role several times. A new screen gets one fresh review and one repair.
  A lead with seniors and juniors was built too, measured, and dropped: 2.4 times the cost and almost twice the time for the same result.
- **One folder for each area,** with rules, checks, and what this game taught it. Gameplay, events, data and performance now have rules from real bugs. What only one game has, such as its board, is a part of its own there.
- **Every job teaches its area.** `areas.py` writes what was corrected or found into that area's `learned.md`, refuses a rule that exists already and asks for a check instead, proposes a new area when work fits none, and shows the corrections per
  job. `finish.py` stays open while a correction taught nothing.
- **One index, read first by every session and agent** (`workflow/README.md`): what there is and at which moment to use it, from the library's moments to the last check. In a real job of 16 popups the library was used 0 times,
  because the list of tools said what exists but not when to use it.
- **Only the lead asks you about Unity dialogs.** `unity.py dialogs` tells it as soon as one opens; its agents keep waiting and go on by themselves after your answer. Before, an agent was told to "ask the person", which it can't.
- **One wait instead of many:** `unity.py send` and `unity.py until` end once, with the answer or with why there is none (a dialog, Unity closed, nothing happened for 10 minutes). In that job 324 commands only asked whether Unity was done.
- **One shared test run in the game:** builders register their game tests as small files, `unity.py tests` plays them one after another, puts the save back each time, and never runs a test outside the game.
- **`finish.py` decides when a job is done:** no command left running, Unity free, every agent rated, motion looked up in the library.
- **`job_time.py`:** the whole time of a job by the clock, with waiting for the person and nights apart, and what everybody did: think, test, build, review.
- For screens: `psd.py` lists every layer of a PSD with its hidden states, text sizes and effects; `measure.py same` says how far each part sits off; `scene_diff.py` names the objects a rebuild lost.
- At most 3 agents share one Editor. Six had waited 7 hours together, while Unity worked 2.
- **The written rules are measured before you see a page.** `film.py check` finds a shine nobody asked for, starbursts, growing rings, outlined stars, the same burst in every moment, light with a square edge, effects over numbers, and
  parts a little off the middle, on a phone, a tall phone and a tablet. In one day four corrections had been rules already.
- **An old page made by hand is moved onto the kit** by the next job that works on it, with its marks. Two jobs had gone on with such pages, so no rule could be checked and nothing was learned.
- **The library learns from your words.** "I really like the C animation but …" is enough; `lib.py remember` keeps what was liked or rejected without a page. New moment `idle` for light that is always on, with first pieces from a real game.
- **Marks and a Send button.** Drag a box on any page, write, press Send: the waiting agent is told (`marks.py`). The page's server stays up and comes back at the same address.
- **UI Marks for Unity** (Tools › Utility Tools › UI Marks): the same on the real game screen, on a picture or live with a short clip. One format for both, kept in git; answered marks are never lost. Marks of the older tool are taken over.
- **`run ui.check`:** centring and what leaves the screen, for every built screen, on a phone, a tall phone and a tablet.
- **What repeated:** `repeats.py`, shown by `finish.py`, lists what you had to say or an agent had to run again and again, and what would end it.
- `job_time.py` and `finish.py` no longer count a library lookup that failed.

### AI Console 1.9.0
- **New panel, Who is using Unity:** who works now and how far it is, who is next, how the last tests ended, in colours. Also with one agent. Switch it with **Who Is Next** in the side bar.
- New command `reach <button>`: waits until a finger would really hit it in the running game, or names what lies over it.
- **The first command in a new project is no longer lost.** The folder for requests did not exist yet, and the command in `CLAUDE.md` did not make it, so an agent waited for nothing.
Faults found in a day of real use: three agents, one Editor, 171 requests. Each was reproduced in Unity before it was fixed.
- **A remembered dialog answer is kept to its case.** Given in an agent's development build, it answers only agents' development builds; their release builds and the builds you start still ask. Agents offer it the first time
  (one dialog had come 8 times without that), and press with `unity.py answer`.
- **New: the trace.** `Logs/AIConsole/trace/` has one text file per Unity session. Every request shows what the agent called and how Unity
  reacted: how long it waited and why (another request, a lease, a dialog, a compile, a reload…), and what each command's time went to.
  It also lists every compile, reload, import, test run and build. Causes come from Unity's own events; what they don't explain is marked `not-known`.
- **`lease take` waits in line.** Sent alone while another agent held the Editor it was refused, so its agent had to ask again and again, and whoever asked in between went first: one waited 45 minutes. Now it is answered when it is
  your turn. While others wait, a lease ends 15 minutes after it was taken, however often it is renewed.
- **A waiting request says so.** Its answer file has `state=waiting place=2 of=3` and why, until Unity takes it.
- **Scripts saved while the game runs load after it.** Loaded into the running game they empty every static field, and most games hang. While agents work, the Console holds them back until `stop`, which then waits until they are
  loaded; `refresh` is refused during that time. Off: Project Settings › AI Console › Load scripts after Play Mode.
- **`play` no longer fails after 2 minutes when a script was saved while the game started.** It waited for a compile that could only come after the game: 10 times in one day. It answers at once, and names a changed script when Unity
  stopped the game because of one.
- **New command `times`:** where the time went, by area, command and agent, with the slowest commands, the waits, possible loops and a Unity session
  that has become slow.
- **The answer after a compile shows the lease and the queue.** Both were read from disk only after the answer was written,
  so an agent holding the lease read that it was free.
- **"Compiling Scripts" is `busy`, not `blocked`.** Unity's progress windows are recognised by their progress bar. Before, one
  with a Cancel button counted as a question, and an agent allowed to answer dialogs could have cancelled a compile.
- **`test` answers when Unity's test runner is really finished**, clean-up included. `play` right after a test run logged
  errors, or was ended by the clean-up.
- **Settings are right from the moment Unity starts.** Until scripts were next compiled, every setting had its default. So a
  dialog open at startup (the Input System's "enable the backends?") was never answered: agents were told answering is off, and
  remembered answers were not used. Existing settings files get the missing script link once; commit that one-line change.
- **`status.txt` is written soon after Unity starts**, also when Unity stays in the background.
- **Messages get through while another agent works.** `tell`, `claim`, `release`, `keys`, `changes`, `agents`, `hello`,
  `handover`, `status` and `lease renew|release|status` are answered between the commands of a running request, and Unity gets a
  turn after every slow command. One command that runs for minutes still blocks everything.
- **The guide for agents lists every command that runs during another agent's lease.** It left out `tell`, `claim` and others, so
  agents didn't try them. The list now comes from the code.
- **`run` and `call` add the warnings and errors the method logged**: `ok — logged warning: stop Play Mode first`.
- **`history.jsonl` keeps times**: when a request was written, picked up and answered, and the seconds of each command.
- **Nothing is left behind by a script reload.** The console window created a font (with a 1 MB texture) and the `test` command an
  API object on every reload. The window now uses the Editor's own monospace font.
- **Agents read only the part of a doc they need.** The managed section (now v12) tells them to list the headings of a large
  `.md` first, then read the matching sections. This also covers "read the UI rules first", so every project works the same.
  It adds about 100 tokens to the section. `AI-README.md` now has real headings, so it can be read that way too.

### AI Console 1.8.0
Three weak spots found by comparing the AI Console with other ways of driving Unity.
- **A command that throws says where.** `run <id>` (and `call`) now answers
  `failed: NullReferenceException: … (Assets/Editor/Levels.cs:12 Levels.Reset)`, and names the root cause of a wrapped
  exception. The exception is also logged, so it is in `errors.md` and `session.jsonl` with its frames. Before, only
  the message was reported, and nothing was logged. A command that throws on purpose now shows as an error too.
- **Short answers when all is well.** The answer starts with just `state=done` and ends `status: state=ok mode=edit`,
  plus warnings, queue, lease, keys and agents only when there are any. `status.txt` keeps every field, and an answer
  with errors is as detailed as before. Scripts that read `last_id` or `errors=0` from an ok answer should read
  `status.txt`.
- **`screenshot game` includes the UI in Edit Mode**, at the Game view's resolution and without changing the open
  scene. When it can't (no Game view open, or a size was given), the answer says why and what to do.

## [2.1.0] - 2026-12-18

### AI Console 1.7.0
**Agents see each other.** Agents in separate sessions couldn't read each other's chats, so each guessed what the others
were doing. The new agents board shows them to each other, and to you.
- **`hello <your task>`** joins the board. The answer lists the other active agents, their tasks and keys. It warns when
  the agent name was just used by another session with a different task.
- **`agents.md`** (or `agents`): one row per active agent — what it does now (`working: refresh`, `in line for the Editor`,
  `waiting for keys: …`, `idle 3m`), its task, keys, last command and the files it saved in Unity — then the latest
  messages. `status.txt` shows `agents=N` when more than one agent is active.
- **`tell <agent|all> <text>`** sends a message, delivered with the agent's next command result and kept on the board.
- Notes for agents (a prefab used in your scene changed, a file you hold changed outside Unity) are now kept on disk in
  `agents.json`, so a domain reload before the agent's next command no longer loses them.
- **Errors come to the agent.** When something is wrong, `status.txt` lists up to 5 compile errors and the 3 newest error
  groups on short lines under the status line, and says how many more are in `errors.md`. Every command answer ends with
  the status, so after `refresh` an agent sees what broke without reading another file (one step less per fix).
- **Several sessions on one project.** Each session picks its own agent name and a session code (a line `session <code>` in
  every request). If another session still uses the name, Unity refuses the request instead of letting the two share
  keys, messages and a board row; a name gone for 30 minutes is taken over. The examples no longer use one shared name.
- **Handover between sessions.** `handover <done; left>` leaves a note for the next session. `hello` with a similar task
  shows earlier work: the note, files saved and how the last command ended. Kept 7 days and listed in `agents.md`.
- The AI Console window's status bar shows **● N agents**: hover for the list, click for one line per agent.
- The managed section in agent files (v11) tells agents to pick a unique name and session code, start with `hello` and
  end with `handover`; run **Set up** to update it.

## [2.0.1] - 2026-12-18

### AI Console 1.6.2
Found by a token benchmark (120 checks in Unity, 144 agent runs).
- **`errors.md` lists every compile error.** It used to stop at "Groups in errors.md" (10 by default), so with 20
  compile errors an agent saw only the first 10 (the heading still said 20). Every compile error must be fixed before
  anything runs, so all of them are now listed, up to 200; past that, a last line says how many more there are and
  where to find them (`session.jsonl`, `"k":"compile-error"`). "Groups in errors.md" now limits runtime error groups only.

## [2.0.0] - 2026-12-17

**Breaking: the package has a new ID.** It was `com.gameyogi.utilitytools`; it is now **`com.utilitytools.core`**, and the
author is "Utility Tools contributors". No feature changed, so every feature keeps its version.

To upgrade, in your project's `Packages/manifest.json` rename the key and point it at the new tag (also in
`"testables"`, if you list the package there):

```json
"com.utilitytools.core": "https://github.com/PrinceGamedev/Utility-Tools-For-Unity-Development.git#v2.0.0"
```

Unity re-resolves the package; settings in `ProjectSettings/`, scripts using `UtilityTools` namespaces, and the managed
section in agent files keep working unchanged.

## [1.9.1] - 2026-12-17

### AI Console 1.6.1
Found by the first session with three real AI agents working at once.
- **Unity's progress window is "busy", not "blocked".** While Unity imported assets, its "Hold on… Importing assets"
  window was reported as `state=blocked` (a dialog with no buttons), so the agents' wait loop stopped early and they had
  to poll again. A window without buttons is now reported as `state=busy progress="…"`: it closes by itself, agents keep
  waiting, and it no longer counts as a dialog that keeps coming back.

## [1.9.0] - 2026-12-17

### AI Console 1.6.0
Step 1 of the multi-agent design (`Documentation~/design/agent-resource-keys.md`): keys, so several agents can change one
project without overwriting each other.
- **`claim`, `release`, `keys`.** An agent takes the key of a scene, prefab, part of a prefab (`file#Path`), script,
  folder or shared resource (`@play`) before changing it. One holder per key; a file overlaps its parts, two parts of one
  prefab do not, so two agents can work on two screens of one prefab at once.
- **A fair line.** Others wait first come, first served, and get the keys by themselves when it is their turn; a claim
  takes all its keys together.
- **No deadlock.** An agent holding keys is refused instead of waiting for more, so two agents can never wait on each
  other. A random test of 6 agents for 2 hours (with crashes) checks it, and that nobody waits while what they need is free.
- **Keys run out.** Default 10 minutes, renewed by every command of the holder, never past 30; a quiet waiter leaves the
  line after 3 minutes. A crashed agent can't block the team.
- **Power cuts.** `keys.json` is written straight to disk before a key counts as given; an unreadable file (zero bytes
  after a cut, broken JSON) is moved aside and means "all keys free", never a guess at who held what.
- **Unity enforces keys (step 2).** A save of what another agent holds is refused on every route (agent commands,
  `SaveAsPrefabAsset`, the user's File › Save), and Unity shows the asset as locked. Two agents holding two parts of one
  prefab may both save it. A save made from an old copy is **merged** object by object with what others saved meanwhile
  (three-way: what the saver last saw, the file now, the save), so both agents' work is kept; it is undone only when the
  merge isn't safe (the same object changed by both, a change inside the other's part, a link to an object the other
  removed). Nobody's work is wiped either way.
- **Look before you write.** While an agent holds a file, a save over a change it has not seen (git, another tool, the
  user) is refused. `changes <file>` lists what changed since it last looked, object by object (added, removed,
  renamed, moved, changed, nested prefab overrides, fields Unity added on save), with shared paths written once.
- **Coordination.** Notes for an agent arrive with its next command's result: a prefab used in a scene it holds was
  changed (with what changed), or a file it holds was changed outside Unity (a file watcher; scripts, which agents
  edit directly, are left alone). A failed compile names the agent whose file broke it. The user's unsaved scene or
  prefab counts as the user's key: agents can't claim it until it is saved or discarded.
- **Stress test.** 5 simulated agents for 30 minutes on Block Stack (304 changes, 9 crashes, 26 saves from old copies:
  13 merged, 2 undone): no change lost, no refused change written, never two holders of one thing, Editor healthy.
- Status shows `keys=N waiting=N`. Agent section v8.

## [1.8.0] - 2026-12-17

### AI Console 1.5.0
Found by chasing stalls where Unity stopped picking up commands for minutes: a dialog box (here a package asking
to restart the Editor) stops the whole Editor until someone answers it, and nobody sees it while Unity is in the
background. Agents waited without knowing why.
- **Watchdog.** A thread outside the main loop notices within about a second when the Editor stops ticking.
  `status.txt` then says `state=blocked` with the dialog's title, text and buttons, or `state=busy` when no
  dialog is open (a long import, build or command). The real status comes back as soon as the Editor runs again.
  Reading dialogs works on Windows; elsewhere a blocked Editor shows as `busy`.
- **Answering a dialog.** With Project Settings › Utility Tools › AI Console › Let agents answer dialogs on (off
  by default), an agent presses the button the user chose by writing its label to `dialog.txt`; the outcome is in
  `dialog-result.txt`. An answer written while no dialog is open is discarded, so it can never press a later
  dialog's button.
- **Dialogs that keep coming back.** Each dialog is counted across sessions (`seen=` in the status). From the
  second time, agents suggest fixing its cause for good; for dialogs known to repeat, the status carries the fix
  (`fix=`), starting with the Input System package's restart prompt. If the user would rather not fix it, the
  agent adds a line `remember` to its answer: from then on Unity gives that answer by itself and logs it. These
  remembered answers are saved in the project settings, so the team shares them, and are listed in Project
  Settings with a Forget button.
- **Agent section v6.** The wait loop stops as soon as Unity is blocked and prints why. Agents are told to show
  the user the dialog and to press a button only when the user chose it.

## [1.7.0] - 2026-12-16

### AI Console 1.4.0
Found by timing a real project: the agent instructions pointed everyone at the one shared `commands.txt`, and two
agents writing it 50 ms apart lost a batch without any error.
- **Answers no longer get stuck at `running`.** When an agent read `results.txt` (or its `results/` file) at the same
  moment Unity wrote the final answer, Windows refused the swap, Unity logged one warning and gave up. The batch was
  finished, but the file said `state=running` for good and the agent waited until its own timeout (minutes, in
  measurements). Unity now retries the swap for up to 0.4 s and, if it still fails, retries the final answer on every
  poll until it is written.
- **Queue first.** The agent instruction section (v5) now tells agents to write their own `queue/<agent>_<n>.txt`
  and to read `results/<same name>`. `commands.txt` still works, for one agent at a time.
- **Faster waiting.** The wait loops in the section and in `AI-README.md` poll every 0.2 s instead of every
  second. A command takes about 0.3 s in Unity; the old loop added half a second on average.
- **Smaller section.** The section is about 40% shorter. Logging and tag guidance moved to `AI-README.md`, which
  agents read only when they need it. A test keeps the section under its size budget.
- **`call <Type.Method>`** runs a static method without parameters in the project's own code. Scripts that used a
  private bridge file can now go through the queue and the Editor lease, so they no longer collide with other agents.
  Off by default (Project Settings › Utility Tools › AI Console › Allow call commands); `run` with
  `[AgentCommand]` stays the safer choice.

## [1.6.0] - 2026-11-23

### AI Console 1.3.0
Agents can now do most Editor work without a person at the keyboard. New commands:
- `scene` lists the open scenes; `scene open <path> [force]` opens one. It refuses to discard unsaved
  changes unless `force` is given.
- `packages resolve` re-reads `Packages/manifest.json` and waits for any compile. Before, Unity only did
  this when its window got focus.
- `run <id> [args]` calls project commands: static methods marked with the new
  `[UtilityTools.AgentCommand("id", "usage")]`. `run` alone lists them. Only marked methods can run.
- `test editmode|playmode [filter]` runs Unity Test Framework tests and reports counts, failing tests and
  the NUnit XML path. It only compiles when the Test Framework package is installed.
  - After a Play Mode run it waits until Unity has left Play Mode and restored your scenes.
  - If the runner leaves an empty scene behind, it reopens the scenes that were open before.
- `screenshot game|scene [file.png] [width height]` saves a PNG. In Play Mode, `game` captures the Game
  view with its UI.
- `inspect <hierarchy path> [component]` lists a GameObject's components and serialized fields.
- `inspect` and `screenshot` are read-only, so they also run while another agent holds the lease.
- Output too long for one line is written to `out/<request>_<n>.txt`, and the result names the file.
- `help` lists the new commands, and the agent instruction section (v4) and `AI-README.md` describe them.
- Inside the package, commands besides the built-ins are now small classes that register with the
  runner. That keeps `AICommands` from growing with each one.

## [1.5.0] - 2026-11-23

### AI Console 1.2.0
Several AI agents can now share one Editor safely.
- **Request queue.** Each agent writes its own file to `queue/<agent>_<anything>.txt` and gets its own
  answer in `results/<same name>`. Before, two agents writing `commands.txt` at the same moment could
  lose a batch or read each other's results.
  - Unity runs one batch at a time, oldest file first.
  - Each answer's first line names the agent and the request.
  - `history.jsonl` records every finished batch.
  - Answers older than a day are deleted.
- **Editor lease.** `lease take <minutes> <task>` (max 15) reserves the Editor for multi-step work.
  While another agent holds it, batches that change anything wait in the queue, and read-only batches
  still run. The lease expires on its own.
  - `lease renew` extends it and `lease release` frees it.
  - `lease break` frees a stuck lease and logs it in the console.
  - `lease status` shows the holder.
  - With no lease held, nothing changes.
- `status.txt` adds `queue=N` and `lease=…`. These are new keys only, so the schema is unchanged.
- The agent instruction section (v3) and `AI-README.md` explain the queue and the lease. Installed
  `CLAUDE.md` / `AGENTS.md` sections show as outdated until updated.
- `commands.txt` works exactly as before, as the agent `anonymous`.

## [1.4.2] - 2026-11-12

### AI Console 1.1.2
- Compile errors are no longer missing when the Editor opens a project whose scripts don't compile.
  Those scripts were compiled before the console loaded, so `status.txt` said `compile=failed
  compile_errors=0`, `errors.md` listed none and the window showed none. The console now reads them
  from Unity's own Console on load (file, line, column and message). If that isn't possible in a
  Unity version, it asks Unity to compile once more, once per Editor session, which reports them.

## [1.4.1] - 2026-11-12

### AI Console 1.1.1
Fixes the Editor stutter while the AI Console is open and a game logs a lot. Measured in a real
project in Play Mode at 600 logs per second: frame time p95 went from 29.0 ms to 19.4 ms (Unity's own
Console: 17.4 ms); capturing a log went from 114 µs to 22 µs.
- New logs no longer rebuild the whole window. Rows, tag counts and the status are brought up to date
  with only what arrived, at most five times a second, and not at all while the tab is hidden. A full
  rebuild still happens when the view changes (search, filters, sort, Collapse, Clear, compiles).
- The tags bar keeps its chips and only updates their counts. It used to recreate every chip for each
  new log, which made Unity lay the window out again each time.
- The timeline redraws at most once a second, and only the bars whose numbers changed.
- A repeat of the selected log updates its "×n" instead of rebuilding the details pane (which
  re-reads the source file and the stack).
- The tab title is only set again when the error count changes.
- Stack traces are read without regular expressions and cached by their text: logs from the same
  place share one parsed trace. Capture and the `session.jsonl` writer both used to parse every trace
  in full.
- Tag colours are cached instead of looked up for every chip and row.
- `errors.md` is rewritten only when errors, warnings or compile results change, not for every batch
  of ordinary logs.

## [1.4.0] - 2026-10-28

### AI Console 1.1.0
- **One-time AI agent setup.** A *Let AI agents use this console* card (and Project Settings ›
  Utility Tools › AI Console › AI agents) writes a short managed section into `CLAUDE.md`,
  `AGENTS.md`, `GEMINI.md`, `.github/copilot-instructions.md` or a Cursor rule. Agents then know how
  to read Unity's state, drive the Editor and ask for help, without being told each session.
  - One click uses the agent files the project already has, or creates `CLAUDE.md` + `AGENTS.md`.
  - Only text between the `utilitytools:ai-console` markers is written; line endings and BOM are kept.
  - Installed sections update themselves after package updates or an AI folder change (can be turned
    off); files without the section are never touched.
- **Editor commands for agents** — `commands.txt` → `results.txt` in the AI folder: `refresh`,
  `compile`, `clear`, `play`, `stop`, `pause`, `resume`, `wait <s>`, `mark <label>`, `show <id>`,
  `ask <text>`, `status`, `help`, and `menu <path>` (off by default). Runs in order, reports timing
  and compile results, ends with the status line, and survives compiles and entering Play Mode.
- **Requests from the agent** — `ask` shows a card in the AI Console with *Done* / *Can't do it* and a
  note. The answer reports the ids and counts of the logs written meanwhile, and markers bracket the
  request in the log.
- `status.txt` shows `ask=pending` / `commands=running`; `AI-README.md` documents the commands.
- **Tags come from code.** The tags bar shows every tag as a coloured chip in the row-tag style, with
  its log count and error count; tags defined with `LogTag` are listed before they are used. The
  inline colour editor and *Edit tags* are gone; Project Settings › Tags lists the tags defined in
  code and where. Colours picked in 1.3.0 still apply until a `LogTag` with the same name exists.
- **Rows are columns:** time in a monospace font sized to the text size, a tag column with one
  width for all rows (messages line up), one font size across the row, hairlines between rows, and
  `File.cs:line` on the right for compile messages.
- **Stack traces read better:** `Class.Method` and `File.cs:line`; full names and paths in tooltips.
- **Details pane redesigned:** padded layout; a meta line (kind, compiler code linking to its docs,
  `#id`, time, Play/Edit · scene, frame); the message as a bold title (compiler messages without the
  path and code prefix) with the rest below; tags; actions at the top (*Open File.cs:line* first,
  Copy, Copy for AI, JSON, Similar); Location / Fields / Context / Stack trace / Source as separated
  sections; the source preview with a file header, common indentation removed and the line marked.

### Fixes
- AI Console: the tags bar could stay empty after a script reload (cached UI state survived the reload).
- AI Console: compile warnings disappeared when only some assemblies recompiled (e.g. after editing one
  package). Each compile message now remembers its assembly; a compile replaces only the messages of
  the assemblies it rebuilt, like Unity's Console. Messages whose file was deleted are dropped.
- Agent command `compile all`: a clean rebuild of every assembly.

### ULog 1.1.0
- `LogTag` — a tag with its colour, defined once (`public static readonly LogTag UI = new LogTag("UI",
  "#4FC3F7");`) and used anywhere: `$"{Tags.UI} Opened"` writes `[UI] Opened`;
  `Tagged(params LogTag[])` on channels and `ULog`. `LogTag.All`, `LogTag.Find(name)`.
- Unity's Console uses the `LogTag` colour for tags in rich text.
- **Logs in builds:** Project Settings → AI Console → *Logs in builds* picks, per build type
  (Development / Release), the tags a player keeps, plus switches for untagged logs and for errors.
  The build stores the choice. The player then drops every other log, ULog and plain `Debug.Log`
  (`[Tag]` prefixes) alike, before Unity writes it: no output and no stack trace. `LogFilter.Configure`
  / `LogFilter.Clear` change it at runtime.

## [1.3.0] - 2026-10-28

### AI Console 1.0.0 — new
- **AI Console window** (`Tools → Utility Tools → AI Console`, `Ctrl+Shift+Alt+C`) — a replacement for
  Unity's Console, built with UI Toolkit, dark and light themes:
  - Rows with system colour strip, type icon, local time, system chip, structured fields, `×count` and `#id`.
  - Search language: words, `"phrases"`, `-exclude`, `type:`, `sys:`, `#id`, `fp:`, `file:`, `/regex/`.
  - Type toggles with live counts, system chips (click to filter, right-click to mute for yourself),
    Collapse, Follow, Error Pause, Clear on Play, sort by time / newest / severity / count / system / message.
  - Pinned compile errors with a banner; "Compiling…" banner while scripts build.
  - Clear behaves like Unity's: logs and compile warnings go (until the next compile reports them
    again); compile errors stay until fixed.
  - Session timeline of errors / warnings / logs — click a bar to jump there.
  - Details pane: selectable message, fields, context object (click to select it), stack trace with
    your code highlighted and engine frames folded, exception chains, and inline source preview.
  - Double-click opens the code; Copy / Copy for AI / Copy JSON / Show Similar; Ctrl/Cmd+F search,
    Ctrl/Cmd+C copy, Ctrl/Cmd+Shift+C copy for AI.
  - Status bar shows AI file state; the window title shows the error count.
  - Panels: the details pane docks **bottom or right** (Auto picks right on wide windows) with a drag
    divider (double-click to hide); Systems, Timeline and Details collapse with ▾/▸ arrows; all of it
    is remembered per user.
  - Side strip with one-click buttons for every option (no dropdown menus): Follow, Error Pause,
    Clear on Play, Sort and Dock (cycle; Shift+click = back), Details / Tags / Timeline panels, text
    size, row density, engine frames, copy issues, AI folder, Settings, About. Shows icons + names or
    icons only (chevron), or hides to a thin edge; options that are on show an accent marker.
  - Tags: a log can carry several tags (its system, every leading `[Tag]`, `Tagged(...)`). The tag bar
    filters by one or more tags with **Any / All** matching; *Edit tags* adds tags and sets their
    colours inline (team setting). Rows show up to three tag chips plus `+n`; `tag:` in search.
  - Text size: six steps (11–18 px) via A− / A+ or `Ctrl/Cmd` + `=` / `-` / `0`; scales rows, row
    height, details, chips and the side strip. Remembered per user.
  - Responsive: on narrow windows row fields hide; on very narrow windows search moves to its own
    row and `#id` hides.
  - Compile errors/warnings show a `File.cs:line` chip instead of the full path; Unity's re-printed
    copies of compiler messages are not counted twice.
- **AI bridge** (file schema v1) — token-lean files an AI agent reads directly (no MCP server, no tool
  schemas in context), in `Logs/AIConsole/` (configurable):
  - `status.txt` — one line: state, mode, compile result, error/warning counts, last id (~30 tokens).
  - `errors.md` — compile errors plus error/warning groups (repeats collapsed, project frames only).
  - `session.jsonl` — one JSON object per entry for drill-down by `#id`; previous editor session kept
    as `session.prev.jsonl`; size-capped with rotation.
  - `AI-README.md` — how to read the files, cheapest first, with package / feature versions.
  - Captures logs from every thread, compiler errors/warnings, and Play / compile / clear markers.
  - Plain `Debug.Log("[Tag] …")` messages are tagged like ULog channels.
  - Writes are batched, atomic (no half-written files) and only happen when something changed.
- **Project Settings → Utility Tools → AI Console**:
  - Per-system on/off, minimum level and colour (team settings in `ProjectSettings/UtilityToolsConsole.asset`).
  - "Only for me" per-system overrides (personal, in `UserSettings/`), also from the system chips.
  - Release-build switches that edit the active target's scripting defines (keep logs, strip errors,
    silence `Debug.Log`).
  - AI file options (folder, info logs, digest size, rotation) and console history size.
  - "Scan project for systems" finds static `LogChannel` fields.
- Known limits: Unity's built-in Console keeps working alongside it; Error Pause applies on the next
  editor tick (not synchronously like Unity's); logs written very early in a domain reload, before the
  package's scripts load, are only in Unity's Console.

### ULog 1.0.0 — new
- `UtilityTools.Logging`: `LogChannel` per game system with its own colour, `Enabled` switch and `MinLevel`.
- `Verbose` / `Info` / `Warning` / `Error` / `Exception` / `Assert`, `InfoOnce` / `WarningOnce`,
  lazy `Func<string>` overloads, structured fields: `Spawn.Info("Spawned", ("count", 3))`.
- Verbose / Info / Warning / Assert calls are compiled out of release builds (arguments included).
  `UTILITYTOOLS_LOGS` keeps them; `UTILITYTOOLS_STRIP_ERRORS` also drops errors;
  `UTILITYTOOLS_SILENCE_UNITY_LOGS` filters plain `Debug.Log` / `LogWarning` in release builds.
- `Tagged(params string[])` on channels and `ULog`: extra tags for one call
  (`Spawn.Tagged("UI", "Boss").Info(...)` → `[Spawn][UI][Boss]`); stripped from release builds like the
  other debug calls, including the `Tagged(...)` call itself. `LogRecord.Tags` exposes them to outputs.
- Extension points: `ULog.Logged` event (custom outputs) and `ULog.Formatter` (line format).
- Logging methods are hidden from stack traces (Unity 2022.2+), so double-click opens the caller.

### Package
- **Versioning**: each feature now has its own version (`UtilityToolsInfo`, `VERSIONING.md`), shown in
  **Project Settings → Utility Tools** (`Tools → Utility Tools → About`), with a *Copy versions* button for
  bug reports. Tests keep `package.json`, the code and `VERSIONING.md` in sync.
- "Logging Demo" sample; EditMode tests for the parser, AI formats, search language, ULog and versions.

## [1.2.0] - 2026-10-28

### Breaking
- **[Button] 2.0.0**: buttons are listed in declaration order instead of alphabetically; the editor also
  applies to ScriptableObjects and builds the inspector with UI Toolkit.
- **Scene Switcher 2.0.0**: on macOS the shortcuts use the physical `Ctrl` key instead of `Cmd`.
- **Editor Shortcuts 3.0.0**: Open Player Settings moved from `Ctrl+Shift+P` to `Ctrl+Shift+Alt+P`.

### [Button] 2.0.0
- Added: works on **ScriptableObjects** as well as MonoBehaviours.
- Added: finds private methods declared on base classes.
- Added: define `UTILITYTOOLS_DISABLE_BUTTON_EDITOR` to unregister the editors (e.g. when Odin or
  NaughtyAttributes already provides an editor for every object).
- Added: editor coroutines follow nested `IEnumerator`s and `CustomYieldInstruction`s
  (`WaitForSecondsRealtime`, `WaitUntil`, `WaitWhile`).
- Changed: the inspector is built with UI Toolkit (`CreateInspectorGUI`), so UI Toolkit-only property
  drawers render instead of showing "No GUI Implemented".
- Changed: buttons are listed in declaration order (base-class buttons first) instead of alphabetically.
- Changed: coroutines in Play Mode run via `StartCoroutine` on the target, so `WaitForSeconds` etc.
  behave normally. Edit Mode still uses the editor pump.
- Changed: the **Run** button for methods with parameters is always enabled; parameters you never
  expanded use their defaults.
- Fixed: no longer blocks multi-object editing — selecting several objects with the same script showed
  "Multi-object editing not supported" for every MonoBehaviour. Buttons on a multi-selection now run on
  every selected object (static methods run once).
- Fixed: array parameters — Add / Remove / Size and element edits were lost after the first frame.
  List/array UI state is now keyed per method and parameter, so methods no longer share one list.
- Fixed: overloaded methods no longer share parameter values or results.
- Fixed: enum parameters with default values no longer fail with an invalid cast.
- Fixed: fold-state, result and list caches are pruned when their objects are destroyed.

### Scene Switcher 2.0.0
- Changed: on macOS the shortcuts use the physical `Ctrl` key — `Cmd+Q` quit Unity (`Option` on macOS
  editors older than 2022.1). Windows/Linux are unchanged.
- Fixed: uses public APIs for the main-window position and the Build Settings button, so it no longer
  breaks if Unity renames internal types (Unity 6 opens Build Profiles).

### Editor Shortcuts 3.0.0
- Changed: **Open Player Settings** moved from `Ctrl+Shift+P` (Unity's built-in Pause shortcut) to
  `Ctrl+Shift+Alt+P`.
- Changed: **Open In Explorer** reveals a selected file (highlighted in its folder), works on Linux, and
  handles paths with spaces.
- Changed: `OpenPackageManager` and `OpenInExplorer` are static classes (they were never windows).

### Inspector Lock 1.0.1
- Changed: `InspectorLock` is a static class (it was never a window).

### Play From Bootstrap 1.0.1
- Fixed: if Unity refused to enter Play Mode (e.g. compile errors), the next normal Play also started
  from the bootstrap scene.

### Time Scale 1.0.1
- Fixed: the window repaints only when time scale / pause / play state changes instead of every frame.

### Asset Actions 1.1.0
- Added: **Copy GUID / Copy Asset Path** copy every selected asset (one per line).
- Fixed: Copy GUID / Copy Asset Path were enabled for scene objects and copied an empty string.

### Package
- "Button Demo" sample (Package Manager → Samples) and EditMode tests.

## [1.1.0] - 2026-06-01

### Breaking
- **Editor Shortcuts 2.0.0**: Open Player Settings moved from `Shift+Q` to `Ctrl+Shift+P`.

### [Button] 1.1.0
- Added: optional `tooltip`, `color` (hex tint), `confirm` and `confirmMessage` arguments.
- Added: coroutine support — methods returning `IEnumerator` run in the editor.
- Added: return values are displayed under the button.
- Added: static methods are supported.
- Fixed: param-value cache is pruned when owning objects are destroyed (was an unbounded leak).
- All existing `[Button(...)]` call sites keep working — new arguments are optional and appended.

### Editor Shortcuts 2.0.0
- Added: **Open Project Settings** (`Ctrl+Shift+O`) and **Clear All PlayerPrefs** (`Ctrl+Shift+D`).
- Changed: **Open Player Settings** deep-links to the Player tab and uses `Ctrl+Shift+P` (was a generic
  Project Settings open on `Shift+Q`).

### Play From Bootstrap 1.0.0 — new
- `F5` enters Play Mode from the first enabled Build scene.

### Time Scale 1.0.0 — new
- Live `Time.timeScale` slider, presets, Pause / Step.

### Asset Actions 1.0.0 — new
- Copy GUID, Copy Asset Path, Reserialize Selected, Force Recompile (`Ctrl+Shift+R`).

### Package
- UPM packaging: `package.json` + Runtime/Editor assembly definitions.

## [1.0.0] - 2026-06-01

### [Button] 1.0.0 — new
- `[Button]` attribute with parameter editor.

### Scene Switcher 1.0.0 — new
### Inspector Lock 1.0.0 — new
### Editor Shortcuts 1.0.0 — new
- Open Package Manager, Open In Explorer, Open Player Settings.

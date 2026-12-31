# Agent workflow

Teach an AI agent how you work once, and every Unity project knows it. The package holds commands, agents and rules for
Claude Code and installs them into a project's `.claude/` folder.

## Set up

1. **Project Settings → Utility Tools → Agent Workflow → Set up.** An agent can do it too: `run workflow.setup`.
2. Start Claude Code **in the Unity project's folder** (the one with `Assets/`), not in a folder above it, and run `/project-setup` once. It reads the project, asks only what it can't find, and saves the game's facts.
3. Commit `.claude/`, so the whole team has it.

Nothing is written before you press **Set up**.

## Commands

| Command | What it does |
|---|---|
| `/project-setup` | Learns this game once: canvas, fonts, folders, shared parts, what must never change |
| `/mockup <screen>` | Shows several designs as a clickable browser page with the game's own art. You rate and pick before Unity is touched |
| `/animation-lab <moment>` | The same for a motion: different versions with exact times, slow motion and frame sheets, then the picked one is built |
| `/particle-lab <effect>` | The same for particles. The picked ones become prefabs from their own numbers |
| `/ui-setup <screen>` | Builds or fixes a screen from a design: measure, build, look, compare, fix |
| `/new-feature <goal>` | Plans a feature, builds it piece by piece, checks each piece before the next |
| `/phone-check [what]` | Measures frames per second, hitches, each effect, errors, memory and heat on a connected Android phone, and proves a fix with a second measurement |
| `/review-work [what]` | An unbiased check, of finished work or work in progress |
| `/team-review [days]` | How each agent does over time, where the time goes, and what to improve. Also the place for your feedback on the lead |

You can also just ask in your own words; the agent picks the command that fits.

## The team: lead, Seniors, Juniors

| Level | Who | Model | Does |
|---|---|---|---|
| **Lead** | Your main session | Opus or Fable | Plans with you, owns the goal, splits it by area, checks what is done and what is not |
| **Senior** | One for each area, `team-<area>-sr` | Opus | Thinks and decides, writes a card for each piece, starts Juniors, reviews them |
| **Junior** | As many as there are independent cards, `team-<area>-jr` | Sonnet, or Opus when the Senior says so | Builds exactly what the card says, then ends. Every card gets a new one |

`team-outside-reviewer` judges finished work without knowing how it was made.

**Areas**, grouped by team, each with one folder in `.claude/workflow/teams/`: **game** (`gameplay`, `events`, `data`), **design** (`ui`, `motion`), **quality** (`performance`).

| In each folder | |
|---|---|
| `README.md`, `rules.md`, `checks.md` | What belongs here, the rules for every game, and what proves the work |
| `senior.md` | What only the Senior decides, and what goes on a Junior's card |
| `parts/` | One part of the area. Those every game has come with the package, such as `tutorial.md`; **what only your game has**, such as its board, is added there with your yes |
| `learned.md`, `examples.md` | **This game's own:** what its work taught, and what was right the first time. Never overwritten |

### A job, from start to end

Example: a weekly leaderboard.

1. **You and the lead discuss it.** Nothing is built before the plan is agreed.
2. **The lead splits it by area** on a board (`tasks.py`): `data` saves points and pays the prize, `events` knows the week and the places, `ui` shows it, `motion` brings it to life. Each part says what it gets from the others and gives to them.
3. **Each Senior decides how,** and writes cards: what, how, which files, which lines to look at, what the Junior may decide, what not, the rules that count, and the check that proves it. **The Junior reads nothing else.**
4. **Juniors build,** several side by side when their cards share no file.
5. **The Senior reviews** the thing itself, not the report. Then the lead reviews the area's part, and at the end the whole.
6. **`tasks.py show`** tells at any time what is done, what runs and what waits for what. Another session can go on from it.

### What it costs

An agent reads its whole memory again at every step, so a long life is what costs, not the size of the task. In a real job builders that did three popups each grew to about 500,000 tokens over 150 steps. So:

- **The Senior reads the rules once** and writes the few that count on the card. No Junior reads them again.
- **Every card gets a new Junior,** also one that came back. A card has at most 4 files and about 25 steps, a part of a job at most 8 cards; the board refuses more.
- **`tasks.py cost <job>`** shows steps and tokens for each card, and which ones were too big or not clear.

### When it does not work

Whoever builds stops after 2 failed tries, when an error comes back, or before undoing its own change. Then the work moves up one step, and the script counts, not the agent:

**Junior on Sonnet → Junior on Opus → the Senior → the lead → you**

The Senior can also start a hard card on Opus at once, with its reason on the board. Before the second Junior starts, the Senior must have corrected the card and written down what was tried; `start` refuses it otherwise. A card that came back twice moves up as well. And an area's part can't be handed over while what went wrong taught nothing.

A small job in one place has no team: the lead does it alone, with that area's folder, and says so.

### They learn from every job

An agent remembers nothing between jobs, so its folder has to get better:

- **You correct something, a bug is found, work is sent back** → one line in that area's `learned.md`, with the reason and the date. You are told each new line and can say no.
- **The same mistake comes again** → `areas.py` refuses a second rule and asks for a check that finds it by itself.
- **Right the first time, and you liked it** → an example to start from.
- **`finish.py` does not say FINISHED** while a correction has none of these, or a reason why there is nothing to learn.
- **`areas.py list` shows if it works:** corrections per job for each area, the last ones against the ones before.

### New areas

The files a job changes say which area it was. Work that fits none is counted, and after 3 such jobs around the same folders a new area is proposed; folders that were always worked on together are proposed as one. With your yes, `areas.py new` makes its folder, its Senior and its Junior. An area without work is proposed for merging, one with
too many rules for splitting. Nothing is made, merged or split without you.

## Choosing in the browser

`/mockup`, `/animation-lab` and `/particle-lab` make one page, `preview.html`, that opens in any browser. You play each version, slow it down, try every state and screen
shape, give stars, write a note, and press **Copy answer** to paste it in the chat. The page stays on your computer unless you say otherwise.

- **Every frame comes from the time alone.** So the agent can take the same frames you see, without a person or an open browser, and check them.
- **Mistakes are found before you see it:** jumps, covered or small buttons, text that had to shrink, missing art, too many particles.
- **The written rules are measured too:** a shine nobody asked for, starbursts and growing rings, outlined stars, one burst for every moment, light with a square edge, an effect over a number, a whole screen that scales in,
  parts a little off the middle, uneven gaps. On a phone, a tall phone and a tablet. When you asked for something a rule forbids, your words are written into the page and it passes.
- **Unity builds the pick from its data.** `run ui.build` makes a whole screen as a prefab, with every state and moment; `run motion.build` makes only the motion and effects, for things that exist already. Both are
  played by `MotionPlayer`, which uses the same formulas as the page, down to each particle. No agent writes places, looks or motion in C#; your script only says what happens.
  **DOTween (free or Pro) plays every animation**, so it must be in the project; without it the Console says how to install it. `film.py compare` shows how much Unity differs from the
  page. In a trial popup it was about 1%, at the edges of letters.
- **`run fx.build`** makes particles as pooled Particle System prefabs instead, for effects that play very often.

**Logic is written once, in C#.** A screen that does more than open and close has one plain C# file. The page runs that same file: it is turned into JavaScript on your computer by the C# compiler that comes with Unity, without an agent.
It knows the types, so whole numbers divide, round and overflow as in Unity, and what can't be exactly the same is refused with its line. `film.py play` taps every button after every other and says what happened.

One engine serves every page. A mock-up, a motion or an effect is only a short `page.js` in the project's own folder; the tool puts engine, art and script together into `preview.html`.

## Marking what should change

**On a page:** the agent opens it with `marks.py show`. Press **Mark an area** (or M), drag a box, write beside it, press **Send**. The agent is told at once; you don't type "read" in the chat. Its answer appears beside your mark.
This works for every page, also one made by hand. The server runs on your computer only and stays up; when it was ended it comes back at the same address.

**In Unity:** **Tools › Utility Tools › UI Marks**. Take a picture of the Game view (F8 while you play, or Ctrl+Shift+M), or switch on **Live** and draw on the running game: that moment is kept with a short clip and the motion of the parts under
your box. **Send** tells the agent. It needs Unity UI.

Both use one format. The words are kept with the project (`comments.json` beside the page, `.claude/workflow/marks/unity.json`), also those you deleted after they were answered. Unity's pictures are large and stay in `Logs/UiComments/`.

**`run ui.check`** looks at built screens before you do: what sits a little off the middle, measured by the letters and the solid part of a picture, and what leaves the screen on a tall phone or a tablet. It works on copies.

## The library

`.claude/library/` holds small pieces of motion, particles and UI, and **chains**: whole animations made of them. It comes with the package and is updated with it. Agents ask for the best chain for a moment and use it, so
nobody thinks up the same thing twice.

- **It learns by itself, from your own words.** "I really like the C animation but the stars …" is enough; stars are not needed. The agent says how it understood you. Every version you spoke about is kept as a chain with your rating. Chains are ranked; one that was improved says what made it better; weak ones are dropped, with one line about why.
- **One file per project:** `.claude/library/learned.json`. Commit it with the game. To share what a game learned, run `python Workflow~/library/lib.py merge <learned.json>` in this package and release it; every project gets it with
  the next update. The same file twice changes nothing.
- **Also without a page.** `lib.py remember` keeps in words what you liked or rejected on a page made by hand or in the game. Light that is always on (shine, rays, glow) has its own moment, `idle`.
- **No names, art or paths of a game** are in it; times count from the hits of other steps, and lengths are shares of the thing's size, so a chain fits any game.
- **See and combine pieces yourself:** `python .claude/workflow/preview/build.py --library --out library.html`.

The page and phone tools need Python 3.9 or newer with `pillow`, and Edge, Chrome or Chromium. Reading a reference video needs `opencv-python`. The phone check uses the `adb` that comes with Unity's
Android support, and needs nothing in the game.

## One index

`workflow/README.md` is read first by every session and every agent. It names everything there is, by the moment you need it: about to make something move → the library; about to call a job done → `finish.py`. It holds no details, so it
costs little, and a test keeps it complete. `/project-setup` offers one line for your `CLAUDE.md` that points to it.

## One Unity, several agents

- **One wait:** `unity.py send` puts work in Unity's line and ends once, with the answer or with the reason there is none. Agents don't ask in between.
- **One test run:** each game test is a small file in `workflow/game-tests/`. `unity.py tests` plays them one after another, each in its own started game, and puts the player's save back.
- **At most 3 builders at a time.** More only stand in line.
- **`finish.py` before "done":** commands that still run, Unity left reserved, agents nobody rated, motion made without a look into the library, a page not checked against the rules, marks without an answer.
- **What repeated:** at the end of a job, `repeats.py` lists what you had to say again and again, if a rule for it existed already, and what would end it. It reads only on your computer and keeps nothing.
- **`job_time.py this`:** how long the job really took by the clock, and what the time went to.

## How it keeps quality without wasting work

- **Checked while it is made.** An agent builds a small first piece and stops. The lead opens the real result before anything is built on it.
- **No endless loops.** After 2 failed tries the work moves up one step, with the list of what was tried. A turn limit in each agent file stops one that doesn't obey.
- **Unbiased review.** For big work, a new agent gets the goal and the result, but not who made it, how, or what anyone thinks of it. It
  looks after the first piece and at the end.
- **Three levels of testing**, so a small fix gets a quick check and only big work gets a full session, by someone who did not build it.
- **Done means seen working.** Every report says what was checked, with real results, and what was not.

## How the team gets better

What an area learns is described under [Agents](#they-learn-from-every-job). On top of that:

- **Every piece is rated** by whoever checked it, never by whoever made it. The checker enters facts (sent back, moved up, big mistakes and their cause, time,
  tokens); a script works out a score from 1 to 5. A mistake caused by a bad brief counts against the lead, not the agent.
- **You improve the lead,** by telling it what was wrong. Its own lessons are in `workflow/lessons/lead.md`.
- **An agent that keeps making big mistakes** after its folder was improved is **replaced**: the old version is kept in `workflow/retired/`, a new one is written under the same name, and what the area learned stays.
- A stronger model, more tools or a higher turn limit always needs your yes.

**Where the time goes:** the AI Console command `times` adds up every request, from a one-second command to a long test session. It also points out a command
that keeps failing, and a Unity session that has become slow. `/team-review` reads both reports together.


## What is shared and what belongs to a game

| In `.claude/` | Whose |
|---|---|
| `skills/`, `agents/`, `workflow/team.md`, `testing.md`, `teams/`, `preview/`, `library/` | The package's. Updated with it. |
| `workflow/project.md` | The game's facts, written by `/project-setup` |
| `workflow/game-rules.md` | Corrections that are true for this game only |
| `workflow/to-share.md` | Corrections that would help every game, waiting to be added to the package |
| `marks/`, `ui-check-ok.txt` | Your marks from Unity, and parts that are off the middle on purpose |
| `library/learned.json` | What this game learned about animations: chains and ratings |
| `learned.md`, `examples.md` and your own `parts/` in each folder of `teams/`, `workflow/areas.json`, `learn-log.jsonl` | What each area learned here, and this game's own areas and parts |
| `workflow/jobs/` | The board and the cards of each job |
| `workflow/team-log.jsonl`, `lessons/lead.md`, `retired/` | Ratings, the lead's own lessons, and replaced agents |

**Your files are safe.** The installer records what it wrote. A file you edited, or already had under the same name, is never overwritten or
deleted; the settings page shows it as *yours*. An edited file gets no more updates; delete it and press **Update** to get the package's back.

A merge can damage `workflow/installed.json`. Nothing is lost: press **Update**, and it is written again. If files you never edited are then listed
as *yours*, delete those and press **Update** once more.

With **Keep sections up to date** on (AI Console settings), unedited files follow package updates by themselves.

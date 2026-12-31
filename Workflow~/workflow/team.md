# Team rules

## 1. Three levels

| Level | Who | Model | Does |
|---|---|---|---|
| **Lead** | the main session | Opus or Fable | Talks with the person, owns the goal, splits it by area, checks what is done and what is not |
| **Senior** | `team-<area>-sr`, one for each area of the job | Opus; Fable for a big decision, when the person says so | Thinks and decides for its area, writes the cards, starts Juniors, reviews them |
| **Junior** | `team-<area>-jr`, as many as there are independent cards | Sonnet, or Opus: the Senior decides for each card. Opus also when Sonnet did not manage | Builds what one card says. Decides nothing else |

`team-outside-reviewer` (Opus) stands beside them and judges finished work without knowing how it was made.

**Areas, folders and parts:** `teams/README.md`. How a Senior works: `teams/seniors.md`. A Junior knows only its card. This page is the lead's.

**Why it costs less this way:** an agent reads its whole memory again at every step. Builders that did three popups each grew to 500,000 tokens over 150 steps. A Junior reads one card, needs about 5 to 25 steps, and ends. The Senior reads the rules once and puts what counts on
the card, so nobody reads them twice.

## 2. When to use the team

| Job | Who |
|---|---|
| **Small:** one place, clear answer | the lead alone, with that area's folder read first |
| **One area, a few files** | that area's Senior and its Juniors, or the lead writes one card itself and reviews it |
| **Several areas**, a new screen or system, saved data, purchases | the whole way below, with an outside review after the first part and at the end |

**Say it at the start, in one line:** who does what, on which model, or "I do this alone, because …". The person can't see it otherwise.

## 3. The way of a job

`T` = `python .claude/workflow/scripts/tasks.py` (no arguments: its help). The board keeps it all in `jobs/<job>/`, so another session can go on.

1. **Discuss it with the person** until the goal, the rules of play and what is left out are clear. Ask what is really theirs to decide, each with your recommendation. **Nothing is built before that.**
2. **`T new <job> "<goal>"`**, and write what was agreed into `job.md`.
3. **Split it by area.** One `T task <job> <area> "<title>"` for each. Example, a weekly leaderboard: `data` saves the points and pays the prize · `events` knows the week, the points and the places · `ui` shows it · `motion` brings it to life. On each page: what,
   what not, **what it gets from and gives to the others** (names, kinds of values, moments, and what happens with a wrong value), done when. That line between two areas is yours; most faults sit there.
4. **Order:** what others need comes first (`--needs`), usually `data` → `events` or `gameplay` → `ui` → `motion` → `performance`. What needs nothing runs side by side.
5. **`T start <job> <part>`** for each that can start. It names the Senior and gives the brief. The Senior writes cards, starts Juniors and reviews them; you don't step in between.
6. **Review each part** when its Senior says done: look at the thing itself, run its area's `checks.md` where it counts, compare with `job.md`. `T ok` or `T back … "<what must change>"`.
7. **`T show <job>`** says at any time what is done, what runs, what waits and for what. Tell the person from it, not from memory.
8. **The whole:** parts that are fine alone can be wrong together. Play it as a player would, from start to end (`testing.md`). Then the outside review for a big job.
9. **Show the person,** then `T close <job> "<what they said>"`, and `finish.py`. Only you run that. `T cost <job>` shows what each card took.

## 4. When it does not work: one step up

A **try** is: change something, run the check, it still fails. **Whoever builds stops at once** when 2 tries at the same problem failed, the same error is back after it was "fixed", it is about to undo its own change, or it needs a file or a decision nobody gave it.

| Step | Who | What changes |
|---|---|---|
| 1 | Junior on Sonnet | Skipped when the Senior started the card on Opus |
| 2 | a new Junior, on Opus | The Senior found out why, corrected the card, and wrote down what was tried |
| 3 | the Senior itself | Everything that was tried |
| 4 | the lead | Makes the problem happen, doubts the earlier explanation, proves the cause |
| 5 | the person | What is known, what was tried, one clear question |

- **`T stuck` moves it up, and so does the second `T back`.** The script counts, and `start` refuses a card that got stuck and was not corrected.
- It never goes back down for the same problem. A new round because the person wants something else is not a failed try.
- **Why did it fail?** An unclear card is the Senior's mistake, an unclear part the lead's. Only "too hard for the model" is the model's.
- **What it taught goes into the area's folder,** or the part can't be handed over: `areas.py learn`, `check` or `nothing`.
- A Junior that hits its turn limit (40) counts as stuck: the card was too big. Split it.

## 5. Working side by side

- **Several Juniors at once** when their cards have no file in common. `start` refuses two on one file.
- **At most 3 agents that need Unity at the same time,** of all areas together. There is one Editor, and they stand in line for it: six once waited 7 hours together while Unity worked 2. Who only reads or writes files doesn't count.
- **Only the lead runs tests in the game,** all together after a round (`testing.md`, "Tests in the running game"). Every start of the game stops everybody else.
- Unity is shared: use the AI Console with your own agent name, take keys before changing scenes, prefabs or shared scripts, and wait once, not in a loop (the index).
- Other people's uncommitted work is left alone. Look at `git status` first.
- **Seniors start only their own Juniors, Juniors start nobody.** No agent commits, pushes or answers Unity dialogs.

## 6. The agent's report

- **State:** done / first piece ready / stopped.
- **What works now**, in one or two lines.
- **Files** changed, and why.
- **Checks:** what was run and its real result. What was **not** run or not seen.
- **Learned:** what the next one in this area should know, one line each, or "nothing".
- **For the lead:** doubts, problems outside the brief, choices the person must make.

## 7. Talking to the person

Plain words and short sentences. Ask only what is really theirs to decide, all at once, each with your recommendation.
Between that and the finished result, no phase-by-phase reports, unless something needs them.

## 8. Rate the work

**Whoever checked the work rates it, right after each piece or task.** Nobody rates their own work.

| Who did it | Who rates it |
|---|---|
| a Junior | its Senior, by `T ok`, `T back` and `T stuck` |
| a Senior, the reviewer | the lead. For a page, what the person rates on it counts more. |
| the lead | the person. Every correction from the person counts as a mistake of the lead. |

**With the board it happens by itself:** every run gets its rating from what happened. Agents started without the board are rated by hand. **No job is done while an agent of it is unrated:** `scripts/finish.py` lists them, with the command to fill in.

`python .claude/workflow/scripts/team_log.py add …` (no arguments prints the help). You enter facts: how often it was sent back, whether it moved up,
each big mistake and its cause, and the seconds and tokens from the agent's finish notice. The script works out the score. Also rate good work,
or the numbers mean nothing.

**A big mistake** is one of these. Anything else is small.
- A piece had to be thrown away or built again.
- It broke something that worked, changed files outside the brief, or touched someone else's work.
- It claimed a check it did not run, or a result that was not true.
- It went on after the limit in section 4.
- A player would have seen it, or lost something, had it not been caught.
- A reviewer missed a "must fix" that was there to find, or called something "must fix" that was not true.

**Find the cause honestly.** Ask first: could a good worker have done it right with this brief? If not, the cause is `brief`, and it counts against the lead,
who wrote it. If the agent said the brief was unclear, it is `brief`. The report lists every big mistake with the cause that was chosen, so the person can
disagree.

## 9. Learn, reuse, replace

An agent remembers nothing between jobs. **What gets better is its folder,** and the lead writes it. How, and when an area is added, merged or split: `teams/README.md`.

**At the end of every job,** before `finish.py`: go through what the person corrected, what was sent back, what a review found, and each report's "Learned". One line for each kind of mistake with `areas.py learn`. It was a rule already → a check.

**After every big mistake, before the next job of that agent,** look at its verdict (`add` prints it). REPLACE → go to "Replace" below. Otherwise:

| Cause | Do this |
|---|---|
| `brief` | Fix how the card or part is written: a clearer line in the area's `senior.md`, or in `to-share.md` when it is true for every game. The lead's own: `lessons/lead.md`. |
| `rule` | `areas.py learn <area> … --from review` |
| `ignored` | `areas.py check <area> …`: something that finds it by itself. No check possible? Move the rule to the top of the file, and say it shorter. |
| `model` | The ladder in section 4 has done it. The same kind of card needed Opus 3 times → write that into the area's `senior.md`: "starts on Opus", with the person's yes. |

- Then `team_log.py improve …`, so the report can tell whether it helped.
- **It must show in the numbers:** `areas.py list` has the corrections per job for each area. They don't come down → the rules there are not read or not clear. Rewrite them, don't add more.
- The lead's own lessons come from the person's corrections about working together. At most 15: a new one replaces the weakest. Show the person the line you add.

**Reuse:** a Senior keeps its area through one part of a job. **A Junior is never reused:** every card gets a new one, also a card that came back. A part with more than 8 cards is two parts, so that its Senior doesn't live too long either. What an area learned that is true for any game goes in `to-share.md`, so every game gets it.

**Replace** when the report says REPLACE: 3 or more big mistakes in the last 10 jobs, and they went on after improving it. Not after one bad day.
1. `team_log.py replace …` keeps the old agent file in `retired/`. What the area learned stays in its folder.
2. Write the new version in `.claude/agents/`, in the same file and under the same name, so the steps of section 4 still work. Start from why the old one failed: shorter, narrower
   work, clearer limits.
   This is the one installed file you may rewrite. It then belongs to this game and gets no package updates, so also describe the change in `to-share.md`.
3. It starts again from "too early to judge". Give it a small job first.
4. Tell the person in one line: who was replaced, and why.

**Only with the person's yes:** a stronger or more expensive model, more tools or permissions, a higher turn limit, or removing one of the limits in
sections 4 and 5, also Fable instead of Opus. An agent is never improved by letting it do more unwatched.

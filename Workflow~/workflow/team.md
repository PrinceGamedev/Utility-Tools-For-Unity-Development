# Team rules

The **lead** is the main session. It talks to the person, plans, gives out work, checks it and decides. Agents do pieces.

## 1. Who does what

**One agent for each area, one folder for each agent** (`teams/README.md`). There is no "junior" or "senior": what makes an agent good is what its folder knows.

| Agent | Folder | Its area |
|---|---|---|
| `team-gameplay` | `teams/game/gameplay/` | Board, moves, orders, power-ups, hints, tutorials, level flow |
| `team-events` | `teams/game/events/` | Daily challenges, weekly ranks, leagues, seasons, quests |
| `team-data` | `teams/game/data/` | Saves, currency, rewards, mail, shop, sign-in, analytics |
| `team-ui` | `teams/design/ui/` | Mock-ups, screens, popups, HUD, texts |
| `team-motion` | `teams/design/motion/` | Animation, light, particles |
| `team-performance` | `teams/quality/performance/` | Speed, memory, builds, the phone |
| `team-outside-reviewer` | `teams/quality/outside-reviewer/` | Judges work it did not make. Never fixes it. |

All run on Opus. The line `model:` in `.claude/agents/<agent>.md` decides it, and changing it needs the person's yes. This game's own areas: `scripts/areas.py list`.

**Which area?** `scripts/areas.py of <file> …` says it for the files you will change. Work in two areas: the one where a mistake costs the player most leads (data, then events, then gameplay), and the other's rules are read too.

**The lead reads the folder too.** When you do the work yourself, read that area's `README.md`, rules, `checks.md` and `learned.md` first, like the agent would.

**Say it at the start, in one line:** who does what, on which model, or "I do this alone, because …". The person can't see it otherwise.

| Job | Who | Checks |
|---|---|---|
| **Small:** one place, clear answer | the lead alone | the lead's own test |
| **Normal:** a few files, or one part of a screen | the agent of that area | lead after the first piece and at the end |
| **Big:** a new screen or system, saved data, purchases, core gameplay | the agents of its areas, by piece | lead after every piece; outside review after the first piece and at the end |

**One role can have several agents at once:** three independent pieces → the same agent started three times, each with its own files. How: `teams/README.md`, "Several agents of one role". More than the job has pieces costs more and is not better.

## 2. The brief

An agent knows only its brief. Write all of these, or don't send it:
- **Goal:** what the player or developer gets, in one or two sentences.
- **Files:** what it may change, and what is out of scope.
- **Numbers:** exact sizes, times, values. The agent must never have to choose a look or a rule of the game.
- **First piece:** the smallest part that shows the approach is right.
- **Done-check:** the command or picture that proves it, and what it must show.
- **Read:** its folder is read anyway. Name only what else it needs, such as the rules of a second area.

## 3. Check during the work, not only at the end

1. The agent builds **only the first piece**, runs its check, reports and stops.
2. The lead opens the real diff and the real capture, and runs the check. The report alone is not proof.
3. The lead answers with one of:
   - **Go on**, with the next piece;
   - **Fix**, with a numbered list: where, what is wrong, what it must be;
   - **Stop, wrong approach**, with the new approach. Nothing else is built on the wrong one.
4. Continue the same agent, so it keeps what it learned. Repeat for each piece.

The lead can brief a job "in one go" when it is small or easy to throw away, such as a browser page. Then the check comes at the end.

A piece is about a fifth to a third of the job, and always something that can be seen or run. Never let an agent build
everything before the first check.

## 4. No endless loops

A **try** is: change something, run the check, it still fails.

**Every agent stops and reports, at once, when any of these is true:**
- 2 tries at the same problem failed.
- The same error came back after it was "fixed".
- It is about to undo its own earlier change.
- It needs a file, a rule or a choice the brief does not give.
- The job is clearly bigger than the brief says.

It stops with the work in a state that compiles, and reports: the exact error, what was tried, what each try showed, what
is ruled out. It never hides a failure by weakening a test, catching and ignoring an error, or hard-coding the expected answer.

**Then the work moves up. It never goes back down for the same problem:**

| Step | Who | Tries |
|---|---|---|
| 1 | the agent whose job it is | 2 |
| 2 | the lead, with the full stop report: makes the problem happen, doubts the earlier explanation, proves the cause, then fixes it | 2 |
| 3 | the person: what is known, what was tried, one clear question | – |

- A new agent on the same problem gets the list of what already failed. Without it, it repeats them.
- For a look or a motion the person gets a question, or a request for a reference.
- **What was found goes into the area's folder** (`areas.py learn … --from bug`), so nobody needs those tries again.
- A new round because the person wants something else is not a failed try.
- **Bad quality counts as failing.** The same piece sent back twice moves up a step, even if it runs.
- Agents also have a hard turn limit. An agent that hits it is not simply told to continue: the lead looks at what exists,
  then makes the piece smaller or moves it up.

## 5. Working side by side

- **At most 3 agents that need Unity at the same time.** There is one Editor, and they stand in line for it: six once waited 7 hours together while Unity worked 2. More work → the next piece when one is done.
  Agents that only read or write files don't count.
- **Only the lead runs tests in the game,** all together after a round (`testing.md`, "Tests in the running game"). Every start of the game stops everybody else.

- Two agents never change the same file at the same time, also not two of the same role. Split by file, or run one after the other.
- Unity is shared: use the AI Console with your own agent name, take keys before changing scenes, prefabs or shared
  scripts, and wait once, not in a loop (the index).
- Other people's uncommitted work is left alone. Look at `git status` first.
- Agents never commit, push, start other agents or answer Unity dialogs.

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
| every agent | the lead. For a page, what the person rates on it counts more. |
| the lead | the person. Every correction from the person counts as a mistake of the lead. |

**No job is done while an agent of it is unrated:** `scripts/finish.py` lists them, with the command to fill in.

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
| `brief` | Fix how the brief is written. Add what was missing to the lead's own lessons, `lessons/lead.md`. |
| `rule` | `areas.py learn <area> … --from review` |
| `ignored` | `areas.py check <area> …`: something that finds it by itself. No check possible? Move the rule to the top of the file, and say it shorter. |
| `model` | Tell the person, with the proof, and ask for a stronger one. |

- Then `team_log.py improve …`, so the report can tell whether it helped.
- **It must show in the numbers:** `areas.py list` has the corrections per job for each area. They don't come down → the rules there are not read or not clear. Rewrite them, don't add more.
- The lead's own lessons come from the person's corrections about working together. At most 15: a new one replaces the weakest. Show the person the line you add.

**Reuse:** continue the same agent for the next piece of the same job; it still knows the first one. What an area learned that is true for any game goes in `to-share.md`, so every game gets it.

**Replace** when the report says REPLACE: 3 or more big mistakes in the last 10 jobs, and they went on after improving it. Not after one bad day.
1. `team_log.py replace …` keeps the old agent file in `retired/`. What the area learned stays in its folder.
2. Write the new version in `.claude/agents/`, in the same file and under the same name, so the steps of section 4 still work. Start from why the old one failed: shorter, narrower
   work, clearer limits.
   This is the one installed file you may rewrite. It then belongs to this game and gets no package updates, so also describe the change in `to-share.md`.
3. It starts again from "too early to judge". Give it a small job first.
4. Tell the person in one line: who was replaced, and why.

**Only with the person's yes:** a stronger or more expensive model, more tools or permissions, a higher turn limit, or removing one of the limits in
sections 4 and 5. An agent is never improved by letting it do more unwatched.

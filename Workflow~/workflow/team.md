# How work is given out

The **lead** is the main session. It talks to the person, plans, gives out work, checks it and decides.

## 1. Who does it

**One developer for each role, on Opus, who builds a whole piece alone.** No seniors, no juniors, no cards. What makes a developer good is what its role's folder knows (`teams/README.md`).

| Agent | Folder | Its area |
|---|---|---|
| `team-gameplay` | `teams/game/gameplay/` | Board, moves, orders, power-ups, hints, tutorials, level flow |
| `team-events` | `teams/game/events/` | Daily challenges, weekly ranks, leagues, seasons, quests |
| `team-data` | `teams/game/data/` | Saves, currency, rewards, mail, shop, sign-in, analytics |
| `team-ui` | `teams/design/ui/` | Mock-ups, screens, popups, HUD, texts |
| `team-motion` | `teams/design/motion/` | Animation, light, particles |
| `team-performance` | `teams/quality/performance/` | Speed, memory, builds, the phone |
| `team-outside-reviewer` | `teams/quality/outside-reviewer/` | Judges work it did not make. Never fixes it. |

The line `model:` in `.claude/agents/<agent>.md` decides the model; changing it needs the person's yes. This game's own areas: `scripts/areas.py list`. Which area a file belongs to: `scripts/areas.py of <file> …`.

| Job | Who |
|---|---|
| **Small:** one place, clear answer, one class | the lead alone, with that area's folder read first |
| **One screen, feature or system** | **one** developer, all of it in one go: its layout, its script and its movement. Then the review and at most one repair (section 3) |
| **Several screens or separate pieces at once** | one developer for each piece, side by side: the same role as often as needed, each with its own files (section 5) |
| **Saved data, currency or purchases below it** | `team-data` first, with its test. The rest on top of it |

**Never more agents than there are separate pieces.** It was measured, the same Exp screen with UI and animation: one developer $0.96 and 7 minutes; with review and repair about $2.20 and 13 minutes; a lead with two seniors and three juniors $5.30 and 24 minutes, and no better in the end.

**Work in two areas:** one developer does both and reads both folders. Its role is the area where a mistake costs the player most: data, then events, then gameplay, then the rest.

**Say it at the start, in one line:** who does what, or "I do this alone, because …". The person can't see it otherwise.

## 2. The brief

An agent knows only its brief. Write all of these, or don't send it:
- **Goal:** what the player or developer gets, in one or two sentences.
- **Files:** what it may change, and what is out of scope.
- **Numbers:** exact sizes, times, values. The agent must never have to choose a rule of the game; small things it decides itself and says so.
- **Done-check:** the command or picture that proves it, and what it must show.
- **Read:** its folder is read anyway. Name only what else it needs, such as the rules of a second area.

## 3. Check it, repair it once

1. **It builds all of it in one go,** checks it, reports and ends. Only when the approach itself is in doubt, or it can't be thrown away: the smallest first piece alone, and a look at it before the rest.
2. **You look at the thing, not at the report:** the diff, the check run by you, the picture or a film of the movement.
3. **A new screen or system: one fresh `team-outside-reviewer`** (`teams/quality/outside-reviewer/rules.md`). It costs little and finds what tests don't: in the measured screen all tests passed, and it still found taps that got lost at a button's edge and a closing that nobody could see.
4. **One list of what must change:** where, what is wrong, what it must be. The same developer repairs it, once. It ended already, or has done a lot? A new one gets the list.
5. **Still not right?** Section 4.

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
- **Bad quality counts as failing.** Not right after its one repair → it moves up a step, even if it runs.
- Agents also have a hard turn limit. An agent that hits it is not simply told to continue: the lead looks at what exists,
  then makes the piece smaller or moves it up.

## 5. Working side by side

- **At most 3 agents that need Unity at the same time,** of all roles together. There is one Editor, and they stand in line for it: six once waited 7 hours together while Unity worked 2. Who only reads or writes files doesn't count.
- **No file in two briefs.** What the pieces share, such as a base class or a save format, is built first by one, and checked. Can't be split like that → one after the other.
- **Several screens of the same kind?** One first. What it got wrong goes into the folder, and the others start better.
- **Each has its own name in the AI Console** (`ui-a-4821`, `ui-b-7730`), and is rated by itself.
- **Start them in the background,** so that you hear Unity's questions and can talk to the person.
- **Only the lead runs tests in the game,** all together after a round (`testing.md`, "Tests in the running game"). Every start of the game stops everybody else.
- Take keys before changing scenes, prefabs or shared scripts, and wait once, not in a loop (the index).
- Other people's uncommitted work is left alone. Look at `git status` first.
- Agents never commit, push or start other agents.
- **Unity dialogs are yours alone.** One open dialog stops Unity for everybody, and only you can ask the person.
  1. Before the first agent starts: `unity.py dialogs` as a background command. It ends as soon as Unity asks something.
  2. **Ask the person at once,** also in the middle of other work: the text, the buttons, what you recommend, and "always, for what we start?" Start `unity.py dialogs --next` right away.
  3. They chose → `unity.py answer "<button>"`, with `--remember` if they said always. Everybody's wait goes on by itself.
  - The job has a build, or needs Unity for long? `unity.py dialogs --often` shows what came before. Ask about those while you discuss the plan, and write the answers down. You press them then without asking again.
  - No answer yet? Unity waits. Never guess, and let the others do what needs no Unity.

## 6. The agent's report

- **State:** done / stopped.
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

**A new job gets a new agent.** It reads its whole memory again at every step, so a long life is what costs. What an area learned that is true for any game goes in `to-share.md`, so every game gets it.

**Replace** when the report says REPLACE: 3 or more big mistakes in the last 10 jobs, and they went on after improving it. Not after one bad day.
1. `team_log.py replace …` keeps the old agent file in `retired/`. What the area learned stays in its folder.
2. Write the new version in `.claude/agents/`, in the same file and under the same name, so the steps of section 4 still work. Start from why the old one failed: shorter, narrower
   work, clearer limits.
   This is the one installed file you may rewrite. It then belongs to this game and gets no package updates, so also describe the change in `to-share.md`.
3. It starts again from "too early to judge". Give it a small job first.
4. Tell the person in one line: who was replaced, and why.

**Only with the person's yes:** a stronger or more expensive model, more tools or permissions, a higher turn limit, or removing one of the limits in
sections 4 and 5. An agent is never improved by letting it do more unwatched.

# The index: what you have, and when to use it

**Read this page whole at the start of every job,** the lead and every agent. It only names things; open a file when its line fits what you are about to do.
Paths are in the project's folder; `W` = `.claude/workflow`, `L` = `python .claude/library/lib.py`. On a Mac `python` is often `python3`.
After a `cd` elsewhere go back first: "can't open file" means that nothing was looked up.

## The only way of working here (mandatory)
Lead and every agent plan, build, design, animate, test and review **only** with what this page names. No other skill, plugin or agent for that, personal ones included, unless the person names one in this job. `finish.py` checks it.

## Always first
`W/project.md`: this game's facts (missing → `/project-setup`). `W/game-rules.md`, and for the lead `W/lessons/lead.md`, if they exist.
**Then the folder of the area you work in,** agent or lead: `python W/scripts/areas.py of <file>` names it (`W/teams/README.md`). Its `README.md`, rules, `checks.md`, and `learned.md`: what this game taught already.

## You are about to …
| … do this | Then use this, before anything of your own | More |
|---|---|---|
| **make something move**: open, close, press, reward, count, land, win, lose | `L best <moment>`: popup-opens, popup-closes, screen-changes, button, reward-appears, reward-flies, number-counts, lands, breaks, line-clears, hit, wrong, wins, loses, unlocks, calls, moves; **idle** = always on: shine, rays, glow | `W/preview/library.md` |
| make particles or an effect | `L best <moment>`, `L index effects`, `L index particles` | the same |
| place, line up or style a part without a design | `L index ui` | the same |
| build, re-skin or fix a screen | `/ui-setup` | `W/teams/design/ui/README.md` |
| change the play field, a level, a hint or a tutorial | its rules and checks | `W/teams/game/gameplay/README.md` |
| work on a daily, weekly or other event | its rules and checks | `W/teams/game/events/README.md` |
| **give, take, save or load what a player owns** | its rules and checks, every line | `W/teams/game/data/README.md` |
| make it faster, or build it | its rules and checks | `W/teams/quality/performance/README.md` |
| let the person choose a look, a motion or an effect; also **on a page that exists already** (made by hand → moved onto the kit first) | `/mockup`, `/animation-lab`, `/particle-lab` | `W/preview/README.md` |
| build in Unity what was picked on a page | AI Console `run ui.build`, `run motion.build`, `run fx.build`, `run ui.shot` | `W/preview/into-unity.md` |
| write a screen's logic | one C# file for page and Unity | `W/preview/logic.md` |
| build a feature | `/new-feature`: plan, one developer for each piece, one review, one repair | `W/team.md` |
| give work to an agent, or you are one | the brief, the checks, the limits | `W/team.md` |
| read an artist's delivery | `python .claude/skills/ui-setup/scripts/psd.py`: every layer of a PSD, hidden ones too | `W/teams/design/ui/art.md` |
| measure a design, compare a capture | `python .claude/skills/ui-setup/scripts/measure.py` | `/ui-setup`, "Measuring" |
| **show a page to the person** | `python W/preview/film.py check` first (the written rules, centring, tablet), then `python W/scripts/marks.py show`, and `marks.py wait` in the background: they mark, press Send, you are told | `W/preview/README.md`, "Showing it" |
| get marks made in Unity (Tools › Utility Tools › UI Marks) | `python W/scripts/marks.py wait unity`, `marks.py list` | the same |
| show a built screen | AI Console `run ui.check` first: centring and what leaves the screen, on a phone, a tall phone and a tablet | `W/teams/design/ui/layout.md` |
| send something to Unity, or wait for it | `python W/scripts/unity.py send …`, as a background command | below |
| test in the running game | `python W/scripts/unity.py tests …`, one shared run | `W/testing.md` |
| commit or hand over a changed scene | `python W/scripts/scene_diff.py <scene>`: objects that were lost | |
| know how it runs on a phone | `/phone-check` | |
| ask for an unbiased check | `/review-work` | `W/teams/quality/outside-reviewer/rules.md` |
| **say that a job is done** | `python W/scripts/finish.py`. Done = it says FINISHED | `W/testing.md` |
| say how long something took | `python W/scripts/job_time.py this`; in Unity: `times 2h` | |
| know what the person had to say twice | `python W/scripts/repeats.py`; `finish.py` shows it too | |
| **write down what a job taught**, or see how the areas do | `python W/scripts/areas.py learn …`, `areas.py list` | `W/teams/README.md` |
| see how the agents do | `/team-review`, `python W/scripts/team_log.py` | `W/team.md`, section 8 |

## One wait, not many
Unity is shared and slow, and every look at "is it done yet?" reads your whole conversation again.
- Start `unity.py send <name> <code> "refresh" "run …"` or `unity.py until <file> "<text>"` as a **background command**. You are told when it ends, also when Unity is stuck or asks something.
- Meanwhile do work that needs no Unity. No `sleep`, no loops, no second request for the same thing.
- Unity asks something → **only the main session asks the person,** at once. `unity.py answer "<button>"` presses what they chose; offer to remember it. While agents work it runs `unity.py dialogs` (`team.md`, 5), and they just wait.
- What to send: `Logs/AIConsole/AI-README.md`, only the sections you need.
- A background command that reads from the keyboard waits for ever: end it with `</dev/null`.

## Read little
- **Never open a tool's code** (`.py`, `.js`). Run it without arguments for its help. It lacks something → say so in your report.
- One section of a long file: `sed -n '/^## 4/,/^## 7/p' W/team.md`. Its headings: `grep -n '^#' file`.
- One picture that shows much (all states, about 1200 pixels wide), not many single ones. A crop only where something is doubtful.
- Commands that belong together go in one call, and print short results.

## Which file wins
The person's words now → `game-rules.md` → `project.md` → the shared files.

## Who owns which file
- **Shared** (everything the table names, the skills and the agents): Utility Tools updates them. Don't edit them here; an edited file stops getting updates.
  Only exception: replacing an agent (`team.md`, section 9).
- **This game's own** (`project.md`, `game-rules.md`, `to-share.md`, every `learned.md` and `examples.md`, `areas.json`, `learn-log.jsonl`, your own files in `parts/`, `lessons/`, `game-tests/`, `also-allowed.txt`, `marks/`, `ui-check-ok.txt`, `team-log.jsonl`, `retired/`, `../library/learned.json`): never touched by Utility Tools.

## When the person corrects something
Fix it, then write it down in the same session, so it is never said twice. `finish.py` stays open until you did.
- **How work is done in an area** → `areas.py learn <area> "<rule>" --why "<reason>"`. It says so when it is a rule already: then a check that finds it, `areas.py check`, not a second rule.
- **Taste, art, colours, story, rules of play** of this game → `game-rules.md`. One line in bold, then why, with the date; update an old one before you add one.
- A motion, light or particle → also `L learn` with their words, or `L remember` when there is no page (`preview/library.md`).
- True for any game → also in `to-share.md`, without this game's names. The person moves it into Utility Tools.

**Tell the person each new line.** They can say no.

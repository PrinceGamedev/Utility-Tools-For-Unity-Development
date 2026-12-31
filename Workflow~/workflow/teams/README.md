# Teams: one folder for each agent

Every agent has a folder with all it works by, and the folders are grouped by team. The agent `team-gameplay` has `teams/game/gameplay/`. **Whoever does the work reads the folder: the agent, or the lead when it works alone.**

| Team | Agent | Its area |
|---|---|---|
| **game** | `gameplay` | Board, moves, orders, power-ups, hints, tutorials, level flow |
| | `events` | Daily challenges, weekly ranks, leagues, seasons, quests: start, end, ranking, what was won |
| | `data` | Saves, currency, rewards, mail, shop, sign-in, analytics |
| **design** | `ui` | Screens, popups, HUD, layout, texts, languages; mock-ups |
| | `motion` | Animation, light, particles |
| **quality** | `performance` | Speed, memory, loading, textures, builds, the phone |
| | `outside-reviewer` | Judges work it did not make. Builds nothing |

This game's own areas are added below these: `python .claude/workflow/scripts/areas.py list`.

## What is in a folder
| File | |
|---|---|
| `README.md` | What is its work and what is not, how it works, what it looks at before it reports |
| `rules.md`, or several named files | Rules true for every game. From Utility Tools, updated with it |
| `checks.md` | What proves the work, as commands. A mistake that came twice ends here |
| **`learned.md`** | **This game's own:** what its work taught. Written by `areas.py learn`. Never overwritten |
| **`examples.md`** | **This game's own:** what was right the first time and liked |

A team's own page (`teams/<team>/README.md`) says how its agents work together, and holds what is true for both.

## Several agents of one role
**A role is one folder; how many work with it depends on the job.** Three independent pieces of gameplay → start `team-gameplay` three times, side by side. All three read the same folder, so all three know the same.

- **Each gets its own piece and its own files.** No file in two briefs. Can't be split like that → one after the other.
- **What they share comes first:** a common script, a save format, a base class. One builds it, the lead checks it, then the others start.
- **The same kind of work for all?** One does the first piece alone. What it got wrong goes into the folder, and the others start better.
- **Each has its own name in the AI Console** (`gameplay-a-4821`, `gameplay-b-7730`), and is rated by itself.
- **At most 3 agents need Unity at the same time, of all roles together** (`team.md`, section 5). More pieces wait.
- **Only the lead writes into the folder,** after all have reported. So nobody overwrites what another one learned.
- **Not for one bug,** and not for steps that need each other: more agents then only cost more.

**More agents of a role is not a new role.** A role is split when its folder knows too much to be read each time, such as gameplay into board and tutorials: `areas.py suggest` says when.

## How an agent learns
It remembers nothing between jobs. It gets better only when its folder does. So at the end of every job:

| What happened | What is written |
|---|---|
| The person corrected something, in the chat or as a mark | `areas.py learn <area> "<rule>" --why "<reason>"` |
| A bug was found and its cause proven | the same, with `--from bug`: how to avoid the cause |
| Work was sent back, or a review found something | the same, with `--from review`, if a rule could have prevented it |
| **It was a rule already** | **no second rule.** A check that finds it by itself: `areas.py check <area> "<what>" "<command>"` |
| It was right the first time, and they liked it | `areas.py good <area> "<what, and where it is>"` |
| Nothing for next time | `areas.py nothing "<why>"` |

`finish.py` does not say FINISHED while a correction has none of these. **Tell the person each new line,** so they can say no.
A rule says what to do, then why. It is about a kind of mistake, never about one file. True for any game? Also in `to-share.md`, without this game's names.

## A new area
Work that fits no area is counted by itself. After 3 such jobs around the same folders, `areas.py suggest` (and `finish.py`) proposes one; folders that were always worked on together are proposed as **one** area. A feature is not an area: its screen, its motion and its rewards belong to agents that are there. **Ask the person.** Yes → `areas.py new <name> --team <team> --what "…" --files "<folder or pattern>"` makes its
folder, its agent and its place in the table. Then fill its rules from those jobs, never from imagination.
The other way too: an area without work in 10 jobs is proposed for merging, and one with more than 40 learned rules for splitting. Nothing is made, merged or split without a yes.

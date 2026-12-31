# Teams: one folder for each area

**The lead** (the main session) owns the goal. Every area has **one Senior**, who thinks and reviews, and **Juniors**, who build. `team-gameplay-sr` has `teams/game/gameplay/` and reads it once; what counts for a piece it writes on the card, and `team-gameplay-jr` reads only that. The lead reads the folder too when it works alone.

| Team | Area | What belongs to it |
|---|---|---|
| **game** | `gameplay` | Rules of play, moves, level start and end, tutorials, hints, power-ups, and this game's own play field |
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
| `README.md` | What is its work and what is not, how it works, what is looked at before it is handed over |
| `senior.md` | What only the Senior decides here, how the work is usually split, and what goes on a Junior's card |
| `rules.md`, or several named files | Rules true for every game. From Utility Tools, updated with it |
| `parts/` | Rules for one part of the area. Parts every game has come from Utility Tools, such as `tutorial.md`; **this game's own**, such as its play field, are added here |
| `checks.md` | What proves the work, as commands. A mistake that came twice ends here |
| **`learned.md`** | **This game's own:** what its work taught. Written by `areas.py learn`. Never overwritten |
| **`examples.md`** | **This game's own:** what was right the first time and liked |

A team's own page (`teams/<team>/README.md`) says how its agents work together, and holds what is true for both.

## Parts: what every game has, and what only this one has
Utility Tools has only what every game needs: tutorial and levels, rewards, shop, saves, analytics, ranking, speed, pictures, builds. **What is special here is a part of its own:** `areas.py part gameplay board --what "the merge board" --files "Board/,Grid/"` makes `parts/board.md`, with how it works in
this game and the rules its jobs taught. `/project-setup` proposes the first ones; `areas.py suggest` finds more from the work. Always after the person's yes.

## Several Juniors at once
One area, as many Juniors as there are independent cards. Each gets a card with the rules that count, and ends after it. What they share is built first, by one of them. **Only the Senior writes into the folder,** after they reported, so nobody overwrites what another one learned. Not for one bug, and not for steps that need each other: more
agents then only cost more.

## How an area learns
Agents remember nothing between jobs. They get better only when the folder does. So a Senior before it hands over, and the lead at the end:

| What happened | What is written |
|---|---|
| The person corrected something, in the chat or as a mark | `areas.py learn <area> "<rule>" --why "<reason>"` |
| A bug was found and its cause proven | the same, with `--from bug`: how to avoid the cause |
| A Junior got stuck, a card came back, or a review found something | the same, with `--from review`, if a rule could have prevented it |
| **It was a rule already** | **no second rule.** A check that finds it by itself: `areas.py check <area> "<what>" "<command>"` |
| It was right the first time, and they liked it | `areas.py good <area> "<what, and where it is>"` |
| Nothing for next time | `areas.py nothing "<why>"` |

`finish.py` does not say FINISHED while a correction has none of these. **Tell the person each new line,** so they can say no.
A rule says what to do, then why. It is about a kind of mistake, never about one file. True for any game? Also in `to-share.md`, without this game's names.

## A new area
Work that fits no area is counted by itself. After 3 such jobs around the same folders, `areas.py suggest` (and `finish.py`) proposes one; folders that were always worked on together are proposed as **one** area. A feature is not an area: its screen, its motion and its rewards belong to agents that are there. **Ask the person.** Yes → `areas.py new <name> --team <team> --what "…" --files "<folder or pattern>"` makes its
folder, its Senior and Junior, and its place in the table. Then fill its rules from those jobs, never from imagination.
The other way too: an area without work in 10 jobs is proposed for merging, and one with more than 40 learned rules for splitting. Nothing is made, merged or split without a yes.

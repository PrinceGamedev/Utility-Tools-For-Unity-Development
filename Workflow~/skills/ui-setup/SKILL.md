---
name: ui-setup
description: Build, re-skin or fix a game screen, popup or HUD part in this Unity project from a design (mock-up, art files or a screenshot), and check it against that design before showing it. Use when the user gives a UI design or art, says "set up this screen", "new design for X", "match the reference", or says that something in the UI looks wrong, is not centred or animates badly.
argument-hint: "<screen> [path to the design or art]"
---

# UI setup

The person compares your screen with the design zoomed in. Every wrong pixel is another round. So: measure, build, look at it
yourself, compare in numbers, and only then show it.

**Read first:** the index, `.claude/workflow/README.md`, and what it says to read always (`project.md` missing → do `/project-setup` first). Then
`.claude/workflow/teams/design/ui/rules.md`, `checks.md` and, if it exists, `learned.md` beside it, and only the files there for the parts of this job.

## Pick the path
- **A fix on an existing screen:** measure the wrong part, find the cause, fix, go to step 5. You do it yourself, no agents.
- **Same family as a finished screen:** reuse its parts and builder. Measure only what differs.
- **A picked mock-up** (`picked_….json` beside its `preview.html`): `.claude/workflow/preview/into-unity.md` builds it with one command. Then only steps 6 and 8, and the game's script.
- **A new kind of screen:** all steps. No design at all → `/mockup` first.

## Steps
1. **Understand, then ask once.** Read the current screen's script and what it does on open and close. Find the art. List what the design
   doesn't show and what it drops. One message: what you understood, what you found, your questions, each with your recommendation.
   No question that matters → say what you decided and go on.
2. **Bring the art in** (`art.md` there): originals untouched in the artist folder, a script makes the sprites.
3. **Measure** every place, size, font size and colour with the script below. Write the numbers down; they are the builder's brief.
4. **Build with an Editor script**, not by hand, so a fix is a rerun. It has an `[AgentCommand]`, reuses the shared parts, and gives
   the same result each time it runs. A rebuild must keep what other tools added to the screen.
5. **Look.** `refresh`, `run <builder>`, `run ui.check <name>` (centring, tablet), then take a picture (AI Console `screenshot game`; it needs a Game view at the design's size, so
   `ask` for that once). Compare numbers first, then enlarged pairs. Fix and repeat, within the limits in `team.md` section 4.
6. **Every state and shape** from `testing.md`, "Screens". Real taps in Play Mode.
7. **Motion** (`teams/design/motion/motion.md`), after the still picture matches. For every opening, press and reward: `lib.py best <moment>` first (the index).
8. **Finish** (`rules.md` there, "Finishing"). Rate every piece an agent did, act on big mistakes (`team.md`, sections 8 and 9), then `python .claude/workflow/scripts/finish.py` until it says FINISHED.

## Who does it
You are the lead: steps 1 to 3 and all checks are yours. For a new screen, steps 4 to 7 are a part for `team-ui-sr` (`team.md`, section 3), who
writes the cards with your numbers and starts Juniors on them:
- **First piece:** the background, the main panel, the title and one row or button, still. Check it, and get an outside review
  (`teams/quality/outside-reviewer/rules.md`) before the rest.
- Then the remaining parts, the other states, the motion. One piece at a time.
- An outside review of the finished screen.

## Measuring
`python "${CLAUDE_SKILL_DIR}/scripts/measure.py" <command> …` (no arguments prints the help; needs `numpy`, `pillow`, and `opencv-python` for `match`)

| Need | Command |
|---|---|
| Where a picture sits, and its scale | `match design.png sprite.png [--region x0,y0,x1,y1] [--scales 0.4:0.6]` |
| Text box and letter height | `text design.png x0,y0,x1,y1 --cap <ratio from project.md>` |
| A part's edges by its colour | `color design.png x0,y0,x1,y1 R,G,B` |
| Colours in an area | `colors design.png x0,y0,x1,y1` |
| Is a line centred, and its gaps | `line capture.png y0,y1` |
| Does each part sit where the design has it? | `same design.png capture.png name:x0,y0,x1,y1 …` |
| Where every sprite of a folder sits | `match design.png <folder>` |
| Design and capture enlarged, one above the other | `pair design.png capture.png x0,y0,x1,y1 out.png` |

- `match` is for detailed pictures. For flat panels use `color`, then slide the file over the design until nothing differs.
- A box that touches the region's edge was cut off. Widen the region.
- The design and the capture must have the same size before they are compared.

## Showing it
Lead with the state: what is built, what matches, **what you did not see**. Then the differences from the design and what you decided. Send the
comparison picture. Don't commit unless asked.

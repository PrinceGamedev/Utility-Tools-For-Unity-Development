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
| `/ui-setup <screen>` | Builds or fixes a screen from a design: measure, build, look, compare, fix |
| `/new-feature <goal>` | Plans a feature, builds it piece by piece, checks each piece before the next |
| `/review-work [what]` | An unbiased check, of finished work or work in progress |
| `/team-review [days]` | How each agent does over time, where the time goes, and what to improve. Also the place for your feedback on the lead |

You can also just ask in your own words; the agent picks the command that fits.

## Agents

| Agent | Model | Job |
|---|---|---|
| `team-developer`, `team-ui-builder` | Sonnet | Normal work from a clear brief |
| `team-sr-developer` | Opus | Hard or risky work, and what the others failed at |
| `team-outside-reviewer` | Opus | Judges work it did not make. It has no edit tools. |

Your main session is the lead: it plans, checks and talks to you. Run it on a strong model. On a cheaper one, `team-sr-developer` does the checks.

## How it keeps quality without wasting work

- **Checked while it is made.** An agent builds a small first piece and stops. The lead opens the real result before anything is built on it.
- **No endless loops.** After 2 failed tries at the same problem an agent must stop and say what it tried. The work moves up to a stronger
  model with that list. A turn limit in each agent file stops one that doesn't obey.
- **Unbiased review.** For big work, a new agent gets the goal and the result, but not who made it, how, or what anyone thinks of it. It
  looks after the first piece and at the end.
- **Three levels of testing**, so a small fix gets a quick check and only big work gets a full session, by someone who did not build it.
- **Done means seen working.** Every report says what was checked, with real results, and what was not.

## How the team gets better

An agent remembers nothing between jobs, so what improves is its instructions, its brief and its model.

- **Every piece is rated** by whoever checked it, never by whoever made it. The checker enters facts (sent back, moved up, big mistakes and their cause, time,
  tokens); a script works out a score from 1 to 5. A mistake caused by a bad brief counts against the lead, not the agent.
- **After a big mistake** its cause is fixed before that agent's next job, as one short lesson in `workflow/lessons/<agent>.md`.
- **Each level improves the one below.** You improve the lead, by telling it what was wrong. The lead improves the others.
- **Good agents are reused**, chosen by their score in that area. One that keeps making big mistakes after being improved is **replaced**: the old
  version is kept in `workflow/retired/`, and a new one is written under the same name.
- A stronger model, more tools or a higher turn limit always needs your yes.

**Where the time goes:** the AI Console command `times` adds up every request, from a one-second command to a long test session. It also points out a command
that keeps failing, and a Unity session that has become slow. `/team-review` reads both reports together.

The scripts need Python 3.

## What is shared and what belongs to a game

| In `.claude/` | Whose |
|---|---|
| `skills/`, `agents/`, `workflow/team.md`, `testing.md`, `review.md`, `ui/` | The package's. Updated with it. |
| `workflow/project.md` | The game's facts, written by `/project-setup` |
| `workflow/game-rules.md` | Corrections that are true for this game only |
| `workflow/to-share.md` | Corrections that would help every game, waiting to be added to the package |
| `workflow/team-log.jsonl`, `lessons/`, `retired/` | Ratings, what each agent learned here, and replaced agents |

**Your files are safe.** The installer records what it wrote. A file you edited, or already had under the same name, is never overwritten or
deleted; the settings page shows it as *yours*. An edited file gets no more updates; delete it and press **Update** to get the package's back.

A merge can damage `workflow/installed.json`. Nothing is lost: press **Update**, and it is written again. If files you never edited are then listed
as *yours*, delete those and press **Update** once more.

With **Keep sections up to date** on (AI Console settings), unedited files follow package updates by themselves.

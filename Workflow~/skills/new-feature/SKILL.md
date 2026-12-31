---
name: new-feature
description: Plan and build a feature or a larger change in this Unity game with the team - the main session leads, agents build it piece by piece, each piece is checked before the next. Use when the user asks for a new system, feature or game mode, or a change that touches several files. Not for one-line fixes.
argument-hint: "<what the player should get>"
---

# New feature

**Read first:** the index, `.claude/workflow/README.md`, and what it says to read always (`project.md` missing → do `/project-setup` first), then `team.md` and
`testing.md`. For screens also use `/ui-setup`, for a new look `/mockup`, `/animation-lab` or `/particle-lab` first.

You are the **lead**.

1. **Understand.** Say in one or two sentences what the player gets. Read the code it touches and every place that uses it. Find what already exists.
2. **Ask once,** only what is the person's to decide: rules of play, rewards, look, order. Each with your recommendation. Never change a rule of
   the game that was not named.
3. **Plan.** Pieces that can each be run or seen, the riskiest first. For each: files, the done-check, its area (`areas.py of <file>`) and so its agent. Say in one line who does what. Say what you leave out.
   For a big job show the plan in a few lines and wait for a yes, unless the person already told you to build it.
4. **Build piece by piece** (`team.md`, sections 2 to 4): brief → first piece → your own check → go on, fix, or stop. Different files can be built
   side by side.
5. **Review.** Big job: outside review after the first piece and at the end (`teams/quality/outside-reviewer/rules.md`).
6. **Test:** a full session for a big job (`testing.md`), by an agent that did not build it.
7. **Finish.** Update the system's doc. What the job taught goes into its area's folder (`areas.py learn`, `teams/README.md`). Every piece an agent did is rated, and big mistakes are acted on (`team.md`,
   sections 8 and 9). Then `python .claude/workflow/scripts/finish.py` until it says FINISHED.
8. **Tell the person:** what works now, how to see it, what was tested with real results, what was not, what is theirs to decide.

Simple beats clever: reuse what exists, no options nobody asked for. Don't commit unless asked.

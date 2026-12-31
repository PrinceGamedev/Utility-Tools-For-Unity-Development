---
name: new-feature
description: Plan and build a feature or a larger change in this Unity game with the team - the main session plans with the user and leads, each area has a Senior who decides and reviews and Juniors who build, and a board shows what is done. Use when the user asks for a new system, feature or game mode, or a change that touches several files. Not for one-line fixes.
argument-hint: "<what the player should get>"
---

# New feature

**Read first:** the index, `.claude/workflow/README.md`, and what it says to read always (`project.md` missing → do `/project-setup` first), then `team.md` and
`testing.md`. For screens also use `/ui-setup`, for a new look `/mockup`, `/animation-lab` or `/particle-lab` first.

You are the **lead**.

1. **Understand.** Say in one or two sentences what the player gets. Read the code it touches and every place that uses it. Find what already exists.
2. **Ask once,** only what is the person's to decide: rules of play, rewards, look, order. Each with your recommendation. Never change a rule of
   the game that was not named.
3. **Plan with the person** until it is clear, then write it on the board (`team.md`, section 3): `tasks.py new`, `job.md`, and one part for each area it touches. A weekly leaderboard has a data part, a rules part, a screen part and a motion part. Write on each
   what it gets from and gives to the others. Riskiest first. Say what you leave out, and in one line who does what on which model. Small, in one place → do it yourself, no board.
4. **Start each area's Senior** when its turn comes. It writes the cards, starts Juniors and reviews them; you review the whole part, `tasks.py ok` or `back`. `tasks.py show` says what is done and what is not.
5. **Review.** Big job: outside review after the first piece and at the end (`teams/quality/outside-reviewer/rules.md`).
6. **Test:** a full session for a big job (`testing.md`), by an agent that did not build it.
7. **Finish.** Update the system's doc. What the job taught goes into its area's folder (`areas.py learn`, `teams/README.md`). Big mistakes are acted on (`team.md`, sections 8 and 9). Close the job (`tasks.py close`). Then `python .claude/workflow/scripts/finish.py` until it says FINISHED.
8. **Tell the person:** what works now, how to see it, what was tested with real results, what was not, what is theirs to decide.

Simple beats clever: reuse what exists, no options nobody asked for. Don't commit unless asked.

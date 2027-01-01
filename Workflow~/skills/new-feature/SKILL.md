---
name: new-feature
description: Plan and build a feature or a larger change in this Unity game - the main session plans with the user, one developer builds each piece, then it is checked, reviewed and repaired once. Use when the user asks for a new system, feature or game mode, or a change that touches several files. Not for one-line fixes.
argument-hint: "<what the player should get>"
---

# New feature

**Read first:** the index, `.claude/workflow/README.md`, and what it says to read always (`project.md` missing → do `/project-setup` first), then `team.md` and
`testing.md`. For screens also use `/ui-setup`, for a new look `/mockup`, `/animation-lab` or `/particle-lab` first.

You are the **lead**.

1. **Understand.** Say in one or two sentences what the player gets. Read the code it touches and every place that uses it. Find what already exists.
2. **Ask once,** only what is the person's to decide: rules of play, rewards, look, order. Each with your recommendation. Never change a rule of
   the game that was not named.
3. **Plan,** and agree on it with the person before anything is built. One screen, feature or system is **one** piece for one developer. Several that don't share files → one developer each, side by side. For each: files, the done-check, its area (`areas.py of <file>`). Say in one line who does what, and what you leave out.
4. **Build** (`team.md`, sections 2 and 3): the brief, then all of it in one go. What others need comes first: saved data before the screen that shows it.
5. **Look at it yourself, then one outside review** for a new screen or system (`teams/quality/outside-reviewer/rules.md`), then one repair with one list.
6. **Test:** a full session for a big job (`testing.md`), by an agent that did not build it.
7. **Finish.** Update the system's doc: one page for each system, with its design and what is still open. No separate plan or hand-over files; what one of them says goes into that page, and it goes. What the job taught goes into its area's folder (`areas.py learn`, `teams/README.md`). Every piece an agent did is rated, and big mistakes are acted on (`team.md`,
   sections 8 and 9). Then `python .claude/workflow/scripts/finish.py` until it says FINISHED.
8. **Tell the person:** what works now, how to see it, what was tested with real results, what was not, what is theirs to decide.

Simple beats clever: reuse what exists, no options nobody asked for. Don't commit unless asked.

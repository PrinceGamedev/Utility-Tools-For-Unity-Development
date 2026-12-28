# How work is done here

Shared rules for every game, installed by Utility Tools. Read only the file your job needs.

| File | Read it when |
|---|---|
| `project.md` | Always, first. This game's facts: canvas, fonts, folders, tools. Missing? Run `/project-setup`. |
| `game-rules.md` | Always, after `project.md`, if it exists. Corrections that are true for this game only. |
| `team.md` | An agent does part of the work, or you are that agent. Sections 8 and 9: rating and improving. |
| `lessons/<your name>.md` | Before you start, if it exists. The lead's is `lessons/lead.md`. |
| `testing.md` | Before you call anything done |
| `review.md` | You ask for a review, or you are the reviewer |
| `tools.md` | Before you use a tool: every command in one line each |
| `preview/library.md` | Before you design a motion, an effect or a layout: the best known ones, and pieces to combine |
| `preview/logic.md` | A screen that does more than open and close: one C# file for page and Unity |
| `preview/into-unity.md` | Something picked on a page goes into Unity: built from its data |
| `preview/README.md` | A mock-up, animation lab or particle lab: a browser page to choose from before Unity |
| `ui/README.md` | Any screen, popup or HUD work. It says which other `ui/` file to read. |

## Which file wins
The person's words now → `game-rules.md` → `project.md` → the shared files.

## Who owns which file
- **Shared** (`team.md`, `testing.md`, `review.md`, `ui/`, `preview/`, `tools.md`, and the installed skills and agents): Utility Tools updates them.
  Don't edit them here. An edited file stops getting updates. Only exception: replacing an agent (`team.md`, section 9).
- **This game's own** (`project.md`, `game-rules.md`, `to-share.md`, `lessons/`, `team-log.jsonl`, `retired/`, and `../library/learned.json`): never touched by Utility Tools.

## When the person corrects something
Fix it, then write the rule down in the same session, so it is never said twice:
- True for this game only (its art, colours, story, rules of play) → `game-rules.md`.
- A motion, particle or layout: it is kept by itself when you run `lib.py learn` with their answer (`preview/library.md`).
- Another rule that is true for any game → also add it to `to-share.md`, without this game's names. The person moves it into Utility Tools.

One rule = one line in bold, then why, with the date. Before adding one, look for a rule it changes and update that instead.

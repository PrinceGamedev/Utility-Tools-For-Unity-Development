---
name: mockup
description: Show a game screen, popup or HUD part as a clickable browser page with the game's own art and several different designs, so the person picks before anything is built in Unity. Use when the user says "mockup", "mock-up", "show me options", "design a screen", or wants a new screen and has no finished design for it. With a finished design, use ui-setup.
argument-hint: "<screen> [idea, art or reference]"
---

# Mock-up

Result: one page with 3 different designs (or as many as the person asked for) that work, and a picked one with exact numbers for `/ui-setup`.

**Read first:** `.claude/workflow/project.md` (missing → do `/project-setup` first), `game-rules.md` and `lessons/lead.md` if they exist,
`.claude/workflow/preview/README.md` and `library.md` beside it, and `.claude/workflow/teams/design/ui/rules.md` with its `layout.md`, `text.md` and `controls.md`, and `learned.md` and `examples.md` beside it, if they exist. Agents: `team.md`.

1. **Understand.** What must the player know and do here? Read the code or the similar screen: real prices, rewards, names, states. List every state:
   empty, full, locked, done, not enough money, the longest text and largest number.
2. **Ask once,** only what changes the design, each with your recommendation. Otherwise say what you assumed.
3. **Find the art:** what the game has, and the newest finished screen, whose panels, buttons and lettering you use. A reference from another game is a mood, not a source.
4. **Write the three ideas in one line each** before building. They differ in what comes first, how it is arranged or what the player does, not in colours.
5. **An old page made by hand exists?** Move it onto the kit first (`preview/README.md`, "Rules"). **Build** from `${CLAUDE_SKILL_DIR}/starter.js`. First only the first idea in its normal state: check it, then the others and all the states.
   Does it do more than open and close? Write its logic as one C# file now (`preview/logic.md`): the page runs it, and Unity uses the same file. It stays out of `Assets/` until the pick, so Unity compiles nothing meanwhile.
6. **Look** (`check`, `play`, `sheet`, `--crop`): every version, every state, every screen shape. Compare lettering, boxes and buttons with the picture of the newest finished screen
   (`project.md`), enlarged. No picture → take one first (AI Console `screenshot game`), or say that nothing was compared.
7. **Show it** with `marks.py show`, and `marks.py wait` in the background (`preview/README.md`, "Showing it"). Three lines at most: what differs, which one you would take and why, which art is a stand-in. The person rates and marks on the page and presses Send.
8. **Next round** until one is picked. After every answer: `lib.py learn` (`library.md`), and `picks.md`. Mixes ("A with C's button") are a new version, not a guess in Unity.
9. **Build it,** when they say yes: `preview/into-unity.md`. One command makes the prefab with every state and motion, one compares it with the page. Then only the game's script: real values, what the
   buttons do, sounds, focus, the back key. Stand-in art is listed; ask for the real one.

**Who does it.** You are the lead: steps 1 to 4, all checks and the person are yours. For a whole screen, 5 and 6 are a part for `team-ui-sr` (`team.md`, section 3): it decides each version, and
Juniors build one version each. Do a small part yourself.

Motion here is simple: parts arrive in order, buttons answer. A special moment gets its own `/animation-lab`.
Change nothing in `Assets/`. Don't commit unless asked.

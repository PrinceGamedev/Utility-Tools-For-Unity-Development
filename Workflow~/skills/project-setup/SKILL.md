---
name: project-setup
description: Learn this Unity game once and save its facts, so every other command (/ui-setup, /new-feature, /review-work) already knows it. Use in a new project, when .claude/workflow/project.md is missing or out of date, or when the user says "set up this project" or "learn this project".
argument-hint: "[what changed, to refresh only that]"
---

# Project setup

Result: `.claude/workflow/project.md`, short and true, with the person asked at most once.

1. **Already there?** If `.claude/workflow/project.md` exists, read it and check its facts against the project. Change only what is
   wrong or empty. Never remove a line marked **(asked)** without asking.
2. **Look, don't ask.** Read `.claude/workflow/project-template.md` and find what you can:
   - `ProjectSettings/ProjectVersion.txt`, `ProjectSettings/ProjectSettings.asset` (platforms, `m_ActiveColorSpace`: 0 = Gamma, 1 = Linear),
     `Packages/manifest.json` (render pipeline, input, tween library), `ProjectSettings/EditorBuildSettings.asset` (scenes).
   - The main folders, the docs folder, and the project's own `CLAUDE.md` or `AGENTS.md`. Those win over a guess.
   - Canvas: `m_ReferenceResolution` and `m_MatchWidthOrHeight` in scenes and prefabs. Several values? Note the one most screens use.
   - Text and buttons: which component, font and button script the newest screens use. Measure the font's capital height ÷ size if you can.
   - **DOTween:** `Assets/Plugins/Demigiant/DOTween/DOTween.dll` and `DOTWEEN` in the define symbols of `ProjectSettings.asset`. Every animation is played by it. Missing → tell the person to install it from the Asset Store (free, or Pro) and
     to press "Setup DOTween" in Tools > Demigiant > DOTween Utility Panel.
   - Effects: the folder with the particle prefabs, the script that plays them, and what draws particles over the UI.
   - A picture of the newest finished screen, from the docs folder. None → offer to take one through the AI Console (`screenshot game`) and keep it in the docs folder.
   - **Areas** (`.claude/workflow/teams/README.md`): run `python .claude/workflow/scripts/areas.py of` on a few scripts of each main code folder. A folder that lands in the wrong area or in none → `areas.py folder <path> <area>`.
   - **What only this game has,** such as its play field (a merge board, a road, a card table) or a mode of its own: propose it as a part of its area in step 3, and after a yes make it with `areas.py part`. Fill "How it works here" from the code, 10 lines at most.
   - Tests: `*.asmdef` files that reference the test runner.
   In a big project search with exact patterns. Never open whole scene or prefab files.
3. **Ask once,** only what the files can't tell and the next job needs. Usually: the weakest phone to support, who decides and who
   draws, and what must never change without asking. Give your best guess for each. If the project is empty, ask what the game is and
   for the canvas size, and suggest 1080×1920 for a portrait phone game.
4. **Write `project.md`** in the template's form, under about 80 lines. Mark each fact **(found)** or **(asked)**, and an unanswered one **(not known)**.
   Never write a guess as a fact.
5. **Point to it.** If the project has a `CLAUDE.md` without a line about `.claude/workflow/`, offer this line and add it only on a yes. Without it a session knows only the commands' names, not what is there:
   "How we work: read `.claude/workflow/README.md`, the index of everything there is, before every job. Then only the files the job needs."
6. **One way of working.** `python .claude/workflow/scripts/finish.py --others` lists skills and agents in `.claude/` that are not from Utility Tools. Read each: what only this game knows goes into its own files here (`teams/<area>/parts/<name>.md`,
   `game-rules.md`, `project.md`), and everything that points to the old one is changed. Then propose to remove it; do it on a yes. One that does something Utility Tools doesn't (commits, a publisher's upload) may stay: its name in `.claude/workflow/also-allowed.txt`.
7. **Tell the person** in a few lines: what you found, what is still unknown, and the commands they can use now.

Don't change game files, settings or packages here.

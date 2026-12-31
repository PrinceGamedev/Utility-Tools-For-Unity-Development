---
name: particle-lab
description: Try out a particle or light effect as several different versions in a browser page on the game's real screen, let the person rate and pick, then build only the picks in Unity as prefabs with the same numbers. Use when the user says "particle lab" or "FX lab", or wants a burst, blast, sparkle, dust, trail, glow, confetti or any visual effect designed or improved.
argument-hint: "<moment or object> [reference video or mood]"
---

# Particle lab

Result: picked effects as prefabs in the game, the same as on the page, within the phone's budget.

**Read first:** `.claude/workflow/project.md` (missing → do `/project-setup` first), `game-rules.md` and `lessons/lead.md` if they exist,
`.claude/workflow/preview/README.md` and `library.md` beside it, `.claude/workflow/preview/particles.md`, `.claude/workflow/teams/design/motion/effects.md`, and `learned.md` and `examples.md` beside it, if they exist. Agents: `team.md`.

1. **Understand.** What makes the effect, of what is it made, how often does it play and how many at once? Find the effects the game has: this moment needs its own, not a copy.
2. **A reference video?** Read it with `film.py video`: what happens to the thing itself, what flies, how long, in what order.
3. **Write the versions down first,** as layers with times: **the thing itself** (flash, squash, breaks) → **its material** (what this thing would throw: crumbs, drops, splinters, fluff) → **a
   little light or dust**. Particles alone never carry a moment. Versions differ in what the material does, not in amount. **Take the library's effects and particles first** and combine them.
4. **An old page made by hand exists?** Move it onto the kit first (`preview/README.md`, "Rules"). **Build** from `${CLAUDE_SKILL_DIR}/starter.js`, on the real background with the real object in its real size. One version first, check it, then the others. The object in several
   colours or kinds → make them `states`. How long it may take → `longest`. Many at once → show the heaviest case as a `moment` too.
5. **Look:** `check` counts the particles alive. A `sheet`, then `--crop` around the effect at the moment of the hit. Every bit fades in and out (pieces of the object itself start fully there), no square edge shows, no number or face is covered.
6. **Show it** with `marks.py show`, and `marks.py wait` in the background (`preview/README.md`, "Showing it"), one line per version, which you would take, and which needs more than particles to build (its own pieces, free drawing). Say that you saw frames, not motion. The person rates; several can be picked, for example two that take turns.
7. **Next round** until picked. Write the answers in `picks.md`. "Too flashy" = fewer, smaller, softer, not only paler. "All look the same" = the material must behave differently.
   After every answer: `lib.py learn` (`library.md`).
8. **Build the picks in Unity:** `preview/into-unity.md`. `motion.build` plays the thing's own movement and its particles together; `fx.build` makes pooled Particle Systems for what plays very often.
9. **Connect and prove.** Started by the game's own call, at the contact. `film.py compare` or frames in the game beside the sheet's. Playing it changes no game state and nothing waits for it.
10. **Phone.** As soon as the person says the effect is final: `/phone-check`. Without it the effect is not finished.

**Limits:** 300 particles alive on the whole screen, about 30 per burst, unless `project.md` says otherwise. Large see-through pictures cost more than many small ones.

**Who does it.** You are the lead: 1, 2, the checks and the person are yours. The versions (3 to 5) and the prefabs (8) are a part for `team-motion-sr` (`team.md`, section 3): it decides the layers, Juniors build one version each. The area that starts the effect (`areas.py of <file>`) connects them (9).
 Don't commit unless asked.

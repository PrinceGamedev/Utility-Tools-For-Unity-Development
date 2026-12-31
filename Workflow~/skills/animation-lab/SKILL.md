---
name: animation-lab
description: Try out an animation as several clearly different versions in a browser page, with exact times and curves, so the person rates and picks before it is built in Unity. Use when the user says "animation lab", asks to add or improve the animation of a screen (also together with a finished design), wants an entrance, reward, celebration, press, transition or character move designed, or says an animation feels jerky, slow, simple or lifeless and small fixes did not help.
argument-hint: "<moment> [what is wrong with it now, or a reference video]"
---

# Animation lab

Result: a picked motion with its exact numbers, then the same motion in the game.

**Read first:** `.claude/workflow/project.md` (missing → do `/project-setup` first), `game-rules.md` and `lessons/lead.md` if they exist,
`.claude/workflow/preview/README.md` and `library.md` beside it, `.claude/workflow/teams/design/motion/motion.md`. With particles also `teams/design/motion/effects.md` and `preview/particles.md`. `learned.md` and `examples.md` beside it, if they exist. Agents: `team.md`.

1. **Understand the moment.** What just happened, how often does it happen, and what must the player feel? **That sets the strength:** many times a minute is light and under 0.3 s,
   a few times a session gets a clear hit, a rare win gets a full story. Read what plays now, and what plays right before, after and at the same time.
2. **A reference video?** Read it with `film.py video` before designing: write down when each part starts, its longest, highest and smallest point, and where it settles.
3. **Choose library pieces for every version** (`library.md`): which ones, joined at which hits. Then its time table, and only then build:
   `0.00–0.12 squash to 0.85 high, OutQuad · 0.12–0.45 up 160, turn 8° · 0.45 lands, squash 0.9, dust to both sides · 0.45–0.70 settles, OutBack`.
   Each has: get ready → act → hit → settle. Without this you get the last animation again.
4. **An old page made by hand exists?** Move it onto the kit first (`preview/README.md`, "Rules"). **Build** from `${CLAUDE_SKILL_DIR}/starter.js`, on the real screen around it, not on an empty page. One version first, check it, then the others.
5. **Look:** `check` finds jumps. Then a `sheet` of 12 frames or more, and `--crop` on the moving part. No part may be cut off, cover a text, appear without a move, or be in two places.
6. **Show it** with `marks.py show`, and `marks.py wait` in the background (`preview/README.md`, "Showing it"). One line per version, and which you would take. Say that you saw frames, not motion. The person rates and presses Send.
7. **Next round.** Change what the words point to: "jerky" = too many turns or a jump, "slow" = the wait before the hit, "simple" = only one property moves, "not in sync" = the
   effect is not on the contact. **Rejected twice → ask for a recording** of a motion they like, and copy its times.
   After every answer: `lib.py learn` (`library.md`).
8. **Build the pick in Unity:** `preview/into-unity.md`, `motion.build` for things that exist, `ui.build` for a new screen. No tween is written by hand.
9. **Prove it:** `ui.shot` and `film.py compare`, or frames from the running game. Then `testing.md`, "Motion": started by the game's own call, fast taps, leaving in the middle, twice in a row. A heavy one gets a `/phone-check`.

**Who does it.** You are the lead: 1, 2, the checks and the person are yours. `team-motion` designs and builds the versions (3 to 5). Building (8) is a few commands: do it yourself. Rate the work (`team.md`, section 8). Don't commit unless asked.

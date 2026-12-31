---
name: phone-check
description: Measure how the game really runs on a connected Android phone - frames per second, hitches, each effect's cost, errors, memory and heat - find the cause of what is slow, and prove the fix with a second measurement. Use after a new or changed visual effect is final, before a release, or when the user says "phone check", "it lags on the phone", "check performance" or "FPS".
argument-hint: "[effect, screen or complaint]"
---

# Phone check

The Editor says nothing about speed. Only the phone does, and only numbers from before and after prove a fix.

**Read first:** `.claude/workflow/project.md` (the weakest phone to support), `game-rules.md` and `lessons/lead.md` if they exist, `.claude/workflow/testing.md`, "Always",
and `.claude/workflow/teams/quality/performance/rules.md`, with `learned.md` beside it if it exists.

The script is (on a Mac often `python3`) `python "${CLAUDE_SKILL_DIR}/scripts/phone.py"` (no arguments prints the help; run it in the project folder). It needs nothing in the game. Android only:
for an iPhone, say so, and use Xcode's Instruments with the person.

1. **`info` first.** Phone, app, version, whether it is a development build. Then ask **once** for everything that is missing: the phone on USB with debugging allowed, the build that has the change
   installed, the phone warm and off the charger's fast mode if they can. A strong phone proves nothing about weak ones: say which one was measured.
2. **What must be seen.** Write the list: each new effect at least 5 times, the heaviest real case (full board, several at once), one normal minute.
3. **Let the phone play by itself if you can.** More than a few minutes of play is work for the person. If the game has an automatic test for this, use it. If the effects will keep coming, offer to build
   one: a runner, only in development builds, that plays each effect and logs `[Check] <name>` when it starts. That line gives the effect its own row in the report.
   Without it, ask the person to play the list, and to say what they did in which order.
4. **Record, then play.** Start `record <new folder> --seconds 180` **in the background**, wait for "play now", and only then ask the person to begin. Many phones keep no log for later. `--restart` closes and opens the game, to see the first use of
   everything, which is often the slowest. The game loses what it has not saved, so say that and ask first. `stop <folder>` when they are done. Folders: `Logs/PhoneCheck/<date>-<what>/`.
5. **`report <folder>`.** Read "Can this be trusted" before the numbers. Goal: SMOOTH at the game's own frame rate (`--target`, 60 if nobody said otherwise): under 1% late
   frames, at most one hitch of 50 ms a minute and none of 250 ms, never a standing picture, never closed by itself. "Stood still" can be a loading screen: ask what they saw at that time.
6. **Read what it means,** then prove it:

   | It shows | Look at first |
   |---|---|
   | The picture stood still | Loading or a long calculation in one frame, a save, an ad being prepared |
   | Slow the first time only | Shader, texture or prefab prepared at that moment. Load or warm it earlier |
   | Slow every time | The effect: large see-through layers, too many particles, a second camera, a new object each time, garbage |
   | A steady 30, or every frame a little late | A frame rate limit, frame pacing, too much drawn on the whole screen. Not one effect |
   | Slower over the minutes | Heat, or something that is never removed |
   | Hitches with vibration on only | Slow vibration calls. Test with it off |

   **Switch the suspect off and measure again** before changing anything. When frame times don't show the cause, a Unity Profiler session on the phone does; ask the person to connect it.
7. **Fix one thing, measure again** the same way, on the same phone, and compare with `report <new> --against <old>`. No better → undo it. The limits in `team.md`, section 4, count.
8. **Tell the person:** smooth or not, on which phone, the numbers before and after, what was **not** measured. Write them in the effect's or system's doc.

**Building and installing** take the person's time and change their phone: ask before each. Never clear the game's data, remove the app or change phone settings. Don't commit unless asked.

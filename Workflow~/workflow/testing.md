# Testing rules

**Done means seen working.** Not "it compiles", not "it should work".

## Always
1. **Write the done-check before building**: what is run or looked at, and what it must show.
2. **Find the cause before fixing.** Make the problem happen, then prove what causes it: switch the suspect off and see it
   stop. A fix for a guessed cause is not a fix.
3. **Report real results.** Give the numbers ("42 of 42 passed"). Name everything not tested.
4. **Never change a test to make it pass**, unless the test itself is wrong. Then say so and why.
5. **Never run a failed test again without changing something.** The one exception is checking whether it fails every time.

## Three levels
Use the smallest that proves the change. Bigger levels include the smaller ones.

| Level | When | What | Who |
|---|---|---|---|
| **1. Quick** | After every change | `refresh`, 0 compile errors, the tests nearest to the change | The one who made it |
| **2. Piece** | Before a piece is handed over | Its done-check, its states and values, the places that share what changed | The maker, then the one who checks |
| **3. Full session** | End of a big job, before a release, or when asked | The whole test suite once, then play it as a player would, every screen shape, the phone for effects | **Not the maker** |

Small fix → level 1, and look at the thing you fixed. Never a full session for a one-line change.

## What to test

| Change | Check |
|---|---|
| Game rules, maths, saved data | EditMode tests: a normal case, the smallest and largest values, a wrong input |
| Bug fix | A test or a repeatable check that **fails before** the fix and passes after |
| Code used in other places | Find every caller and test those too |
| Screen or popup | A picture of every state, then real taps (below) |
| Animation | Frames from the running game, started the way the game starts it |
| Saved data | An old save still loads. A new player starts clean. |
| Buying, rewards, ads | Paid once, given once. Cancelled, failed, offline and tapped twice. |
| New effect, particle or shader | A real, cheap phone, with `/phone-check`. The Editor says nothing about speed. |

## Tests in the running game
Each start of the game costs everybody about a minute. So they run together, once per round:
1. **Whoever builds a piece writes its test:** an `[AgentCommand]` that plays the thing in the running game and writes a report, `ok …` and `FAIL …` line by line, with `FINISHED` in the last one.
2. **It is registered** as one small file, `.claude/workflow/game-tests/<name>.json`: `{"run": "run shop.playtest", "report": "Logs/Tests/shop.txt"}`. What saves the player's data before and puts it back after goes in `_start.json`.
3. **The lead runs them all,** as one background command: `python .claude/workflow/scripts/unity.py tests <name> <code>`. After fixes only the ones that failed or that the fix touches, by name. At the very end all of them once more, with `--again`.
4. **Each says what it checks:** `"touches": ["Assets/Scripts/Shop"]`. It passed and nothing there changed → it is not played again. So leave nothing out.
5. **Games open things by themselves:** a daily gift, a tutorial, an offer. Name a button of the start screen once, `"ready"` in `_start.json`: no test begins before a finger reaches it. `BLOCKED` names what lies over it. Don't work around
   it in your own test: find or write the command that takes it away and add it to `"covers"`, then it is solved for every test and every session. A test of that popup itself gets `"ready": false`.
6. **A check that starts the game and keeps the save by itself** says `"game": "own"`, and `"done"` if its report doesn't end with `FINISHED`.
A builder starts the game itself only once, to see that its own test works.

## A full session
1. **Write the list first:** what is tested, in which order, what each must show. Riskiest first.
2. **Take the lease** in the same request as the work it is for, and give it back when you only read or think. Put commands that belong together in one request.
3. **A blocker stops the session.** Report it; don't test on top of something broken. Smaller problems are noted, and the session goes on.
4. **Don't fix while testing.** Collect, then hand over the list. A fix in the middle makes the earlier results worthless.
5. **After the fixes,** repeat what failed and what the fixes touch. Then the whole suite once more, not the whole session.
6. **End with a table:** what was tested, result, proof. Then what was not tested.
7. Leave the scene as you found it, and release the lease.

## A problem report
**Steps** to make it happen, **what should happen**, **what happens**, **proof** (picture, log line, number), **how often** (3 of 3, 1 of 5), and
how bad: blocks play / wrong / ugly.

A test that fails only sometimes is a real problem. Run it 5 times, report how often, and find out why. Never switch it off quietly.

## Screens
- **Every state**, not only the one on the mock-up: empty, full, locked, done, not enough money.
- **Values with 1, 2 and 3 digits** and the longest text.
- **Shapes:** the design size, a tall phone, a phone with a notch, a tablet.
- **Taps:** open it in Play Mode and check what is hit first at the middle of each button. An invisible part on top is common.
- **Fast repeated taps**, tapping during an animation, and the phone's back key.
- **Everything that uses a shared part you changed.** Make its pictures again and confirm nothing else moved.

## Motion
- Start it through the game's own call. Playing the animator directly hides mistakes.
- A still proves layout, not motion. Look at several frames, or say the motion was not seen.
- Log a moving part's position per frame when something "jumps". Numbers show what the eye guesses at.

## The end
`python .claude/workflow/scripts/finish.py` is the last step of every job: commands that still run, Unity left reserved, agents nobody rated, motion made without the library, a page not checked against the rules, marks without an answer. It also says what repeated: tell the person, with what would end it. **Say "done" only after FINISHED.** What stays open on
purpose goes in the answer.

## Time
- Never refresh or start tests while a person is playing.
- After a session, `times 2h` in the AI Console shows where the time went. A test that takes much longer than the others, or a
  `refresh` that keeps getting slower, goes in the report.

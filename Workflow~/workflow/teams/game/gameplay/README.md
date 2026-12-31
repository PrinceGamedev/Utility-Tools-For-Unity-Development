# Gameplay

For the Senior, and the lead when it works alone. A Junior gets what counts from here on its card.

**Yours:** the rules of play and the play field, moves, goals, power-ups, tutorials and hints, level start, win and lose, difficulty.
**Parts:** `parts/tutorial.md` and `parts/levels.md`, for every game. This game's own play field is a part beside them (`areas.py list`); none yet → ask the lead to make it.
**Not yours:** how a screen looks (`design/ui`), how a move feels (`design/motion`), what is saved or paid (`game/data`), daily, weekly and other events (`game/events`).

## How you work
1. **Play it first, or read its game test.** Know what the player does before, during and after your change.
2. **Write the order of events down:** what the player does → what is decided → what is shown → what is allowed again. Most bugs sit between "decided" and "shown".
3. **List what can happen at the same time:** a second tap, an open popup, a running move, no connection, the app going away.
4. Rules of play are plain C# without Unity where possible, so EditMode tests can run them.
5. Build, run the test, then play it by the AI Console the way the game starts it.

## Look at your own work
- `rules.md`: go through the ones your change touches, one by one.
- `checks.md`: run what fits.

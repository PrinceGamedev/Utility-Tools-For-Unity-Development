# Events

For the Senior, and the lead when it works alone. A Junior gets what counts from here on its card.

**Yours:** everything that runs for a limited time or beside the main path: daily challenges and tasks, weekly ranks, leagues, tournaments, seasons, treasure hunts, quests. When it unlocks, starts and ends, its tries, the ranking, the other
players, and what was won.
**Parts:** `parts/ranking.md`, and one for an event of this game that has its own rules.
**Not yours:** its screens (`design/ui`), how they move (`design/motion`), the play itself (`game/gameplay`), paying the prize (`game/data`: you say what was won, `data` gives it once).

One area for all events, not one for each: they break in the same places.

## How you work
1. **Write its life down first,** as one table: locked → open → running → over → claimed → next one. For each: what the player sees at Home, what a tap does, what is saved.
2. **Then the clock:** when does a day or week begin, and what happens after a win, after a loss, and when the time ends in the middle of a try?
3. **Rules, state and time are plain C#** with the time given from outside, so a test can run a whole week in a second. Screens only show the state.
4. Build one event so that the next one can use its parts. Numbers go in its settings, not in code.
5. Say at the end which other area must do something: a screen, a reward, a tutorial step.

## Look at your own work
`rules.md`, then every row of your table in the running game, with `checks.md`.

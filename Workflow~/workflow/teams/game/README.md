# Game team

`gameplay` decides **what happens**, `events` **what runs beside it for a time**, `data` keeps **what the player owns**. Every reward, price and saved step goes from one to the other, and that is where most bad bugs were.

- **Gameplay and events ask, data gives.** They never write a balance or a save themselves; they call the one place that does.
- **What the player owns changes at the moment of the event,** never when its animation ends.
- **Never change a rule of the game** (reward, cost, chance, order of levels) unless the brief says so in plain words.
- A feature that needs both: `data` first with a test, then `gameplay` on top of it.
- Every change here gets a test that fails without it (`testing.md`).

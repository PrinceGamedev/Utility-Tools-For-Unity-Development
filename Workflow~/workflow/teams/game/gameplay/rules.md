# Gameplay rules

Each one comes from a bug or a correction in a real game. *(general)* = good practice, not proven here yet.

## Taps and moves
- **Assume a second tap during every move.** Two fast taps once merged two items that had only one partner. An item in a move is taken: the next tap on it is ignored or waits.
- **What is decided is decided once.** Mark it at the moment of the decision, not when its animation ends.
- **Blocked means blocked everywhere:** "no connection" stopped the menus but not the board.

## The end of a level
- **A turn goes on behind an open popup,** and can end the level under it. Close open menus and wait until they are gone, then start win, lose or continue.
- **Nothing opens between the last move and its result screen.** A popup opened there left the game stuck.
- **A popup stays shut while a fired power-up still runs.**

## Shared parts
- **A script on a shared prefab runs in every scene that loads it.** A Home part's `Start` also ran in the level and paid a lost run without showing it. Say in the code where it may act.
- **One place for each speed and each chance.** Numbers spread over scripts drift apart.
- **A side mode touches nothing of the main game:** no level progress, streak, high score or booster count, unless the brief names it.

## Tutorials and hints
- **A tutorial step that was refused or finished never comes back,** and what was refused is not reported as done.
- **A tutorial survives the app closing at every step.** *(general)* Resume it, or end it. Never lock the player in.
- **The hand points at where the thing is now,** measured, not at a saved place.
- **An expensive search for a hint starts only after the player was idle,** and stops with their next move.

## Chance
- **"Random" from a small list shows each once before any repeats.** Real chance bounced between two of them.
- **The level's difficulty also counts for what is made during it:** refills, rescues, extra moves.

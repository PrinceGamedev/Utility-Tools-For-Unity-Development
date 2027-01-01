# Gameplay rules

For every part of it. Each one comes from a bug or a correction in a real game. *(general)* = good practice, not proven here yet.

## Taps and moves
- **Assume a second tap during every move.** Two fast taps once used one thing twice. What is already in a move is taken: the next tap on it is ignored or waits.
- **Work the whole move out first, then show it.** The rules run to the end in plain C#, chain reactions too, and leave a list of steps; the screen only plays that list. So a slow frame, a skipped animation or a closed app can't change the result,
  and a test needs no scene.
- **What is decided is decided once.** Mark it at the moment of the decision, not when its animation ends.
- **Blocked means blocked everywhere:** "no connection" stopped the menus but not the play field.

## Shared parts
- **A script on a shared prefab runs in every scene that loads it.** A Home part's `Start` also ran in the level and paid a lost run without showing it. Say in the code where it may act.
- **One place for each speed and each chance.** Numbers spread over scripts drift apart.
- **A side mode touches nothing of the main game:** no level progress, streak, high score or booster count, unless the brief names it.

## Chance
- **"Random" from a small list shows each once before any repeats.** Real chance bounced between two of them.

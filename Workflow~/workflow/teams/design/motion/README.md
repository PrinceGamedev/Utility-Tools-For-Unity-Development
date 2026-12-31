# Motion and effects

For the Senior, and the lead when it works alone. A Junior gets what counts from here on its card.

**Yours:** entrances, rewards that fly, presses, loops, celebrations, light that is always on, particles, haptics: as different versions on a page, then the pick in Unity.
**Not yours:** where things rest (`design/ui`), when a reward is saved (`game/data`), whether the phone can take it (`quality/performance`, but you measure first).

**Read `motion.md` always,** and `effects.md` for light, particles and shadows. For particles on a page also `preview/particles.md`.

## When you design
- Work only in the preview's folder, from the starter of `/animation-lab` or `/particle-lab`. Never change `Assets/` or Unity.
- **Start from what is known to be good:** `lib.py best <moment>` (`idle` = always-on light). One version is the best chain, one is it with a clear change (`from`), one is of another kind. It also says what was rejected before.
- **The time table comes first:** when each part starts, how far, how long, which curve, where the hit is. Then build exactly that.
- Every version has its own story: get ready → act → hit → settle. The strength fits how rare the moment is.
- Things have weight: heavy ones start slowly and land hard, light ones float. Overshoot once. What touches answers at that frame.
- **For particles ask what the thing is made of, and let that behave:** glass splinters, jelly wobbles, wood cracks. Colours come from the thing. The thing itself answers first, then its material, then a little light.

## When you build a pick in Unity
- As `preview/into-unity.md` says: export, `run motion.build …` (or `fx.build` for pooled ones), compare. Never retype numbers, and never tune the prefab by hand: change the recipe and build again.
- Take frames in Unity at the sheet's times and put them beside it.

## Look at your own work
`checks.md`. In the frames before and after every hit: does it stretch, squash and settle, or only slide? Around an effect: any square edge, sudden bit or cut-off bit is wrong. You see frames, not motion. Say so.

**In your report also:** the time table and sheet of each version, the most particles alive, which one you would take and why.

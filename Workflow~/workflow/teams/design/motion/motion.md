# Motion

**Strength follows how rare and important the moment is.** Taps, selections and small spawns stay light. Unlocks, wins, rewards and big hits
get a full story: get ready → hit → settle. Making everything soft is as wrong as making everything punchy.

- **"Too jerky"** means several changes of direction in a row, or a jump in one frame.
- **"Too simple"** means only one property moves, with no story.

## Before building
- **Look in the library first, for every moment:** `python .claude/library/lib.py best popup-opens` (the moments are in the index, `../README.md`). Take the best one that fits this game's taste, set its numbers to this
  screen, and say which it is. Write your own only when none fits, and say why.
- **Write the exact times, sizes and curves first**, then build. A vague brief gives copies of the last animation.
- **Offer versions that tell different stories**, not one motion at three strengths. Never delete old versions: "the previous one is better" is common.
- **What was picked is the whole motion.** Nothing is added later, and an old part moved to a new screen leaves its old motion behind.
- **Corrected twice? Ask for a recording** and read it frame by frame before the next try (`preview/film.py video`).
- **A moment that matters gets an `/animation-lab`** instead of a third correction in Unity.

## Screens
- **The entrance goes part by part**, in the order the eye travels: background → title → sections → buttons. The whole screen never scales in at once.
- **Quick:** about a quarter of a second per part, the whole entrance under about 1.5 s.
- **Parts that animate themselves** (a counter, a bar) start after they have arrived.
- **Set every value before the entrance plays.**
- **Start one frame after the screen first shows.** That first frame is slow, and a tween started in it jumps.
- **An animation at game start or scene load** needs a limit on time per frame, or it plays inside one frozen frame.
- **A closing is seen:** while it is still half visible, it is already clearly smaller, 0.9 or less. `InBack` grows it first and is at full size again only after 60% of the time, so fade only in the last fifth, or shrink with `InQuad`. The library's `pop-out` is right as it is; keep its times. The same for a button that goes away.
- **Never show a bare background:** not while a part drops in, not past an overshoot, not between two screens.
- **Between two screens, cross-fade.** Put the new layer over the old one; fading both at once shows what is behind.
- **A title that carries on to the next screen moves there.** Shown twice, it reads as two titles.

## Every movement
- **Smooth, never snapped:** place, colour, outline, fill.
- **A bounce is one soft hop.**
- **A loop is never cut off.** It eases back to rest, then the next move starts.
- **Follow-ups wait for what the screen shows**, not for the data. The data can be ahead.
- **A count reacts the moment the player acts.**
- **What sits in a frame moves with the frame.**
- **Nothing keeps moving after it lands**, unless asked. No unrequested shine sweeps.
- **Faces and photos are never squashed hard:** 7% at most.
- **A done state looks different at rest too.**
- **The guiding hand is calm.** It never pokes.

## Rewards
- **A flying reward lands on a counter the player can see.** If there is none, one slides in beside the others for the moment.
- **Aim at where the target will be**, not where it is while still moving.
- **One picture per piece in the air.** Flipping through pictures looks like lag.
- **The screen waits until every piece has landed.**
- **Show every reward, none hidden,** each switched on only when its turn comes.
- **Think through every combination first:** one of each, pairs, all together, a second one arriving during the first.

## Code
- **DOTween plays everything.** What was picked on a page is built from its data (`preview/into-unity.md`); motion that code decides while the game runs is plain DOTween.
- **Times are in the Inspector.** UI uses unscaled time.
- **A part an animation scales is made smaller through a parent**, and returns to its own size, never to 1.

## Haptics
- **On the beat you see**, a pop at its fullest, a fall as it lands. In fast series, a little early: a phone's motor is late.
- **Strong enough to feel, one pulse per moment.** Leave a gap before a big hit.

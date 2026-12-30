# From the pick to Unity: no motion, place or particle is written in C#

The page and Unity use the same formulas, so what was picked is **built from its data**. Never retype a number, never write a tween for it, never tune the result by hand: change `page.js`, export and build again.

| Step | Command |
|---|---|
| 1. Export the pick | `python P/film.py numbers <page> --version C --all <folder>/picked_C` |
| 2a. A whole screen or popup | AI Console: `run ui.build <folder>/picked_C Assets/<ui folder>/<Name>.prefab` |
| 2b. Only motion and effects, for things that exist already | `run motion.build <folder>/picked_C/picked_<state>_<moment>.json Assets/<folder>/<Name>.asset` |
| 3. Pictures of it, without Play Mode | `run ui.shot <prefab> <state> <moment> 0,0.1,0.2,0.4,end <folder>/unity <width>x<height>` (the page's canvas size) |
| 4. Compare | `python P/film.py compare <page> <folder>/unity <folder>/sheets/compare.png --version C --state <id> --moment <id>` |

**Good:** about 1% or less differs, and only at the edges of letters. More → look at the picture; it shows where.

The prefab has every state and moment and is put under the game's canvas. `text=<prefab>` in step 2a uses the game's own text (old or TextMesh Pro) instead of a plain one. The answer of `ui.build` names the buttons, the
numbers, the stand-in art to replace, and plain boxes. Building again replaces the prefab, so the game's script goes on a parent of it or a prefab variant, never into it.

## The game's script: only what happens
**Every animation is played by DOTween.** It must be in the project (`ui.build` says so if not). `MotionPlayer` gives the picked data to it.
```csharp
[SerializeField] MotionPlayer m_View;

public void Open() => new ShopLogic(m_View, this).Open();              // the logic the page ran: logic.md

// Or directly, when there is no logic worth a file:
m_View.SetText("price", "900");                                        // real values instead of the page's examples
m_View.SetNumber("coins", before, after);                              // shows "before" until its count is played
m_View.Show("enough", "open");                                         // state, then moment
m_View.Clicked += button => { … };                                     // the button's name on the page
m_View.Play("pay").OnComplete(Close);                                  // a DOTween Tween: OnComplete, Kill, timeScale …
sequence.Append(m_View.AsTween("open")).Append(other.DOScale(1, .2f)); // inside a sequence of your own
```
`Get<T>("part")` gives a component of a part. Never let another tween move the same part at the same time. Small motions that code decides while the game runs (a dragged block, the camera) are plain DOTween.
Sounds, haptics, saving, focus and the back key stay the game's own work, as its other screens do it.

**Things that exist already** (blocks, characters, old screens; in a canvas or in the world): a `MotionPlayer` on their parent, `Bind("gem0", block.transform)` for each part named in the answer of `motion.build`, then `Play(clip)`.
`unitsPerPixel` = the size of one design pixel in the world. Many at once: one player for each, or one clip for the row.

## Known differences
- Old Unity text has no kerning, so letters can stand 1–4 units apart from the page. `text=` with the game's own text avoids it.
- What the page drew with `s.draw` is not in the data and needs a script. Say so before such a version is picked.
- In a Linear project half-transparent layers look a little different.
- An effect that plays many times a second on many things can be a pooled Particle System instead: `particles.md`, "Into Unity".

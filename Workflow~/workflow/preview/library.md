# The library: use what is known, don't work it out again

`L` = `python .claude/library/lib.py`. Pieces (motion, particles, effects, ui) and **chains**: whole animations with their timing and **the ratings people gave them**.

**Always in this order, and stop at the first that fits:**
1. `L best <about>`: the best chains for this moment, ready to use, and what was tried and not liked. `L index` lists the moments. `idle` is light and motion that is always on (`best shine`, `rays` and `glow` find it too).
2. Combine pieces: `L index motion` (or effects, particles, ui), then `L show <the one or two you use>`.
3. Only what no piece does: your own `s.move` or recipe.
Never open the library's files.

**Versions for the person:** the best chain as it is, the best chain with one clear change (`from: "A"` says which it came from), and one of a really different kind. So every round tests an improvement.

## In `page.js`
| Call | Gives |
|---|---|
| `s.chain("popup-opens", { panel, title, items: [a, b] }, at, { "pop-in": { overshoot: 1 } })` | A whole animation. The last value changes single steps; `{ pieces: { piece: "stone-break" } }` puts another piece in a step, `{ own3: { picture: "half" } }` your art |
| `s.use("pop-in", part, at, { overshoot: 1.2 })` | `{ start, hit, end }`. `hit` = when others should answer |
| `s.use("rise-in", [a, b, c], at, { delay: .06 })` | Several, one after the other |
| `s.effect("glass-break", at, part, { body: "#e8476a" })` | Particles as large as the part. `from: "foot"`, `follow: true` for a trail; a place `[x, y]` needs `size`. Any takes `picture`, `colours`, `last: .8` (times its life) |
| `s.text("t", "Hi", { x, y, ...s.look("text-ring", { size: 90, behind: "#2350a0" }) })` | A look |
| `s.box("x", s.place("close-corner", panel, { w: 110, h: 110 }))` | A place in a part (`null` = the screen) |
| `s.arrange("column-in-card", panel, [{ h: 120 }, { h: 120 }], { top: 150 })` | A place and size for each item, with equal gaps |

**Combine by the hit:** `const d = s.use("drop-in", box, 0); s.use("land", box, d.hit); s.effect("heavy-land", d.hit, box, { from: "foot" });`
Two pieces at the same time must change different things: `pop-in` and `punch` both change `scale`, so one waits for the other's `end`. A game's own strength (calm, bouncy) is in its `game-rules.md` and wins.

## Learn: after every answer of the person, without asking
`L learn <folder>/preview.html "<their answer>"`: **their own words are enough** ("I really like the C animation but the stars …", "build A", "the others are not good"), or what Send gave. It says how it understood them; wrong → run it again with `A: 2/5, their words`. The page needs `about: "<moment>"`.
**No page of the kit** (made by hand, or seen in the game): `L remember <about> "<what it was, so that somebody else can build it>" "<their words>"`. `best` shows both what was liked and what was not. It keeps every rated version as a chain, ranks it, says what a change made better or
worse, and drops the weak ones but remembers what they were. Nothing to write yourself.
A new piece that others could use: `L show <near one> --all`, change it, `L add <kind> <name> piece.json`.

All of it is in **one file, `.claude/library/learned.json`**. It belongs to this project and is committed with it. The person gives it to Utility Tools, where `lib.py merge` takes it in for every project.

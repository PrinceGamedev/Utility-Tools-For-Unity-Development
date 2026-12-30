# Browser previews

A preview is one page that shows a design or an effect moving, with the game's own art, before anything is built in Unity. The person tries
the versions, rates them and picks. Only the pick is built. Used by `/mockup`, `/animation-lab` and `/particle-lab`.

## Rules
- **Never write a preview from nothing.** This folder has the player, slow motion, versions, ratings, screen shapes and export. You write `page.js`.
- **An old page made by hand is moved onto this kit by the next job that works on it,** before anything new is added. Extending it is how two jobs in one day lost the rule check, the library and the build from data (2026-12-30).
  Write `page.js` and `art.json` **in the same folder**, so its marks (`comments.json`) stay. Take over what it shows now: art, places, states, and the picked motion with its exact times. Put a `sheet` beside pictures of the old page and show the
  person that nothing changed; only then the new work starts. The old files stay until they agree. Say at the start that you do this and why. Something it does can't be moved? Say which, and ask.
- **It lives outside `Assets/`**, in the mock-up folder named in `project.md`, one folder per preview: `<Folder>/<Name>/`. None named →
  `Previews/<Name>/` beside `Assets/`.
- **The game's own art, font and wording.** Search the project first. Missing art gets a stand-in in `art/`, and you say which parts are stand-ins.
- **3 versions unless the brief says another number, at most 5, that tell different stories.** One motion at three strengths is one version. Each gets a name and one line on its idea.
- **Rounds.** Every answer starts a new round: `round` goes up by one, and **letters are never used again** (round 2 continues at D). Rejected versions stay
  in `page.js` until the pick is final: "the earlier one was better" is common.
- **Look before you show.** `check` must report 0 wrong and 0 rules broken, and every line under LOOK AT is fixed or meant. It measures the written rules (light, particles, motion, centring) on a phone, a tall phone and
  a tablet. The person asked for something a rule forbids? Then their words go in `page.js`: `asked: { shine: "add shine here too" }`. That proves little: you must also have looked at a `sheet` of every version yourself: whole, then `--crop` on every
  small part. You see frames, not motion. Say so.
- **What was picked is the whole thing.** Nothing is added in Unity that the preview did not have.
- **Showing it:** `python .claude/workflow/scripts/marks.py show <folder>/preview.html` says its address on this computer. Then `marks.py wait <page>` as a **background command**: they drag boxes, write, rate and press **Send**, and you get all of
  it. Do the work, `marks.py answer <page> <id> "<what you did>"` for each mark (it appears beside it), build the page again (it reloads by itself), and wait again. It works for any `.html`, also one made by hand.
  Without a server `preview.html` opens as one file, with Copy answer. Putting it on the web needs the person's yes, it holds the game's art.

## Tools
Run in the project folder. `P` = `.claude/workflow/preview`. Needs Python with `pillow` (on a Mac the command is often `python3`), and Edge, Chrome or Chromium.

| Need | Command |
|---|---|
| Build the page | `python P/build.py <folder>` |
| Find mistakes (`--version`, `--state` … check only that): broken rules, centring, missing art, jumps, covered buttons and texts, parts that stick out, too many particles, too long | `python P/film.py check <folder>/preview.html` |
| See the motion | `python P/film.py sheet <page> out.png --versions A,B,C --frames 10 --to 1.2 --columns 5 --width 240`. `--width` is one frame; `--t 0,.1,.3` chooses the times |
| Every state beside each other | `python P/film.py sheet <page> out.png --versions A,B --states ready,claimed,big --t end` |
| Look closely | `sheet` with `--crop x0,y0,x1,y1` (design pixels) |
| One frame at full size | `python P/film.py still <page> out.png --version A --state full` |
| The exact numbers of the pick, for Unity | `python P/film.py numbers <page> --version C --all <folder>`, then `into-unity.md` |
| Read a reference video frame by frame | `python P/film.py video clip.mp4 out.png --frames 24 --from 1.5 --to 2.6` (needs `opencv-python`) |

## The folder
- `page.js`: start from the command's own `starter.js`.
- `art.json`: the game's files. `build.py` explains the forms at its top (a sprite of a sheet, a size limit, `@font`). 9-slice borders come from the import settings.
- `art/*.png`: stand-ins. `sheets/`: your pictures and anything else you try out; nothing goes outside the preview's folder.
- `comments.json`: the marks and your answers, kept with the project. Only `marks.py` and the page write it.
- `picks.md`: each round, what the person answered in their words, and the final pick. The lead writes it.
- `preview.html`, `picked_<state>_<moment>.json`: made by the tools.

## Writing `page.js`
**First look what the library has:** `library.md`. The calls below are for the rest.
```js
Preview.start({
  title, lead, code: "WIN", round: 1,          // code: short name, used in the answer the person copies
  about: "reward-appears",                     // the moment, from lib.py index. Ratings are kept under it
  size: [1080, 1920], match: 0,                // the canvas in project.md, and its scaler's match
  background: "#1b2233", mostParticles: 300, longest: 0.8,      // check complains above these
  versions: [{ id: "A", name, story, from }], states: [{ id, name }], moments: [{ id: "open", name }],
  shapes: [{ id: "tall", name: "Tall phone", of: [1080, 2640] }],      // left out: a tall phone and a tablet. []: only the design size
  asked: { shine: "their words" },             // a rule they asked to break
  // a moment that is another case of one: { id: "many", same: "hit" }, or `check` says that both have the same effect
  build(s, { version, state, moment }) { … },  // builds the screen for that choice. s.w and s.h: the canvas in this shape
});
```
**Places** are design pixels from the top left; `x, y` is the part's **centre**. Place from `s.w / 2` and `s.h`, so every shape works.

| Make | |
|---|---|
| `s.picture(name, { x, y, w, h, picture: "key", border: 1 })` | w or h left out: worked out. `border`: scale of the 9-slice edge. `slice: false`: stretch the whole picture, such as a block |
| `s.text(name, "Hi", { x, y, size, w, colour, outline: [px, colour], drop: [px, colour], align, count })` | `w` = the widest it may be; longer text gets smaller |
| `s.row(name, { x, y, w, gap, in }, [{ picture: "coin", h: 60 }, { text: "900", size: 60, outline, drop }])` | Icon and text centred **together**; smaller when wider than `w`. `s.width(text, size)` measures one |
| `s.box(name, { x, y, w, h, colour, round })` · `s.group(name, { x, y })` | |
| `in: part` in any of them | x, y then count from that part's top left (a group: its centre), and it moves along |
| `extra: true` in any of them | Scenery around the thing: shown, but left out of the numbers |
| `s.button(part, { moment: "claim" })` or `s.button(part, "opens the shop")` | Put its label and icon `in:` the button, or they cover it |

| Move (seconds) | |
|---|---|
| `s.move(part, { y: [60, 0], alpha: [0, 1] }, at, seconds, "OutBack", overshoot)` | `[from, to]`, or only `to`. Returns when it ends |
| x, y | offsets from the resting place. Before its first move a property has that move's `from` |
| scale, scaleX, scaleY, alpha | times its own; 1 = as placed. alpha fades what is `in` it too |
| turn | degrees, added to its own |
| fill (0–1), flash (0–1, white), count (number in a text) | the value itself |
| `s.fly(part, dx, dy, at, seconds, { arc: 200 })` · `s.loop(part, { scale: [1, 1.03] }, at, seconds)` | a loop goes there and back |
| `s.set(part, { picture: "open" }, at)` · `s.set(part, { text: "Done" }, at)` | |
| `s.particles(name, recipe, at, [x, y] or part)` | the recipe: `particles.md` |
| `s.draw((c, t) => …)` | free canvas drawing, for what nothing else can do. From `t` only, no `Math.random`. It has no exported numbers |

Curves are DOTween's (`OutQuad`, `InOutSine`, `OutBack`, …). The game's font is called `Game` in free drawing. Every name is used once: number the ones made in a loop, `"chip" + i`. The same effect with many
numbers is still exported as one, under the first name. What is made later is drawn on top.

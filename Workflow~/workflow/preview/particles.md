# Particle recipes

**Look in the library first** (`library.md`): `s.effect("glass-break", at, part)`. A recipe of your own is for what they don't do.

A recipe has only what Unity's Particle System can do, so `fx.build` makes the same effect as a prefab. Lengths are design pixels, `[least, most]` is random between.

| Field | Meaning |
|---|---|
| `picture` | A key from `art.json` or `art/`, or drawn: `dot`, `glow`, `spark`, `streak` (lies flat, `turn` goes clockwise), `smoke`, `chip`, `wedge` (a cut piece) |
| `count`, `over` | How many, and over how many seconds they come (0 = at once) |
| `shape` | `point` · `circle`, `ring` + `radius` (they fly outwards) · `box` + `width`, `height` (all fly along `angle`) |
| `angle`, `spread` | Direction in degrees, 0 = up, 90 = right, and how wide it opens (360 = everywhere). `spread` only with `point` |
| `speed`, `drag`, `gravity` | Pixels a second · how fast it slows (3 = most of it gone in a second) · pixels per second² downwards |
| `life`, `size`, `grow` | Seconds · pixels, the whole picture with its empty edge · size at the start, at a quarter and at the end: `[.5, 1, 1.4]` |
| `fadeIn`, `fadeOut`, `alpha` | Share of its life spent coming and going (`.2`, `.5` is soft) · strongest opacity |
| `turn`, `spin` | Degrees at the start · degrees a second |
| `colours` | Up to 8, each bit takes one. They colour white or grey pictures; without them a picture keeps its own |
| `light` | Added to what is behind it. On a bright colour it goes white: use normal there |
| `along` | Points the way it flies, for streaks |

A particle can start from a **part** instead of a place: then each bit comes from where that part is at that moment.

**Two at once** is normal: a few large soft ones and some small sharp ones. Dust to both sides is two effects with opposite angles.

**Pieces of the object itself** can be particles too: one bit, its own picture (half of a gem), a fixed direction and size. They replace the object, so they are there at once: `fadeIn: 0`, and the object goes in the same frame.

## Pictures
The drawn ones are good enough to choose the motion. For the final look, use the game's art, or pictures made for it. If `project.md` names a picture generator, ask first when it costs
money, then give an **exact prompt**: the layout, each sprite's shape, colours as hex, margins, and what must not be in it, painted on pure black. Then check each one enlarged on the
game's real background: no visible edge, nothing cartoonish unless the game is.

## Into Unity
**Usually `ui.build` or `motion.build` plays the effect together with its motion** (`into-unity.md`): exactly as on the page, in any canvas and in the world. The rest here is only for an effect that plays very often on many
things and should be a pooled Particle System of the game's own effect player:

`run fx.build <folder>/picked_<state>_<moment>.json Assets/<effects folder> <units per design pixel>` makes one prefab per different effect, with its materials. Running it again updates them.
- **No such command?** Then the project has Unity's built-in module "Particle System" switched off, and can't show particles at all. Ask the person before switching it on in the Package Manager.
- **One file per state.** Colours or kinds that are states give prefabs each; the names carry version and state (`BREAK-A-leaf_chips`).
- **The same effect started many times is one prefab** with many `starts`: when, and from where. The stagger of a row, and the time between the layers of one
  break, are the game's work: each start's `at` says when.
- It makes **only the particles**. The thing's own squash and flash, and pieces that are parts, are built from `moves` (`into-unity.md`). What the page drew with `s.draw` needs a script.
  Say so before such a version is picked.
- **Units:** for the world, camera height in units ÷ canvas height, such as 10 ÷ 1920 = `0.0052`. Inside a canvas `1`.
- **Over the UI:** a canvas in Overlay mode always covers a Particle System. `project.md`, "Effects", says what this game uses. Nothing there → the lead decides with the person: a canvas in Camera mode with
  the effect sorted above it, or a component that draws particles in the canvas. Then write it down there.
- A Linear project shows half-transparent and added light differently from a browser. Compare there, and correct in the recipe, not in the prefab.

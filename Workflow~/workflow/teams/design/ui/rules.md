# UI rules: start here

For every screen, popup or HUD part. The standard is **the small details**: "roughly like the design" is not done.

These rules come from real corrections. Some are taste: if this game wants another look, its `game-rules.md` or its artist wins.

Read this page, then only the files for the parts you are building:

| File | Parts |
|---|---|
| `art.md` | Importing, slicing, naming, made or missing art, backgrounds |
| `layout.md` | Placing, centring, notch, tablets, popups, lists, locked things |
| `text.md` | Fonts, outlines, colours, numbers, wording |
| `controls.md` | Buttons, bars, badges, taps |
| `motion.md` | Entrances, presses, loops, rewards that fly, haptics |
| `effects.md` | Glow, light, particles, shadows |

## The rule behind all the others
**Compare with the design zoomed in, part by part, before calling anything done.** Crop each text, icon, bar and panel out
of the design at 5–8× and put yours beside it. Most corrections were visible in the design from the start, and were missed
by looking at the whole picture.

**Measure, never estimate:**
- **Boxes** (panels, buttons, bars): find their edges by colour, in pixels, then convert to the canvas.
- **Detailed pictures** (icons, letters): match the file against the design. That gives the place *and* the drawn size.
- **Font size:** from the height of the capitals, divided by the font's own ratio (`project.md`). Guessed sizes were 12–25% off.
- **Then render the built screen and lay it over the design.** Fix, render again, and only then show it.

If you did not see it running, say so. Never say an unseen screen matches.

## Before building
1. **Unpack and measure the art first:** size, visible edges, which parts are flat, whether a shadow is painted in.
2. **List what the design does not show:** other states, longer values, in-game pieces. Say how each will be built from the
   design's own parts.
3. **Ask once.** Only what is really the person's choice, each with your recommendation.
4. **Repeat back their words for parts.** "Banner" may not mean what you think. "Add a button on X" can mean "make X the button".
5. **Keep what informs the player** even if the design dropped it, such as "4/10" on a bar. Say that you kept it.
6. **Keep the game's own values.** A price or reward on a mock-up is an example. Fix its typos.
7. **Never trap the player.** Every screen and popup has a way out, and what it offers can be reached again later.
8. **A screen that replaces another does everything the old one did** when it opened and closed. Read the old script line by
   line: sounds, hidden buttons, pauses.
9. **When the look is a matter of taste, show options as pictures first.** `/mockup` for a screen, `/animation-lab` for a
   motion, `/particle-lab` for an effect: a browser page with the real art and several versions. One page of options replaced many rejected builds.
10. **Pictures from other games are only a mood.** The real design comes from this game's artist.

## Finishing
- Shared parts stay shared: no copies. If you changed one, render every screen that uses it.
- Update the screen's doc: how to rebuild it, art used, known differences from the design, what was not seen.
- Every correction becomes a rule (`../README.md`).

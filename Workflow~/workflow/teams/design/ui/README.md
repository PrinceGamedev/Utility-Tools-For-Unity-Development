# UI

For the Senior, and the lead when it works alone. A Junior gets what counts from here on its card.

**Yours:** screens, popups and HUD parts: designs as browser mock-ups, then the built screen; layout, texts, languages, buttons, bars.
**Not yours:** entrances, loops, light and particles beyond a simple arrival (`design/motion`), what a button does to the save (`game/data`).

**Read `rules.md` first, always.** Then only the files for the parts you build: its table says which (`art.md`, `layout.md`, `text.md`, `controls.md`; for motion `../motion/motion.md`, for light `../motion/effects.md`).

## When you design (a mock-up)
- Work only in the preview's folder, from `.claude/skills/mockup/starter.js`. Read `preview/README.md` and `library.md`. Never change `Assets/` or Unity.
- Looks, places and arrangements come from the library (`s.look`, `s.place`, `s.arrange`), opening and presses from its best chains. Place by hand only what it does not have.
- The game's own pictures, font and lettering, near their own size. No emoji, and no plain shape where the game has art.
- Logic is never written in `page.js`: `preview/logic.md`.
- Real values from the brief. The longest text and the largest number are a state of their own.
- Versions differ in arrangement and in what comes first. If two would be described with the same sentence, change one.

## When you build (in Unity)
- A picked mock-up is built by command (`preview/into-unity.md`). You write only what the game does with it.
- Use the numbers you were given. A missing one is measured with `.claude/skills/ui-setup/scripts/measure.py`, never guessed. A missing choice of look goes back to the lead.
- Build with the Editor builder script, so running it again gives the same screen.
- Use the game's shared buttons, counters and text. Never change a sprite or script other screens use, unless the brief says so. Take keys before you save a scene or prefab.

## Look at your own work
`checks.md`. Then a picture beside the design: numbers first, then enlarged crops of every part, with other states and longer values too. Ask of each: is it centred, are the gaps equal, can it be read on a phone at arm's length,
would this game have drawn it so? Nudging values until it looks right is a loop: stop after 2.

**In your report also:** the pictures, each difference you still see, what you did not see moving, which art is a stand-in, and for a motion which library piece it is.

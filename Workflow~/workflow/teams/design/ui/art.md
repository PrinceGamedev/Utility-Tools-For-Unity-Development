# Art

## Files
- **Keep the artist's files exactly as delivered** in their own folder. A script beside them makes the game's sprites, never a hand
  edit. New delivery = replace the file, run the script, rebuild.
- **A second delivery replaces the first** under the same sprite name. No duplicates.
- **Name by role:** screen + version + part (`shop2_panel`, `shop2_bar_fill`). Not the artist's file name, not the colour alone.
- **Look in the project before asking for art.** Compare file contents before importing a copy of something it already has.
- **Never edit, re-slice or re-import a sprite other screens use.** Copy it under the new screen's name, and change the copy.

## Import
- **Slice every flat panel, frame and bar** to a small source. The script stretches it back and fails if it differs from the
  original.
- **Slice borders are measured on the file, never guessed:** the longest run of identical columns (or rows) is the middle. Each border ends just inside it, so two flat ones stay in the middle, or the edge smears when stretched.
- **How a sprite comes in:** type Sprite, mode Single, no mipmaps, borders from the slicing script.
- **List the target folder first.** On Windows a folder written with other capitals takes in the new files unseen.
- **A panel with a gradient is sliced only across the flat direction.**
- **Use art at its own pixel size** when the artist paints at canvas size. Don't scale to taste.
- **No lossy compression on small detailed art** such as icons and lettering.
- **Big compressed pictures have sides that are multiples of 4**, or Android keeps them uncompressed.
- **Set the import rules before the first import.** Changing a sprite from "multiple" to "single" later breaks its references.
- **A painted shadow makes the file bigger than the thing.** Place the visible body where it belongs and let the shadow spill out.
  Never use such a picture as a mask.

## Before you call something missing
Most "missing" art was there. Try in this order, and only what is left goes to the artist:
1. **Does the game ever show that state?** Play it. No → nothing is missing.
2. **Hidden layers of the PSD:** `python .claude/skills/ui-setup/scripts/psd.py file.psd` lists all of them, `(off)` = hidden.
3. **A delivered sprite of the same part,** sliced to the new size.
4. **A part of another new screen.**
5. Ask for the exact piece in plain words ("I want an icon for Sign Out"), and say what is there already. Never quietly replace a missing icon with only text.

## Asking the artist for a whole screen
Art that arrives as one flat picture can't be animated. So the list is made **before** the export, from the artist's finished screen:
1. **No design yet?** Build the logic and the screen with plain stand-ins, and say that they are stand-ins. Ask for the screen in every state: in progress, done, claimed, locked, ready, open.
2. **Hold the planned motion against the design.** Where it doesn't fit any more, propose another one and the parts it needs, and let the person choose first. It decides what must be cut apart.
3. **Write one export list** in the screen's doc, a line for each part: name, what it is, size on the canvas, can it be stretched and where, the point it turns around, and **which layers stay separate, and why** ("the lid opens").
   Say which pieces must match exactly in size, and that no text is painted into a picture.
4. The parts come → swap them for the stand-ins, and compare with the artist's screen.

## Making what is missing
- **A new part is made from the current design's own pieces**, never from old screens. Old art reads as another game.
- **Get a picture of the look first** (a sketch is enough), then show the made part alone before building on it.
- **Boxes for one feature come from one family at one scale.** Mixed sets have corners and rims that don't match.
- **States of one part are one picture recoloured**, so they swap in place. "Selected" is a ring fitted to the part.
- **Match the finish of the art around it.** Compare side by side, enlarged. Too glossy and thin light edge lines were rejected.
- **A made part comes out of the slicing script too,** marked `generated` in the screen's doc. A soft shape fades to fully clear at its edge.
- **Generated art needs an exact prompt:** layout, shapes, colours as hex, margins, and what must not appear.
- **A picture that stands for a thing is that thing's own picture**, read from one source everywhere.
- **An icon's details take their colour from the icon.** Red means "alert"; don't use it as decoration.

## Titles
- **A title is one picture per letter** when it is animated letter by letter. The cut letters must add back up to the original exactly.
- **One outline goes around the whole word**, on a joined backing. Letters with their own rings side by side were rejected.
- A missing letter is taken from the same title and shaded to its line.

## Backgrounds
- **Work from the full-size picture, at its own scale.** Enlarging a reduced copy makes everything too big.
- **Make it wide enough for a tablet**, with real art to the edges. Never stretch a phone picture.
- **Ask what stands behind a panel** before importing a full-screen picture. A mock-up's backdrop may only be a backdrop.
- **Depth comes from separate pieces with sharp edges:** far ones smaller and fogged towards the background, near ones biggest.
  Pieces overlap; no cut side ever shows.
- **When the look of a scene changes, restyle everything in it**, not only the part that was named.

## Colour
- **In a Linear project, see-through colours look different from the artist's file.** A dark layer lets more light through than its
  number says: brightness left ≈ (1 − alpha)^(1/2.2), so 0.9 still shows about 35%. Set it by measuring a capture, never by the number.

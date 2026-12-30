# Layout

## Placing
- **Place flat art on whole pixels.** Half a pixel blurs its rim on one side.
- **A line of parts is centred as one piece** (text + badge, icon + number), for every value it can hold. Do this even when the
  design's own line is off-centre, and say so.
- **One row = one centre line**, using the *drawn* middle of each thing, not its box.
- **Things side by side look the same size.** Judge by visible area, not by file or box. A thin diagonal icon needs a different scale
  from a solid square.
- **Layers that meet overlap by a few pixels.** Edge to edge, the background shows as a thin line.
- **Keep the design's draw order.** What the artist put in front stays in front.
- **A ring follows the shape's own curve**, the same width on all sides, fitted to the drawn edge without its shadow.
- **A number on a picture is centred on the part it sits in**, measured in that picture. Never another screen's offsets scaled.
- **Copy the look and scale of the design, not its mistakes.**

**Checked by itself:** `run ui.check` (AI Console), with nothing for all open canvases, or with a prefab's path or an object's name. It finds what sits a little off the middle and what leaves the screen, on the design size, a tall phone and a
tablet. Run it before the person looks. Something is meant to be off? One line in `.claude/workflow/ui-check-ok.txt`: `<the part's path>: <why>`.

## Sizes that change
- **Anything holding a changing value is sized by its content** and stays centred. Check 1, 2 and 3 digits and the longest text.
- **Keep about 10 px clear** between a text's outline and what is beside it.
- **A popup sizes to its content, but holds its size** while content is swapped or animated.
- **Bottom padding counts the panel's lip:** the last item has the same clear gap as the first.
- **A part left out leaves no hole.** The parts below move up.
- **A row keeps its item size as it fills.** Close the gaps, or grow the box, before shrinking the items.
- **Design for the common case**, not only the one on the mock-up. Look at the game's data.

## Screen shapes
- **Everything keeps clear of the notch.** The whole screen moves down as one piece, and the background still fills the glass.
- **What is drawn over the play area moves with it.**
- **Keep the bottom clear** of the phone's own bar. Nothing hangs below the lowest button.
- **Check a tall phone and a tablet** beside the design size, every time.
- **Empty space goes at the foot, not above the content.** No large dead corners, and nothing enlarged only to fill space.

## Popups
- **Built like the game's other popups:** same frame, title band, close button place and insets.
- **No card inside a card.** If the panel is already the container, put the content straight on it.
- **Several subjects = one box each**, with its heading.
- **A popup over a popup has a darker backdrop** than one over the game.
- **A popup over another screen puts its buttons exactly on the buttons behind it.**
- **A warning shows everything at stake, and only that.**

## Panels and lists
- **A panel split by a divider centres each side in its own half.**
- **Nested boxes keep the design's insets,** and rows keep an even gap to the rim, also when scrolled to the end.
- **A scrolling list fades out at both ends**, and its main item stays whole. It doesn't stop dead: a pull gives a little, then settles back.
- **A long list reuses a small pool of rows.**
- **Page arrows stand beside the box**, centred on its height.
- **A bubble grows to fit what it holds.** Never shrink the content to fit the bubble.

## Same thing, same everywhere
- **Counters, big buttons, badges and alert dots have one size and one place** on every screen. Change them in one shared spot.
- **Alert dots sit on a button the same way on every button.** Find every scene's copy.
- **Locked things look locked the same way:** grey, still, a small padlock in a corner, and when it opens. They stay visible, and the
  player can still see what it is.
- **A result screen is built from the screen it reports on**, not from new lone parts on a dark sheet.
- **A helper shows only while it helps**, and **a preview shows only what the player really gets**.
- **A demo of the game uses the real game** and looks like real play.

## Tutorials
- **Point at a button with the hand only.** Darkening the whole screen feels forced.
- **Use the game's own highlights**, never new marks. Drawn boxes look like debug tools.
- **Say it in a bubble that points at the part.**

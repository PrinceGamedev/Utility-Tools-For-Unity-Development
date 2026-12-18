# Example: an agent takes store screenshots without UI

Store screenshots need exact sizes, no buttons or menus on screen, and interesting moments from different levels. An
agent did this for three real mobile games: it studied each game, picked levels and moments, hid the UI, and captured
every size. The person only described what to show.

In the real runs, the agent wrote its own capture tool inside each game. The table below shows how to do the same
with AI Console commands. Check each store's current size rules before you upload. For example, Google Play phone
screenshots can't be more than twice as tall as they are wide, so 1320×2868 is too tall for it.

## The prompts that were used

These are the real prompts, cleaned up:

1. > I need store screenshots of this game. It's level-based, so pick levels that show different animals running in
   > the loop and sorting, without any UI. Sizes 1320×2868 and 2048×2732. Analyse the game; don't guess anything.
2. > Look at how we took screenshots in the other game's sessions, and do it the same way.
3. Corrections from another game (a 3D cube puzzle):
   > Don't show any UI, like buttons or the rules panel. We have different themes, so show those too, in different
   > levels, with the cat showing. Make 10 screenshots.
   >
   > The cube faces the same direction in every shot. That's the problem.
   >
   > Where is the 2048×2732 set? I need that too.

## The sizes

| Size | Store slot |
|---|---|
| 1320×2868 | iPhone 6.9" (App Store) |
| 2048×2732 | iPad 12.9" / 13" (App Store) |

## What the agent does

| Step | What happens | AI Console command |
|---|---|---|
| 1. Understand the game | Reads the level data and gameplay code to find which levels show the most variety (animals, themes, mechanics) | — |
| 2. Write a capture script | An Editor script with an `[AgentCommand]` that sets the Game view size, hides every Canvas, loads a level, plays real moves from the level's solution, and captures frames | `refresh` |
| 3. Capture | Runs the script for each size | `run store.shots 1320x2868`, `run store.shots 2048x2732` |
| 4. Check every image | Opens each PNG. Checks the exact size, that no UI shows, and that the moment is interesting | `screenshot game` to re-check one view |
| 5. Retake | Retakes any weak shot with another level or moment | `run store.shots …` |

A sketch of the command:

```csharp
using UtilityTools;

static class StoreShots
{
    [AgentCommand("store.shots", "store.shots <width>x<height>: captures the store set at that size")]
    static string Capture(string size)
    {
        // Parse the size, set the Game view to it, enter Play Mode,
        // hide all canvases, load each picked level, play solution moves,
        // capture a short burst of frames per shot, then pick the best one.
        return "saved 10 shots to Recordings/StoreShots/" + size;
    }
}
```

The real runs captured a **burst of frames per shot** (16 in one game) and kept the best one, plus every frame in case
the person preferred another moment.

## What went wrong, so your agent can avoid it

These were the person's corrections in the real runs:

- **Everything looked the same.** The 3D cube faced one direction in every shot. Vary angles, themes and levels on
  purpose.
- **A size was missing.** Make every size you were asked for, and say where each set is saved.
- **UI hidden everywhere.** Hide hints and overlays too, not only the main Canvas.
- **iPad framing.** On iPad's wider screen shape, the board can look smaller with more background around it. That
  matches real play, but say so, so the person isn't surprised.
- **Don't leave changes behind.** Unity may change project files when it opens. Tell the person which changes are yours
  and which aren't.

## What the person got

For one game: 20 screenshots (10 per size), each checked at the exact size with no UI. They were saved in one folder per
size, with every burst frame kept next to them and an overview sheet of each set.

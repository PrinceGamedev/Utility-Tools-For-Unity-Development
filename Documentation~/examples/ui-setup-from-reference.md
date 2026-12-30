# Example: an agent builds a UI screen from a reference image

This is how a real shop screen for a mobile game was built. The artist's reference image and sprites went in, and an
agent built the screen in Unity, checked it, and took corrections in plain words.

In the real run, the agent read the AI Console's status and used `refresh`, plus a capture script from the project
itself. The table below shows how to do the whole thing with AI Console commands alone.

## What you give the agent

- **The reference:** the artist's full-screen mock-ups (in the real run, 2 PNGs at 1125×2436).
- **The art:** the sliced sprites (in the real run, a zip with 83 sprites).
- **One prompt.**

## The prompts that were used

These are the real prompts, cleaned up:

1. > Here is the new shop screen (`Shop_Screen_Export.zip`). Some mechanics changed. Analyse the reference first,
   > then make a preview with the original assets, then build it.
2. > Yes, build it.
3. Then short visual corrections, one at a time, each with a screenshot when it helped:
   > The notification badge should sit on top of the button, like the others.
   > Make every notification badge the same size.
   > Use this image as the gameplay background so it doesn't stretch on iPad.
   > Centre the items by how they look, not by their boxes. Some have more empty space in the corners.

## What the agent does

| Step | What happens | AI Console command |
|---|---|---|
| 1. Understand | Reads the reference and the current screen's script and scene. Asks **once** about anything the mock-up doesn't cover | `inspect <path>` |
| 2. Bring the art in | Copies the sprites into the project and sets the import settings | `refresh` |
| 3. Measure | Reads positions, sizes, font sizes and colours off the reference image with a script, not by eye | — |
| 4. Build with code | Writes an Editor **builder script** that creates the whole hierarchy. This makes the build repeatable, and a fix only needs a rerun | `refresh`, then `run ui.build.shop` |
| 5. Look | Enters Play Mode and takes a screenshot of the Game view, then compares it with the reference | `play`, `screenshot game`, `stop` |
| 6. Fix and repeat | Changes the builder, runs it again, takes a new screenshot | `refresh`, `run …`, `screenshot game` |
| 7. Ask you | For the things a person judges better: the Game view size, how a motion feels, a final look | `ask …` |

The builder script is a normal Editor script with an `[AgentCommand]`, so the agent can run it but nothing else:

```csharp
using UnityEditor;
using UnityEngine;
using UtilityTools;

static class ShopScreenBuilder
{
    [AgentCommand("ui.build.shop", "ui.build.shop: rebuilds the shop screen from the measured layout")]
    static string Build()
    {
        // Load the scene or prefab, find or create the Canvas,
        // create every element with the measured RectTransform values,
        // assign sprites and TextMeshPro settings, then save.
        AssetDatabase.SaveAssets();
        return "shop screen built";
    }
}
```

`screenshot game` includes the UI in Edit Mode too, so layout can be checked without `play`. Use **Play Mode** for
anything a script builds or moves at runtime. Have the agent `ask` you to set the Game view to the reference size (for example
1125×2436) once, before it compares.

## What went wrong, so your agent can avoid it

These were the person's corrections in the real run. Put them in your agent's instructions:

- **Other screen shapes.** A layout that matches on a phone can stretch on an iPad. Check a tall phone and a tablet
  aspect ratio.
- **Same thing, same size.** All notification badges must be the same size and sit at the same spot on each button.
- **Centre by look.** Sprites have uneven empty space. Centre them by their visible pixels, not by their rectangle.
- **Keep what was there.** Buttons that sat below the old screen still need a place; the top bar must not overlap
  the new layout.
- **One change at a time.** Commit after each correction that the person accepts, so a bad step is easy to undo.

## A skill file you can copy

Agents that support skills (Claude Code, for example) can load this when you hand them a UI mock-up. Save it as
`.claude/skills/game-ui-setup/SKILL.md` in your project, and change the project facts at the top.

```markdown
---
name: game-ui-setup
description: Build, re-skin or fix a Unity UI screen, popup or HUD from an artist's reference image and sprites. Use when the user gives a UI mock-up or art zip, says "set up this screen", "match the reference", or asks to fix how UI looks or lines up.
---

# Game UI setup

The person judges by eye, zoomed in. Remove rounds: measure, build, render it yourself, compare, then show it.

Project facts (edit these): Canvas reference size 1125x2436, CanvasScaler matched on height. TextMeshPro. Buttons
use <your press script>. Tweens use <DOTween / your choice>.

Steps:
1. Understand. If the project has a UI rules doc, list its headings and read the general rules plus the sections for
   this screen's parts, not the whole file. Read the current screen's script and scene. List what the mock-up
   doesn't cover. Ask once, with your recommendation for each question.
2. Bring the art in under Assets/<YourUiFolder>/<Screen>/, with the right import settings. Then `refresh`.
3. Measure every position, size, font size and colour from the reference image with a script. Never guess.
4. Build with an Editor builder script that has an [AgentCommand]; never edit the hierarchy by hand.
   `refresh`, then `run <command>`.
5. Look: `play`, `screenshot game`, `stop`. Compare with the reference in numbers and enlarged crops. Fix the
   builder and repeat until it matches.
6. Ask the person (`ask <instruction>`) for what needs a human: Game view size, motion feel, final approval.

Before showing anything:
- Checked at a phone and a tablet aspect ratio.
- Same elements have the same size and placement (badges, buttons, icons).
- Sprites centred by their visible pixels.
- Text has room for 1-, 2- and 3-digit numbers and the longest translation.
- Say what you have not seen: a screenshot shows layout, not motion.
```

## Why this works

- The agent never guesses what the screen looks like. It sees a screenshot after every change.
- The builder script makes each fix a rerun, so nothing drifts.
- `ask` hands the person the parts that are quick for a human and slow for an agent.

# Buttons, bars and badges

## Buttons
- **Parts made while the game runs get what the scene's parts get:** press motion, sounds, the language's font. An installer that ran at scene load missed the buttons of three screens.
- **One main button per screen:** the biggest and brightest. The way out is quieter: the same art at about 0.8, set a little apart. At 0.7 it
  read as too small; at full size it competed.
- **Exception:** a confirmation ("Are you sure?") has two buttons of the same size; colour tells them apart.
- **Use the game's shared button.** A screen never draws its own.
- **The press is the shared one.** A special press only when asked, as one quick try shown early.
- **A button shrinks towards its middle.** Check the pivot.
- **The area that takes the tap never shrinks.** Only a child with the picture is pressed in. When the whole button shrinks, the finger near its edge is no longer on it, and the tap is lost.
- **What is drawn on a button is its child**, so it moves with the press.
- **Letters with tails ("Try Again") sit lower.** Measure the centre on a capture.
- **Icon + text + price are centred as one group**, because the price changes.

## Taps
- **Small targets get a finger-sized invisible button.** When a whole row is the action, the whole row is the button.
- **No button works while the screen animates.** Hold taps for that time; a looping idle doesn't hold them.
- **Two buttons tapped together open one screen.**
- **A screen on its own canvas needs its own raycaster.** Prove a tap lands; don't read it from the hierarchy.
- **The back key closes the top screen or popup**, like its close button.
- **Nothing opens by itself** while the screen is loading, animating or teaching.

## Bars
- **Cut the fill from the track's own file.** Position first, then the curve: the same frame and borders as the track, the shape moved in
  by the measured width of the rim. Pills and rounded boxes fitted by eye were rejected every time.
- **The fill passes through every value**, and the number runs with it. Never jump in whole steps.
- **A plain bar has a round leading end. A bar with dividers has a straight one** that stops on each line.
- **Always show the number**, as large as fits inside the fill with its outline. "/" is taller than the digits.
- **Centre the number on the part of the bar the player sees.** If a picture covers one end, leave that end out.
- **A picture at a bar's end has its middle on the bar's middle.**
- **A bar running through a list is one object behind the whole list**, not one piece per row.

## Badges
- **A number in a badge keeps room at its far edge** for every value.
- **A badge asks for attention by swelling once in place**, not by hopping and tilting.
- **One of each.** Check that a cut picture doesn't already contain the badge you are adding.

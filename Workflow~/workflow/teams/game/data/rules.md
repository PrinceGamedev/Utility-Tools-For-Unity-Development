# Data and reward rules

They come from bugs in real games. *(general)* = good practice, not proven here yet.

## Giving
- **Save a reward the moment it is given,** then animate. Coins saved when the first flying icon landed were lost when the game was closed in that second.
- **The amount never depends on the animation.** A reward with a single flying icon was never paid.
- **Claims run one after another, and each only once.** Two quick taps must not pay twice. Mark it claimed in the same save as the reward.
- **A claim ends properly when its screen is gone.** The row was destroyed while the answer was still coming, and the reward was lost.
- **What was earned and not claimed is paid later, exactly once:** app closed, day over, event ended.

## Paying
- **Subtract from the saved amount, not from the number on the screen,** which can be behind.
- **A bought item is saved at once,** not a second later with the next autosave.
- **A buy button gets its listener once.** A second one buys twice.
- **Cancelled, failed, offline and restored purchases** *(general)* each have their own way back to a normal screen.

## Saving
- **An old save always loads.** *(general)* New fields have a safe value; nothing is renamed without reading the old name.
- **A new feature has its own names for its keys,** so it can be reset or removed without touching others.
- **Two devices or two sign-ins** *(general)*: say which one wins, and ask before anything is overwritten.
- **Times come from one clock** *(general)*, and changing the phone's clock must not pay out.

## Events that are sent
- **Once per event, in the order it happened,** also when the screen is opened again. "First" events need a saved mark.
- **They carry the app's real version,** and nothing that says who the player is.
- **Off in the Editor, or marked as a test.** *(general)*

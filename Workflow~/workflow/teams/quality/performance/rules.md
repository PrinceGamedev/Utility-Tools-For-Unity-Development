# Performance and build rules

They come from measurements and builds of real games. *(general)* = good practice, not proven here yet.

## Speed
- **Switch heavy parts on one by one, a frame apart.** A shop that showed all its packs at once had a frame of 34 ms, one by one 17 ms.
- **A motion starts one frame after its screen first shows.** That first frame is slow, and a motion started in it jumps.
- **Work that takes long waits for a quiet moment,** in small parts: a search, a big list, reading a picture.
- **Nothing runs every frame that could run once.** *(general)* Look for work in `Update` on things nobody sees.
- **After the app comes back, time has jumped.** Loops and particles must take that as one frame.

## Pictures
- **Large soft pictures (sky, glow, rays) show steps when compressed hard.** Use ASTC for them on Android, and look on the phone.
- **A new screen's pictures are packed only when their folder is in an atlas.** Check it; don't assume.
- **No mipmaps for flat UI, no bigger than it is shown.** *(general)*

## Builds
- **No script is saved while a build or the game runs.** Tell the others before you start.
- **One build for all fixes of a round.** Five builds for small steps once took an hour.
- **A build that asks something waits for ever:** the person chooses once, and it is remembered for that kind of build (`unity.py answer … --remember`).
- **Release builds** *(general)*: logs off, test menus and test accounts out, the version and bundle number raised.
- **Files a build writes** (stamps, generated settings) are not mixed into other commits.

# Speed: frames, hitches, loading

*(general)* = good practice, not proven here yet.

- **Switch heavy parts on one by one, a frame apart.** A shop that showed all its packs at once had a frame of 34 ms, one by one 17 ms.
- **A motion starts one frame after its screen first shows.** That first frame is slow, and a motion started in it jumps.
- **Work that takes long waits for a quiet moment,** in small parts: a search, a big list, reading a picture.
- **Nothing runs every frame that could run once.** *(general)* Look for work in `Update` on things nobody sees.
- **After the app comes back, time has jumped.** Loops and particles must take that as one frame.

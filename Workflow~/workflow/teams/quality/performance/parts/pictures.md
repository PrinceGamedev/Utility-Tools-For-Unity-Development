# Pictures, textures, atlases, memory

*(general)* = good practice, not proven here yet.

- **Large soft pictures (sky, glow, rays) show steps when compressed hard.** Use ASTC for them on Android, and look on the phone.
- **A new screen's pictures are packed only when their folder is in an atlas.** Check it; don't assume.
- **No mipmaps for flat UI, no bigger than it is shown.** *(general)*

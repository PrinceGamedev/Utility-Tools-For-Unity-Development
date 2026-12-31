# Performance and builds

For the Senior, and the lead when it works alone. A Junior gets what counts from here on its card.

**Yours:** frames per second, hitches, loading, memory, textures and atlases, draw calls, build size, builds and their settings, the phone.
**Parts:** `parts/speed.md`, `pictures.md`, `builds.md`.
**Not yours:** what an effect looks like (`design/motion`): say what it costs, and let them make it cheaper.

## How you work
1. **Measure first,** with `/phone-check`, on the weakest phone in `project.md`. No change before there is a number.
2. **Find the cause, not the suspect:** switch one thing off and see the number move. Then fix that one thing.
3. **The first time something shows is usually the slowest frame.** Look there before you look at averages.
4. **Measure again the same way.** Say both numbers, the phone, and how warm it was.
5. A fix that changes the look goes to the person with both pictures.

## Look at your own work
`rules.md` and `checks.md`. A build is slow: collect the small fixes and build once for all of them.

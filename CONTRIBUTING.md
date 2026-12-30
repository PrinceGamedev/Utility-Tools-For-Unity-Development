# Contributing

Thanks for helping. Every kind of help counts, including bug reports, questions and "this part confused me".

## Ways to help

| You have… | Do this |
|---|---|
| A bug | [Open an issue](https://github.com/PrinceGamedev/Utility-Tools-For-Unity-Development/issues/new/choose) with the **Bug report** form |
| An idea or a missing feature | [Open an issue](https://github.com/PrinceGamedev/Utility-Tools-For-Unity-Development/issues/new/choose) with the **Feature idea** form |
| Benchmark numbers from your project, machine or agent | Open an issue with the **Benchmark result** form |
| A fix or a feature you've built | Send a pull request (see below) |

Not sure if something is a bug? Open an issue anyway, or email **gamedeveloper.prince@gmail.com**.

## Set up for development

1. Clone the repo next to a Unity project (Unity 2021.3 or newer; Unity 6 is tested most).
2. In that project's `Packages/manifest.json`, point the package at your clone and mark it testable:

   ```json
   "dependencies": {
     "com.utilitytools.core": "file:../../Utility-Tools-For-Unity-Development"
   },
   "testables": [ "com.utilitytools.core" ]
   ```

   The path is relative to the `Packages/` folder.
3. Open the project. Your edits to the clone now compile in Unity.
4. Run the tests: **Window → General → Test Runner → EditMode**, or ask an agent to send `test editmode UtilityTools`.
   See [Running the tests](Documentation~/testing.md).

## Pull requests

- **One change per pull request.** Small ones get reviewed faster.
- **All tests pass**, and new behaviour has a test.
- **Docs updated:** if you change what a user or agent sees, update the page in `Documentation~/` that covers it.
- **Versions:** bump the feature version and add a changelog entry as [VERSIONING.md](VERSIONING.md) describes. If you're
  unsure, leave it to the reviewer.
- **Commit `.meta` files** for any new file under `Editor/`, `Runtime/` or `Tests/` (Unity creates them).

## What this project cares about

- **Light.** It must run well on a PC with 8 GB of RAM. No background processes, no extra Unity instances, nothing that
  runs while the Editor is idle.
- **Measured.** If a change claims to be faster or cheaper, include the numbers and how you got them. See
  [Benchmarks](Documentation~/benchmarks.md) for how the existing numbers were measured.
- **Data, not guesses.** The [trace](Documentation~/ai-console/trace.md) records why requests wait. If it can't answer a question, extend
  the recorder in `Editor/Console/Trace` first, with its word in the legend and a test, and then look again.
- **Correct for agents.** Agents must never be shown stale or wrong data. Being cheap matters less than being right.
- **Few tokens.** Every line an agent reads costs tokens. The managed section in `CLAUDE.md` / `AGENTS.md` has a size
  budget that a test enforces.
- **Editor-only by default.** Only code that games really need goes in `Runtime/`, since that code ships in builds.

## Code style

- Match the code around you: C# with the Unity naming style already used in the package.
- Name things so they don't need comments; comment only *why*, never *what*.
- Keep methods small with one job each.

## License

By contributing, you agree that your contribution is released under the [MIT License](LICENSE.md), like the rest of
the project.

# Tools

Everything you need to know to use them is here and in the file named. **Never open a tool's code** (`.py`, `.js`): it is long and tells you nothing more. A tool that lacks something → say so in your report.
In the project's folder; `W` = `.claude/workflow`. On a Mac the command is often `python3`.

| Need | Command | More |
|---|---|---|
| The best chain for a moment | `python .claude/library/lib.py best <about>` | `W/preview/library.md` |
| Find a piece of motion, particles, UI | `python .claude/library/lib.py index <kind>`, `show <name>` | `W/preview/library.md` |
| Keep the person's rating | `python .claude/library/lib.py learn <page> "<answer>"` | `W/preview/library.md` |
| See and combine pieces by hand (for the person) | `python W/preview/build.py --library --out library.html` | |
| Build a preview | `python W/preview/build.py <folder>` | `W/preview/README.md` |
| Try a screen's C# logic on the page | `python W/preview/film.py play <page>` | `W/preview/logic.md` |
| Its mistakes, pictures, numbers | `python W/preview/film.py check|sheet|still|numbers|info` | `W/preview/README.md` |
| A reference video as frames | `python W/preview/film.py video clip.mp4 out.png --frames 24 --from 1 --to 2` | |
| **The pick into Unity**, a screen or only its motion | AI Console `run ui.build <folder> <Assets/….prefab>`, `run motion.build <json> <Assets/….asset>` | `W/preview/into-unity.md` |
| Is Unity like the page? | AI Console `run ui.shot …`, then `python W/preview/film.py compare …` | `W/preview/into-unity.md` |
| Particles as pooled prefabs | AI Console `run fx.build <numbers.json> <Assets/folder> <units per pixel>` | `W/preview/particles.md` |
| Measure a design or a capture | `python .claude/skills/ui-setup/scripts/measure.py` | `skills/ui-setup/SKILL.md`, "Measuring" |
| Measure the game on a phone | `python .claude/skills/phone-check/scripts/phone.py` | `skills/phone-check/SKILL.md` |
| Rate work, see how agents do | `python W/scripts/team_log.py` | `W/team.md`, section 8 |
| Unity itself | AI Console: only the sections you need of `Logs/AIConsole/AI-README.md` | |

## Read little
- One section of a long file: `sed -n '/^## 4/,/^## 7/p' W/team.md`. Its headings: `grep -n '^#' file`.
- Look at one picture that shows much (a `sheet` with all states, about 1200 pixels wide), not many single ones. A crop only where something is doubtful.
- Print results short: a long `numbers` file goes to `--all <folder>`, not to the screen.
- Put commands that belong together in one call.

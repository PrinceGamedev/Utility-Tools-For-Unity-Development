# Commands

Agents drive the Editor by writing commands to a file. Unity picks the file up, runs the commands in order and writes
the answer next to it.

## Sending commands

### Several agents (the normal way): `queue/` → `results/`

Each agent writes its own request file, so no batch is lost and nobody reads someone else's answer:

1. Write the commands, one per line, to `Logs/AIConsole/queue/<agent>_<anything>.txt`. Write it as `<name>.tmp` first,
   then rename it, so Unity never reads half a file. The agent id is the text before the first `_`.
   **Each session picks its own name** (`ui-4821`, not `myagent`) and a random **session code** it puts on a line
   `session <code>` in every request. If another session still uses that name, Unity refuses the request instead of
   letting two sessions share keys and messages; a name whose session has been gone for 30 minutes is taken over.
2. Unity runs one batch at a time, oldest file first, and writes the answer to `Logs/AIConsole/results/<same name>`.
3. The batch is finished when the answer starts with `state=done`.

```bash
f=Logs/AIConsole; r=ui-4821_$(date +%s).txt
mkdir -p $f/queue
printf 'session s7f3k\nrefresh\n' > $f/queue/$r.tmp && mv $f/queue/$r.tmp $f/queue/$r
for i in $(seq 600); do grep -q '^state=done' $f/results/$r 2>/dev/null && break; grep -q '^state=blocked' $f/status.txt && break; sleep 0.2; done
cat $f/results/$r 2>/dev/null; grep -h '^state=b' $f/status.txt
```

The loop stops early when a dialog blocks Unity and prints why (see [Dialogs and a busy Editor](dialogs-and-busy.md)).
Several commands in one file cost one round trip instead of one per command.

### One agent only: `commands.txt` → `results.txt`

Write the commands to `Logs/AIConsole/commands.txt`. Unity takes the file (it disappears), runs it and rewrites
`results.txt`. Its batches belong to the agent `anonymous`.

> `commands.txt` is one shared file: two agents writing it within a fraction of a second lose a batch. Use `queue/`
> whenever more than one agent may work.

### The answer

```
state=done
#1 refresh -> done: compiled (3.2s)
#2 play -> done: mode=play (1.4s)
#3 wait 5 -> done: waited 5s
#4 stop -> done: mode=edit (0.6s)
status: state=ok mode=edit
```

When all is well the answer is this short. The status line adds `warnings`, `queue`, `lease`, `keys`, `waiting` and
`agents` only when there are any; `status.txt` always has every field. When something is wrong, the first line also
has `batch`, `picked_up`, `agent` and `request`, and the full status follows with the errors under it. (`results.txt`
always keeps `batch` and `picked_up`, because every batch rewrites that one file.)

Each line is `#k <command> -> queued|running|done|failed: <result>`. Output longer than a line goes to
`Logs/AIConsole/out/` and the result names the file. Answers older than a day are deleted; `history.jsonl` keeps one
line per finished batch, with how long it waited and how long each command took.

## All commands

| Command | Does | Result |
|---------|------|--------|
| `refresh` | Imports changed assets, compiles changed scripts | `compiled` / `compile failed: N error(s)` (naming whose files broke it) / `imported; no script changes` |
| `compile` | Requests a script compile | As `refresh` |
| `compile all` | Clean rebuild of every assembly (slow); every compile warning is reported again | As `refresh` |
| `clear` | Clears the console like the Clear button (compile errors stay) | `cleared` |
| `play` / `stop` | Enters / leaves Play Mode | `mode=play` / `mode=edit`, or why not. While agents work, scripts saved during the game load after `stop`, and `refresh` is refused until then |
| `pause` / `resume` | Pauses / resumes Play Mode | |
| `wait <s>` | Waits up to 300 s, e.g. between `play` and `stop` | |
| `mark <label>` | Adds a marker entry to bracket a test run | The marker's `#id` |
| `show <id>` | Opens the AI Console on that entry for you | |
| `ask <text>` | Shows a request card and waits for you | `user=done note="…" logs=#a..#b` |
| `status` | Nothing; the batch ends with the status line | |
| `times [today\|<N>h\|<N>d\|all] [agent]` | Adds up where the time went (default: last 24 hours): by area, command and agent, the slowest commands, waits, and warnings for possible loops and a Unity session that got slow | The report, also in `time-report.md` |
| `scene` / `scene open <path> [force]` | Lists open scenes / opens one (`force` discards unsaved changes) | `opened …` |
| `packages resolve` | Re-reads `Packages/manifest.json`, waits for any compile | `resolved; compiled` |
| `run` / `run <id> [args]` | Lists / calls the project's agent commands | The method's return value and any warning or error it logged, or the error with its file and line |
| `test editmode\|playmode [filter]` | Runs Unity tests; filter = regex on the full test name | `passed=N failed=N … results=tests/….xml failing: …` |
| `reach <button> [\| <seconds> [\| <report at once> [\| <wait for>]]]` | Waits until a finger on that button of the running game would hit it, for 3 s without a break. Needs Unity UI | `PlayButton can be tapped`, or `failed: covered by Home/Gift_Screen` |
| `screenshot game\|scene [file.png] [w h]` | Saves a PNG | `saved shots/….png` |
| `inspect <path> [component]` | A GameObject's components and serialized fields | Summary + `out/` file |
| `lease …` | Reserves the whole Editor, see [Several agents](multiple-agents.md#the-editor-lease) | |
| `claim` / `release` / `keys` / `changes` | Keys for scenes, prefabs and files, see [Several agents](multiple-agents.md#keys) | |
| `hello <task>` / `tell <agent\|all> <text>` / `agents` / `handover <text>` | The [agents board](multiple-agents.md#the-agents-board): say what you work on, message others, see who does what, leave notes for the next session | `hello A: "…" — other agents: … — earlier work on this: …` |
| `menu <path>` | Runs a menu item. **Off** unless allowed in [Settings](settings.md) | |
| `call <Type.Method>` | Calls a static method without parameters in the project's code. **Off** unless allowed; prefer `run` | The return value or `ok`, and any warning or error it logged |

## Project commands: `run`

Mark a static method with `[UtilityTools.AgentCommand]` to let agents call it. It takes no parameters, or one `string`
with the rest of the line. Its return value is the result; throw to fail.

```csharp
using UtilityTools;

static class LevelCommands
{
    [AgentCommand("level.reset", "level.reset [index]")]
    static string ResetLevel(string args) { /* … */ return "reset level 2"; }
}
```

When the method throws, the answer names the line in your project, and the exception is logged like any other, so
`errors.md` has all its frames:

```
#1 run level.reset 9 -> failed: NullReferenceException: Object reference not set to an instance of an object (Assets/Editor/LevelCommands.cs:12 LevelCommands.ResetLevel)
```

`run` lists them; `run level.reset 2` calls one. Only marked methods can run, so agents never run arbitrary code.

This is also how agents change scenes and prefabs safely: they write a small editor script with an `[AgentCommand]`
that loads the asset, changes it and saves it, all in one command, then `refresh` and `run` it.

## Asking you for help

`ask Start level 3 and drop a block on the edge — then press Done` shows a card at the top of the AI Console with
**Done** / **Can't do it** and an optional note. The answer goes back to the agent with the ids of the logs written
while you did it, so it reads exactly the reproduction and nothing else. While it waits, status shows `ask=pending`.

## Tests

`test` needs the Test Framework package. It reports `passed=… failed=… results=tests/….xml` plus the names of failing
tests. It answers when Unity's test runner is really finished, clean-up included, so `play` can follow at once.

## Screenshots

The agent reads the PNG to check layout and camera framing. `screenshot game` captures the whole Game view
including UI, at the Game view's own resolution, in Play Mode and in Edit Mode; the open scene is not changed. In Edit
Mode a Game view must be open (it may be a hidden tab), and what scripts only build in Play Mode doesn't show. With a
size, and for `scene`, it renders the camera alone, without overlay UI. When the UI is missing, the answer says why and
what to do. Screenshots go to `shots/`.

## Commands while another agent holds the Editor

`status`, `show`, `mark`, `wait`, `lease`, `inspect`, `screenshot`, `claim`, `release`, `keys`, `changes`, `hello`, `tell`, `agents` and `handover` run even
while another agent holds the [Editor lease](multiple-agents.md#the-editor-lease). Everything else waits in the queue, and so does
a request that mixes one of these with, say, `refresh`.

`claim`, `release`, `keys`, `changes`, `hello`, `tell`, `agents`, `handover`, `status` and `lease renew|release|status` are also
answered between the commands of another agent's running request. One command that keeps Unity busy for minutes still
blocks everything: split long `run` commands into shorter ones.

## Speed

Measured on a real project (Unity 6, Windows):

| What | Time |
|------|------|
| A simple command (`status`, `help`, `mark`), from writing the file to reading the answer | about 0.3 s |
| Five commands in one file vs five files | 0.3 s vs 1.8 s |
| `refresh` with nothing to compile | about 3 s |
| A script compile | about 15–20 s |
| Entering Play Mode | about 13–15 s |
| Saving a change to a 5 MB prefab | about 3 s |

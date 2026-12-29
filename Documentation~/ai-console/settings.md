# Settings

Everything is in **Project Settings → Utility Tools → AI Console**. Team settings are saved in
`ProjectSettings/UtilityToolsConsole.asset`: commit it. Personal choices ("only for me") are saved in `UserSettings/`.

## Logging

| Setting | What it does |
|---------|--------------|
| Minimum level (all systems) | Logs below this level are dropped everywhere |
| Colour tags in Unity Console | Shows tag colours in Unity's own Console too |

## Systems

One row per ULog system: on/off, minimum level and colour. **Only for me** overrides a system just for you.
**Scan project for systems** finds systems that haven't logged yet. See [ULog logging](../logging.md).

## Tags

Every tag and where it is defined. **Find tags** looks for your static class of `LogTag`s; **Copy example** gives you
one to start from.

## Release builds

| Setting | Scripting define |
|---------|------------------|
| Keep all logs in release builds | `UTILITYTOOLS_LOGS` |
| Strip errors in release builds | `UTILITYTOOLS_STRIP_ERRORS` |
| Silence Debug.Log in release builds | `UTILITYTOOLS_SILENCE_UNITY_LOGS` |

## Logs in builds

A **Development** and a **Release** column. Turn on **Filter logs by tag** for a build type and tick the tags it keeps,
plus **Logs without a tag** and **Errors and exceptions (any tag)**. See
[ULog: logs in builds](../logging.md#logs-in-builds).

## Console

| Setting | What it does |
|---------|--------------|
| Max entries in session | How many entries the window and files keep |

## AI files

| Setting | What it does |
|---------|--------------|
| Write AI files | Writes `status.txt`, `errors.md`, `session.jsonl` and the rest for agents |
| Folder (project-relative) | Default `Logs/AIConsole` (git-ignored by Unity's default `.gitignore`) |
| Include info logs in session.jsonl | Off = only warnings, errors, compile messages and markers |
| Groups in errors.md | How many runtime error groups are listed (warnings get half). Compile errors are always listed in full (up to 200) |
| Frames per group | Project stack frames shown per error group |
| Rotate session.jsonl at (MB) | Starts a new file when it gets this big |

**Open folder** and **Write now** are shortcuts.

## AI agents

| Setting | Default | What it does |
|---------|---------|--------------|
| Agent instruction files | — | Add / Update / Remove the managed section per file; **Preview section** shows it (see [Setting up agents](agent-setup.md)) |
| Keep sections up to date | On | Refreshes existing sections after package updates |
| Accept commands (commands.txt, queue/) | On | Lets agents drive the Editor at all |
| Allow menu commands | **Off** | Allows `menu <path>` (any menu item) |
| Allow call commands | **Off** | Allows `call <Type.Method>` (static methods without parameters in project code). Prefer `run` with `[AgentCommand]` |
| Let agents answer dialogs | **Off** | Lets an agent press the dialog button you chose (see [Dialogs](dialogs-and-busy.md)) |
| Load scripts after Play Mode | On | While agents work, scripts saved while the game runs are loaded after it ends. Loaded into the running game they empty every static field, and most games hang |
| Remembered dialog answers | — | Dialogs answered the same way every time, each with **Forget** |

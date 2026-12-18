# Utility Tools for Unity 🎮

[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE.md)
[![Unity 2021.3+](https://img.shields.io/badge/Unity-2021.3%2B-black.svg?logo=unity)](#-installation)
[![Release](https://img.shields.io/github/v/tag/PrinceGamedev/Utility-Tools-For-Unity-Development?label=release)](https://github.com/PrinceGamedev/Utility-Tools-For-Unity-Development/tags)

**Let AI coding agents see and drive the Unity Editor: right answers, fewer tokens, no MCP server.**

The main tool is the **AI Console**. It works with any agent that can read and write files: Claude Code, Codex,
Cursor, Copilot, Gemini, Aider and others. The package also includes ULog logging and a few small Editor tools.

> **Free and open source (MIT).** Please try it and tell me what breaks, what's missing, or what you'd change:
> [open an issue](https://github.com/PrinceGamedev/Utility-Tools-For-Unity-Development/issues) or email
> **gamedeveloper.prince@gmail.com**. Every suggestion is read.

---

## 🤔 Why

AI agents can't see Unity. To find out what's wrong, they read `Editor.log`, which is huge and keeps errors you
already fixed. So they guess, try to fix errors that are already fixed, and burn tokens.

The **AI Console** gives them a short status file that is always current, and a way to send Unity commands
(refresh, play, run tests, select…). Measured with 144 real agent runs:

| | Reading Unity's log | With the AI Console |
|---|---|---|
| Correct answers | 25 / 72 | **72 / 72** |
| Billed tokens per task | 804K | **215K** (−73%) |
| Turns per task | 8.4 | **2.8** |
| Old, already-fixed errors shown | 118 / 120 checks | **0 / 120** |
| Editor slowdown | — | **none measured** |

![Correct answers by log size](Documentation~/images/benchmarks/accuracy-by-log-size.svg)

Full method, more charts and the limits of the tests: **[Benchmarks](Documentation~/benchmarks.md)**.

## ⚙️ How it works

```mermaid
flowchart LR
    A[AI agent] -- "1. reads" --> S["Logs/AIConsole/status.txt<br/>one line + current errors"]
    A -- "2. writes a command file" --> Q["queue/agent_1.txt<br/>refresh · play · test …"]
    Q --> U[Unity Editor<br/>AI Console]
    U -- "3. writes the answer" --> R["results/agent_1.txt"]
    U -- keeps current --> S
    R --> A
```

What an agent reads after it breaks a script:

```
state=compile-failed mode=edit compile=failed compile_errors=1 errors=0 warnings=0 queue=0 lease=free …
- Assets/Scripts/Player.cs:42:13 error CS0103: The name 'speed' does not exist in the current context
```

That's about 150 tokens, where the log costs thousands.

Several agents can work in one project at once:

- each one has its own command queue;
- each one takes **keys** before it edits a shared scene or prefab;
- they all see each other on a shared **agents board**.

## 🤖 What the AI Console does

| | |
|---|---|
| **👀 See Unity** | `status.txt`: one line plus the current errors. `errors.md`: current errors, grouped, with stack traces. `session.jsonl`: the full log, for searching |
| **🎮 Drive Unity** | 20+ commands: `refresh`, `play` / `stop`, `test`, `screenshot`, `inspect`, `scene open`, and `run` for your own `[AgentCommand]` methods… |
| **👥 Work together** | Several agents in one project. Each has its own queue. They share an Editor lease and **keys** for scenes, prefabs and files, and an **agents board** with messages, session names and handover notes |
| **🚧 Never stuck** | Says when Unity is blocked or busy (a dialog, a compile, an import). Agents can answer dialogs, and the answers can be remembered |
| **🙋 Ask you, and record** | For jobs that are costly or confusing for an agent, it asks you to do them, and gets back the logs written while you did. See below |
| **⚡ One-click setup** | Writes a short section into `CLAUDE.md`, `AGENTS.md`, `GEMINI.md`, Copilot and Cursor rules |

### 🙋 When a job is easier for you, the agent asks you

Some jobs burn tokens or go wrong when an agent tries them through code, for example:
- setting up a UI layout;
- dragging references in the Inspector;
- playing a level to reproduce a bug;
- judging whether something *feels* right.

For those, the agent sends one line:

```
ask Start level 3 and drop a block on the edge, then press Done
```

1. A card with that instruction appears at the top of the AI Console, with **Done**, **Can't do it** and an optional note.
2. You do the job in Unity as usual.
3. While you work, the console **records every log** you trigger.
4. When you press **Done**, the agent gets your note plus exactly those logs (`logs=#a..#b`). It reads your
   reproduction and nothing else.

You do the quick job that would cost the agent many turns, and the agent still sees what happened.

### 💡 Examples

Real workflows, with the prompts that were used:

| Example | What it shows |
|---|---|
| [Fix compile and runtime errors](Documentation~/examples/fix-errors.md) | The everyday loop: read one status line, fix, `refresh`, play and check. Ask you to reproduce a bug, and get back only those logs |
| [Build a UI screen from a reference image](Documentation~/examples/ui-setup-from-reference.md) | Give the agent the artist's mock-up and sprites. It builds the screen with a builder script, checks it with screenshots, and asks you only for what needs a human eye. Includes a skill file you can copy |
| [Take store screenshots without UI](Documentation~/examples/store-screenshots.md) | The agent studies the game, picks levels and moments, hides the UI and captures every store size. Taken from three real games |
| [Several agents at once](Documentation~/examples/several-agents.md) | Three windows on one project: hello, keys before shared files, messages, a refused duplicate name, handover to the next session |

**For you,** it replaces Unity's Console window:
- search, tags and grouped repeats;
- double-click a row to open the code;
- **Copy for AI** on any log, to paste into a chat;
- which agent is doing what, live.

Tested on Unity 6 (6000.1). APIs target Unity **2021.3+**. The AI Console is Editor-only. Only the small
`[AgentCommand]` attribute goes into your game.

---

## 📥 Installation

### Package Manager (Git URL) ✅ recommended

In Unity: **Window → Package Manager → `+` → Add package from git URL…**, then paste:

```
https://github.com/PrinceGamedev/Utility-Tools-For-Unity-Development.git
```

To pin a version, add a release tag (see [Tags](https://github.com/PrinceGamedev/Utility-Tools-For-Unity-Development/tags)):

```
https://github.com/PrinceGamedev/Utility-Tools-For-Unity-Development.git#v2.1.0
```

### Upgrading from 1.x

Version 2.0.0 gave the package a new ID, **`com.utilitytools.core`**. In your project's `Packages/manifest.json`,
replace the old Utility Tools entry with this one (and in `"testables"`, if you list it there), then let Unity resolve:

```json
"com.utilitytools.core": "https://github.com/PrinceGamedev/Utility-Tools-For-Unity-Development.git#v2.1.0"
```

Nothing else changes: settings, scripts and agent files keep working.

### Manual

Download or clone the repo and copy the package folder into your project's `Assets/` (or `Packages/`).

---

## 🚀 Quick start

1. **Open the AI Console:** **Tools → Utility Tools → AI Console** (`Ctrl+Shift+Alt+C`).
2. **Let your AI agents use it:** on the *Let AI agents use this console* card, press **Set up**. This adds a short
   section to `CLAUDE.md` / `AGENTS.md` that tells agents how to read Unity and send it commands. Commit those files.
3. **Ask your agent something:** *"Fix the compile errors"* or *"Play the scene and tell me what breaks."* The section
   from step 2 tells it what to do.

---

## 🧰 Also included

| Tool | What it does |
|---|---|
| **📝 ULog** | Logging by system, with on/off switches and tags. Everyday logs are compiled out of release builds. `Log.Info("Spawned", ("count", 3));` |
| **✨ `[Button]`** | Put `[Button]` on any method to get a clickable button in the Inspector |
| **🗂️ Editor tools** | Scene switcher, shortcuts, time scale, asset actions |

Only these (ULog, `[Button]`) and `[AgentCommand]` ship in your game builds: about 1,000 lines. Try them in the samples:
**Package Manager → Utility Tools → Samples**.

---

## 📚 Documentation

Full documentation, one page per topic: **[Documentation~/README.md](Documentation~/README.md)**

| AI Console | Other tools |
|------------|-------------|
| [The window](Documentation~/ai-console/window.md) | [ULog logging](Documentation~/logging.md) |
| [Files for agents](Documentation~/ai-console/files-for-agents.md) | [The `[Button]` attribute](Documentation~/button.md) |
| [Setting up agents](Documentation~/ai-console/agent-setup.md) | [Editor tools](Documentation~/editor-tools.md) |
| [Commands](Documentation~/ai-console/commands.md) | [Running the tests](Documentation~/testing.md) |
| [Several agents at once](Documentation~/ai-console/multiple-agents.md) | [**Benchmarks**](Documentation~/benchmarks.md) · [**Examples**](#-examples) |
| [Dialogs and a busy Editor](Documentation~/ai-console/dialogs-and-busy.md) | [Design: several agents in one project](Documentation~/design/agent-resource-keys.md) |
| [Settings](Documentation~/ai-console/settings.md) | [Versioning](VERSIONING.md) |
| [Troubleshooting](Documentation~/ai-console/troubleshooting.md) | [Changelog](CHANGELOG.md) |

---

## 🤝 Contributing and feedback

This project is open to everyone. What helps most right now:

- **Try it and report what happens:** bugs, confusing parts, and which agent and Unity version you use. Use
  [Issues](https://github.com/PrinceGamedev/Utility-Tools-For-Unity-Development/issues).
- **Share your numbers:** benchmark results from other projects, machines or agents.
- **Tell me directly:** email **gamedeveloper.prince@gmail.com**.
- **Suggest or build features:** [CONTRIBUTING.md](CONTRIBUTING.md) explains how to set up, test and send a pull request.

## 📦 Structure

```
<repo root>/
├── package.json          # UPM manifest
├── Runtime/              # ships in builds: [Button], ULog, [AgentCommand] (Auto-Referenced)
├── Editor/               # editor-only: AI Console, [Button] inspector, editor tools
├── Tests/Editor/         # EditMode tests
├── Samples~/             # ButtonDemo, LoggingDemo
└── Documentation~/       # these docs
```

The Runtime assembly is **Auto-Referenced**, so scripts in the default `Assembly-CSharp` can use `[Button]` and `ULog`
without any extra setup.

## 🔢 Versions

The **package version** (e.g. `2.1.0`) is what you install and pin. **Each feature has its own version** (AI Console,
ULog, `[Button]`…), which changes only when that feature changes; the [changelog](CHANGELOG.md) lists each release's
changes under the features they affect. See the installed versions in **Tools → Utility Tools → About**. Rules:
[VERSIONING.md](VERSIONING.md).

## 📜 License

MIT, see [LICENSE.md](LICENSE.md). Free to use in any project, including commercial games.

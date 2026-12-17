# Utility Tools for Unity 🎮

A lightweight collection of Unity Editor productivity tools:

- **🤖 AI Console:** a replacement for Unity's Console that people *and* AI agents can read. Agents read Unity's state
  and drive the Editor through plain files, with no MCP server, so it costs few tokens and works with any agent
  (Claude Code, Codex, Cursor, Copilot, Gemini…). Several agents can work on one project at the same time without
  overwriting each other.
- **📝 ULog:** logging by system, with on/off switches, tags, and everyday logs compiled out of release builds.
- **✨ `[Button]`:** clickable Inspector buttons for any method.
- **🧰 Editor tools:** scene switcher, shortcuts, time scale, asset actions.

Tested on Unity 6 (6000.1). APIs target Unity **2021.3+**.

---

## 📥 Installation

### Package Manager (Git URL) ✅ recommended

In Unity: **Window → Package Manager → `+` → Add package from git URL…**, then paste:

```
https://github.com/PrinceGamedev/Utility-Tools-For-Unity-Development.git
```

To pin a version, add a release tag (see [Tags](https://github.com/PrinceGamedev/Utility-Tools-For-Unity-Development/tags)):

```
https://github.com/PrinceGamedev/Utility-Tools-For-Unity-Development.git#v2.0.0
```

### Upgrading from 1.x

Version 2.0.0 gave the package a new ID, **`com.utilitytools.core`**. In your project's `Packages/manifest.json`,
replace the old Utility Tools entry with this one (and in `"testables"`, if you list it there), then let Unity resolve:

```json
"com.utilitytools.core": "https://github.com/PrinceGamedev/Utility-Tools-For-Unity-Development.git#v2.0.0"
```

Nothing else changes: settings, scripts and agent files keep working.

### Manual

Download or clone the repo and copy the package folder into your project's `Assets/` (or `Packages/`).

---

## 🚀 Quick start

1. **Open the AI Console:** **Tools → Utility Tools → AI Console** (`Ctrl+Shift+Alt+C`).
2. **Let your AI agents use it:** on the *Let AI agents use this console* card, press **Set up**. This adds a short
   section to `CLAUDE.md` / `AGENTS.md` that tells agents how to read Unity and send it commands. Commit those files.
3. **Log by system:** `static readonly LogChannel Log = new LogChannel("Spawn");` then `Log.Info("Spawned", ("count", 3));`.
4. **Add an Inspector button:** put `[Button]` on any method of a `MonoBehaviour`.

Try the samples: **Package Manager → Utility Tools → Samples** (Button Demo, Logging Demo).

---

## 📚 Documentation

Full documentation, one page per topic: **[Documentation~/README.md](Documentation~/README.md)**

| AI Console | Other tools |
|------------|-------------|
| [The window](Documentation~/ai-console/window.md) | [ULog logging](Documentation~/logging.md) |
| [Files for agents](Documentation~/ai-console/files-for-agents.md) | [The `[Button]` attribute](Documentation~/button.md) |
| [Setting up agents](Documentation~/ai-console/agent-setup.md) | [Editor tools](Documentation~/editor-tools.md) |
| [Commands](Documentation~/ai-console/commands.md) | [Running the tests](Documentation~/testing.md) |
| [Several agents at once](Documentation~/ai-console/multiple-agents.md) | [Design: several agents in one project](Documentation~/design/agent-resource-keys.md) |
| [Dialogs and a busy Editor](Documentation~/ai-console/dialogs-and-busy.md) | [Versioning](VERSIONING.md) |
| [Settings](Documentation~/ai-console/settings.md) | [Changelog](CHANGELOG.md) |
| [Troubleshooting](Documentation~/ai-console/troubleshooting.md) | |

---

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

The **package version** (e.g. `1.9.1`) is what you install and pin. **Each feature has its own version** (AI Console,
ULog, `[Button]`…), which changes only when that feature changes; the [changelog](CHANGELOG.md) lists each release's
changes under the features they affect. See the installed versions in **Tools → Utility Tools → About**. Rules:
[VERSIONING.md](VERSIONING.md).

## 📜 License

MIT, see [LICENSE.md](LICENSE.md).

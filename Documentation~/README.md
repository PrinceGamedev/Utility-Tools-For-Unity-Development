# Utility Tools — documentation

Each page covers one topic. Start with the overview and installation in the [main README](../README.md).

## AI Console

The Console replacement that people and AI agents both read, and the file interface agents use to drive Unity.

| Page | What it covers |
|------|----------------|
| [The window](ai-console/window.md) | Using the AI Console window: search, tags, panels, shortcuts |
| [Files for agents](ai-console/files-for-agents.md) | `status.txt`, `errors.md`, `session.jsonl`: what an agent reads, and in what order |
| [Setting up agents](ai-console/agent-setup.md) | The one-time **Set up** that teaches Claude Code, Codex, Cursor and others to use the console |
| [Commands](ai-console/commands.md) | Every command an agent can send to the Editor, and how to send it |
| [Several agents at once](ai-console/multiple-agents.md) | The queue, the Editor lease, keys for scenes and prefabs, merges, notes |
| [Dialogs and a busy Editor](ai-console/dialogs-and-busy.md) | `state=blocked` / `state=busy`, answering dialogs, remembered answers |
| [The trace](ai-console/trace.md) | Why a request waited, and what Unity spent the time on, from real data |
| [Settings](ai-console/settings.md) | Every option in Project Settings › Utility Tools › AI Console |
| [Troubleshooting](ai-console/troubleshooting.md) | What to do when something doesn't work |

## Agent workflow

| Page | What it covers |
|------|----------------|
| [Agent workflow](agent-workflow.md) | Shared commands, agents and rules for Claude Code in every project: UI setup, features, testing, review |

## Other tools

| Page | What it covers |
|------|----------------|
| [ULog logging](logging.md) | Logging by system, tags, and what stays in builds |
| [The `[Button]` attribute](button.md) | Clickable Inspector buttons for any method |
| [Editor tools](editor-tools.md) | Scene switcher, shortcuts, time scale, asset actions |
| [Running the tests](testing.md) | How to run the package's tests and what they cover |

## Examples

Real workflows, with the prompts that were used.

| Page | What it shows |
|------|----------------|
| [Fix compile and runtime errors](examples/fix-errors.md) | Read status, fix, refresh, play, and ask you to reproduce a bug |
| [Build a UI screen from a reference image](examples/ui-setup-from-reference.md) | Mock-up and sprites in, finished screen out, with a skill file to copy |
| [Take store screenshots without UI](examples/store-screenshots.md) | Exact store sizes, no UI, interesting moments from different levels |
| [Several agents at once](examples/several-agents.md) | Hello, keys, messages, refused duplicate names, handover |

## Background

| Page | What it covers |
|------|----------------|
| [Benchmarks](benchmarks.md) | Measured results: correct answers, tokens, turns, Editor overhead, with real examples |
| [Design: several agents in one project](design/agent-resource-keys.md) | Why keys work the way they do, with every experiment and measurement |
| [Versioning](../VERSIONING.md) | How package and feature versions are numbered |
| [Changelog](../CHANGELOG.md) | What changed in each release |

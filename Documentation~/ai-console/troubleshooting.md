# Troubleshooting

## An agent's command isn't picked up

Read `Logs/AIConsole/status.txt`:

| Status | Cause | Fix |
|--------|-------|-----|
| `state=blocked … dialog="…"` | A dialog is waiting in Unity | Answer it, or let the agent answer it. See [Dialogs](dialogs-and-busy.md) |
| `state=busy … progress="…"` | Unity is importing or compiling | Wait; it closes by itself |
| `state=busy … no dialog is open` | A long import, build or command | Wait |
| `state=closed` or an old `updated=` time | Unity isn't running, or is still opening | Open Unity; the first open after a version change can take minutes |
| `lease=<agent>` | Another agent holds the Editor lease | Wait, or `lease break` if that agent is gone |
| Nothing changes at all | Commands are off, or the file name is wrong | Check **Accept commands** in [Settings](settings.md); the request must be in `queue/` and end in `.txt` (not `.tmp`) |

## A save was refused

The command's result says why:

| Message | Meaning |
|---------|---------|
| `… is held by B (task) until …` | Another agent holds it. Claim it and wait your turn |
| `changed since you last looked` | Someone else changed it. Run `changes <file>`, then save again |
| `part … is held by B; claim your own part` | Another agent holds a part of this file. Claim the part you're changing |
| `was undone because it also changed …` | The save came from an old copy and couldn't be merged safely. Load, change and save in one command |

If **you** can't save a scene in the Editor, a note in the Console and the Scene view says which agent holds it.
`keys` (or `Logs/AIConsole/keys.json`) shows every key and when it runs out.

## A claim never gets `granted`

- `keys` shows who holds it and for how long. Keys run out after their time (at most 30 minutes), so a crashed agent
  can't block anyone for longer.
- `refused: you hold …`: the agent holds other keys. It must `release` them and claim everything in one go.
- `refused: the user has unsaved changes in …`: save or discard your changes in that scene or prefab.

## The same dialog appears at every start

Fix its cause, or remember the answer. See [Dialogs that keep coming back](dialogs-and-busy.md#dialogs-that-keep-coming-back).

## After a power cut or crash

Unity and the AI Console recover by themselves:
- `keys.json` that can't be read is set aside as `keys.unreadable-….json` and all keys are free.
- `status.txt` is rewritten when Unity starts.

Files an agent wrote just before the cut may be empty or full of zero bytes; check them before relying on them.

## Two agents lost a batch

Both wrote the shared `commands.txt`. With more than one agent, each uses its own file in `queue/`
([Commands](commands.md#sending-commands)).

## Agents still follow old instructions

The managed section in `CLAUDE.md` / `AGENTS.md` is outdated. In Project Settings › Utility Tools › AI Console › AI
agents, press **Update** (or turn on **Keep sections up to date**). See [Setting up agents](agent-setup.md).

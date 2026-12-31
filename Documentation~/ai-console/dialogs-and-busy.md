# Dialogs and a busy Editor

A dialog box stops the whole Unity Editor until someone answers it, and nobody sees it while Unity is in the
background. Before this was handled, agents waited minutes without knowing why. Now a watchdog reports it within about
a second.

## The states

The watchdog runs on its own thread, so it keeps working while Unity's main thread is stuck. When the Editor stops
responding it writes the reason into `status.txt`:

| Status | Meaning | What an agent does |
|--------|---------|--------------------|
| `state=blocked for=12s dialog="Warning" text="…" buttons="Yes\|No" answer="…"` | A dialog is waiting for an answer. Nothing in the queue runs until it's answered | Tells you the text and buttons |
| `state=busy for=3s progress="Hold on...: Importing assets"` | Unity's progress window (importing, compiling…), recognised by its progress bar even when it has a Cancel button. It closes by itself | Keeps waiting |
| `state=busy for=14s note="… no dialog is open"` | Still for 10 s or more with no dialog: a long import, build or command | Keeps waiting |
| `state=closed`, or nothing picked up within ~10 s | Unity isn't running | Asks you to open it |

The normal status line comes back as soon as the Editor runs again.

The agents' wait loop (see [Commands](commands.md#sending-commands)) stops as soon as status says `blocked` and prints
the dialog, instead of waiting until it times out.

## Answering a dialog

By default agents only tell you; you click the button in Unity.

With **Let agents answer dialogs** on (Project Settings › Utility Tools › AI Console, off by default), an agent can
press the button **you** chose:

1. The agent writes the button's label to `Logs/AIConsole/dialog.txt`, e.g. `No`.
2. Unity presses it and writes the outcome to `dialog-result.txt`: `pressed "No"`, `failed: no button "Maybe" … buttons="Yes|No"`, or `refused` when the setting is off.

An answer written while no dialog is open is discarded, so it can never press a later dialog's button.

### With a team of agents

Only the main session (the lead) talks with you, so only it asks. During a job it keeps `unity.py dialogs` running in
the background, which ends as soon as a dialog opens. The others keep waiting, and go on by themselves once you chose, here
or in Unity. The time you need doesn't count as "nothing happened". `unity.py dialogs --often` lists the dialogs that came
more than once, so the lead can ask before the job starts.

## Dialogs that keep coming back

Each dialog is counted across sessions (`seen=3` in the status, stored in `dialogs-seen.txt`).

- **From the second time**, the agent suggests fixing the cause for good. For dialogs known to repeat, the status
  carries the fix as `fix="…"`.
- **If you'd rather not fix it**, tell the agent to remember your answer. It writes the label and a second line
  `remember` to `dialog.txt`:

  ```
  No
  remember
  ```

  From then on Unity gives that answer by itself, every time, and logs it in the Console. This works even with
  agent answering switched off, because it's your own saved choice.
- **Builds are kept apart.** An answer given while an agent's command runs counts only for commands of agents, and one given during a build only for that kind of build: "Development" for an agent's
  development builds never decides its release build, nor a build you start by hand. Those still ask. In an agent's build the agent offers this the first time.
- Agents press and remember with one command: `python .claude/workflow/scripts/unity.py answer "Development" --remember`.
- Remembered answers are listed in **Project Settings › Utility Tools › AI Console › Remembered dialog answers**.
  **Forget** brings the question back. They're saved in the project settings, so the whole team shares them.
- Only that exact dialog is answered; any other dialog is still reported.

### Known repeating dialog: the Input System restart prompt

> "This project is using the new input system package but the native platform backends for the new input system are
> not enabled… Do you want to enable the backends? Doing so will RESTART the editor."

Unity shows this at every start when the Input System package is installed but **Player Settings › Active Input
Handling** is the old Input Manager. Fix it for good by setting Active Input Handling to **Both** (or **Input System
Package**), or by removing the Input System package if the game doesn't use it.

## Platforms

Dialogs are read on Windows. On macOS and Linux a blocked Editor shows as `state=busy`. Dialogs built without standard
Windows controls may show their title but no buttons.

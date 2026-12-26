# Files for agents

Unity writes its state into plain text files in `Logs/AIConsole/` (the folder can be changed in
[Settings](settings.md)). An agent reads them with its normal file tools: there is no MCP server and no tool schemas
in the agent's context, so reading Unity costs very few tokens.

`Logs/` is ignored by git in Unity's default `.gitignore`, so none of this ends up in commits.

## Read in this order, cheapest first

### 1. `status.txt` — one line, read it first

```
state=errors mode=play compile=ok compiled_at=2026-10-28T12:01:33.120Z compile_errors=0 errors=2 warnings=5 last_id=812 queue=0 lease=free unity=6000.1.17f1 updated=2026-10-28T12:04:11.300Z
```

| Field | Meaning |
|-------|---------|
| `state` | `ok`, `errors`, `compiling`, `compile-failed`, `closed`, or `blocked` / `busy` (see [Dialogs and a busy Editor](dialogs-and-busy.md)) |
| `mode` | `edit`, `play` or `paused` |
| `compile`, `compiled_at`, `compile_errors` | The last compile |
| `errors`, `warnings` | Counts in this session |
| `last_id` | The newest entry id |
| `queue`, `lease` | Requests waiting; who holds the Editor lease (see [Several agents](multiple-agents.md)) |
| `keys`, `waiting` | Keys held and agents waiting, shown only when there are any |
| `agents` | Active agents, shown only when more than one: read `agents.md` |
| `ask=pending` | An agent asked you something and you haven't answered yet |
| `commands=running` | A batch is running |

It costs about 30–45 tokens. Read it before anything else, and after every C# change.

When something is wrong, short lines follow the first one: up to 5 compile errors and the 3 newest error groups, then
`- … N more … in errors.md` if there are more:

```
state=compile-failed mode=edit compile=failed … compile_errors=2 errors=0 …
- Assets/Grid.cs:12:5 error CS0103: The name 'cellSize' does not exist in the current context
- Assets/Grid.cs:30:9 error CS1002: ; expected
```

Every command answer ends with the same status and lines, so after `refresh` an agent sees what broke without opening
another file. When nothing is wrong, the answer has a [shorter status](commands.md#the-answer); `status.txt` itself
always has every field.

### 2. `errors.md` — the full list, when status has more than it shows

Every compile error first (up to 200; beyond that a line says how many more), then error and warning groups, newest first:
- `#id` is the entry id (the same as in the window);
- `×N` is how many times it repeated;
- `at` lines are stack frames in project code only, so the agent doesn't read engine internals.

### 3. `session.jsonl` — one JSON object per entry, for details

Search it for `"id":812`, or read the lines after a known `last_id`. Never read it whole.

| Key | Meaning |
|-----|---------|
| `id`, `t` | Entry id, UTC time |
| `k` | `log`, `warning`, `error`, `exception`, `assert`, `compile-error`, `compile-warning`, `marker` |
| `sys`, `tags` | ULog system and tags |
| `msg` | Message |
| `fp` | Fingerprint: the same `fp` means the same issue |
| `mode`, `scene`, `frame`, `ctx` | Where it happened; `ctx` is the context object's path |
| `f` | Structured fields |
| `at`, `engine_frames` | Project stack frames; engine frames folded |
| `file`, `line`, `col` | For compile messages |

`session.prev.jsonl` holds the previous Editor session.

## Other files in the folder

| File | Written when |
|------|-------------|
| `AI-README.md` | Always. The agent's reference for everything on these pages, kept up to date by the package |
| `results/<request>` | An agent's command batch finished (see [Commands](commands.md)) |
| `results.txt` | A batch from `commands.txt` finished |
| `time-report.md` | The last `times` report: where the time went, from small commands to long test sessions |
| `trace/<start of the session>.txt` | One text file per Unity session (the last 100): every request, why it waited and what Unity did. See [the trace](trace.md) |
| `history.jsonl` | One line per finished batch: `written`, `picked_up`, `wait_s`, `run_s`, and in `cmds` each command (`c`) with its seconds (`s`) and `failed`. Kept when the answers are deleted, so it shows what agents waited for |
| `out/` | Long command output (inspect, run, changes) |
| `shots/`, `tests/` | Screenshots and test results |
| `lease.json`, `keys.json` | Who holds the Editor lease and which keys (see [Several agents](multiple-agents.md)) |
| `agents.md`, `agents.json` | The [agents board](multiple-agents.md#the-agents-board): who works on what, messages between agents |
| `dialog.txt`, `dialog-result.txt`, `dialogs-seen.txt` | Answering dialogs (see [Dialogs and a busy Editor](dialogs-and-busy.md)) |

## Why files and not a server

- **Tokens:** an agent reads one 40-token status line instead of loading tool schemas into every conversation.
- **Any agent works:** anything that can read and write files can use Unity, with no plugin per tool.
- **Speed:** a command round trip takes about 0.3 s (Unity checks for requests four times a second, and agents poll
  five times a second).

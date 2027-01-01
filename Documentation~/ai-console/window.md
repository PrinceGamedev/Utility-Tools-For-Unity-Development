# The AI Console window

Open it with **Tools → Utility Tools → AI Console** or `Ctrl+Shift+Alt+C` (rebindable in Edit → Shortcuts).

The AI Console replaces Unity's Console. It captures every log once and shows it to two readers:

| | People: the window | AI agents: files in `Logs/AIConsole/` |
|---|---|---|
| Overview | Type counts, system chips, timeline, error count in the tab title | `status.txt` (one line, about 30 tokens) |
| Problems | Pinned compile errors, coloured rows, Collapse `×count` | `errors.md`: grouped, newest first, project frames only |
| Details | Fields, context object, exception chain, folded engine frames, inline source | `session.jsonl`: one JSON object per entry |
| Shared reference | `#812` on every row | `"id":812` in every line |

Because both use the same ids, you can tell an agent "look at #812" and it finds the same entry.

## What it captures

- Logs from every thread, including plain `Debug.Log`. A leading `[Tag]` in the message becomes a tag.
- Compiler errors and warnings.
- Markers for Play Mode, compiles, clears, and agent activity (leases, keys, answered dialogs).

History survives script reloads.

## Searching

Type in the search box:

| Search | Finds |
|--------|-------|
| `word` / `"a phrase"` | Messages containing it |
| `-word` | Excludes it |
| `type:error` | Only errors (also `warning`, `log`) |
| `sys:Network` / `-sys:Audio` | One system, or everything except it |
| `#812` | One entry |
| `fp:<fingerprint>` | Every repeat of the same issue |
| `file:Spawner.cs` | Entries from that file |
| `/regex/` | A regular expression |

The type toggles (Log / Warning / Error) show live counts and combine with the tag bar.

## Tags

- Tags are **defined once in code** with their colour (`LogTag`, see [ULog](../logging.md)) and used anywhere. The window
  has no colour editing: the code is the single source.
- A log can have several tags: its ULog system, every leading `[Tag]` in the message, and tags added with
  `Tagged(...)`.
- The **tags bar** shows every tag as a coloured chip with its log count (and a red error count). Tags defined in
  code appear even before they are used.
- Click one or more chips to filter. With several selected, choose **Any** (the log has at least one) or **All** (it
  has every one).
- Right-click a system chip → *Mute for me*.

## Rows

- Columns: time, tags (one width for all rows so messages line up), message, fields, `File.cs:line` for compile
  messages, `#id`.
- Double-click a row to open the code.
- Right-click: Copy, Copy for AI, Copy JSON, Show Similar, Mute.

## The side strip

The strip on the left has one click per option and no menus. Options that are on show an accent marker.

- **View:** Follow, Error Pause, Clear on Play.
- **Sort:** one button cycles time → newest → severity → count → system → message (Shift+click goes back).
- **Who Is Next:** the panel **Who is using Unity** at the top: who works in Unity now and how far it is, who is next, and how the last tests ended. With one agent it lists that agent's own tests.
  Green works or passed, yellow waits or was blocked, red failed or stands still, grey is free; each agent has a colour of its own.
  Times come from earlier runs of the same test. It can only show what goes through Unity: while an agent thinks or writes code, Unity is free.
- **Panels:** Details, Systems, Timeline, and Dock (Auto → Bottom → Right).
- **Display:** smaller / larger text, roomy rows, engine frames.
- **AI:** copy the issues digest, open the AI folder.
- Settings and About are pinned at the bottom.

The chevron switches between icons with names and icons only; *Hide Strip* collapses it to a thin edge that brings it
back when clicked.

## Panels

- The details pane docks at the bottom or on the right (*Auto* picks right on wide windows). Drag the divider to
  resize it; double-click it to hide it.
- Systems, Timeline and Details open and close with their ▾/▸ arrows.
- The layout adapts to narrow windows and is remembered per user.

## Shortcuts

| Keys | Action |
|------|--------|
| `Ctrl/Cmd+F` | Search |
| `Ctrl/Cmd+C` | Copy the selected rows |
| `Ctrl/Cmd+Shift+C` | Copy for AI |
| `Ctrl/Cmd` + `=` / `-` / `0` | Larger / smaller / default text (also the strip's A− / A+) |

## Cards at the top

- **Let AI agents use this console:** the one-time setup, see [Setting up agents](agent-setup.md).
- **A request from an agent** (`ask`): what the agent needs you to do, with **Done** / **Can't do it** and an optional
  note. See [Commands](commands.md#asking-you-for-help).

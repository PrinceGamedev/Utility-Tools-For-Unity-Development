# Editor tools

All commands are under **Tools → Utility Tools**, and under **Assets → Utility Tools** for asset actions.

| Tool | Shortcut | Notes |
|------|----------|-------|
| AI Console | `Ctrl+Shift+Alt+C` | See [the AI Console window](ai-console/window.md) |
| Scene Switcher UI | `Ctrl+Q` next · `Ctrl+W` previous | Overlay of enabled Build scenes; ↑/↓, Enter, Esc, release to open. Physical `Ctrl` on macOS too (`Cmd+Q` would quit Unity); `Option` on macOS editors older than 2022.1 |
| Toggle Inspector Lock | `Ctrl+E` | Locks the focused Inspector, or all of them if none is focused |
| Open Package Manager | `Shift+X` | |
| Open In Explorer / Finder | `Ctrl+Shift+E` | Reveals the selected file, opens the selected folder, or the project root |
| Open Project Settings | `Ctrl+Shift+O` | |
| Open Player Settings | `Ctrl+Shift+Alt+P` | Deep-links to the Player tab (`Ctrl+Shift+P` is Unity's Pause) |
| Clear All PlayerPrefs | `Ctrl+Shift+D` | Asks for confirmation |
| Play From Bootstrap | `F5` | Enters Play Mode from the first enabled Build scene; restores normal play on exit |
| Force Recompile | `Ctrl+Shift+R` | |
| Time Scale | — | Window with a slider, presets, Pause and Step |
| Copy GUID | — | `Assets →` context menu; one per line for several assets |
| Copy Asset Path | — | `Assets →` context menu; one per line for several assets |
| Reserialize Selected | — | `Assets →` context menu |

Rebind shortcuts in **Edit → Shortcuts…** (search `Scenes/` for the switcher), or edit the `[MenuItem]` hotkeys.

**Tools → Utility Tools → About** (also Project Settings → Utility Tools) shows the installed versions and has a
*Copy versions* button for bug reports.

# Setting up agents

Set up once, then never explain the AI Console to an agent again.

## One-time setup

1. Open the AI Console (`Ctrl+Shift+Alt+C`).
2. On the **Let AI agents use this console** card, press **Set up**.

This writes a short managed section (about 700 tokens) into the agent instruction files your project already has, or
creates `CLAUDE.md` and `AGENTS.md`. Agents read those files at the start of every session, so they know how to:

- read Unity's state (`status.txt` → `errors.md` → `session.jsonl`);
- drive the Editor through their own request file in `queue/`;
- take keys before changing scenes, prefabs or scripts that other agents may change;
- handle a blocked or busy Editor;
- ask you for help in the AI Console.

For everything else they read `Logs/AIConsole/AI-README.md`, which the package keeps current.

## Supported files

| File | Read by |
|------|---------|
| `CLAUDE.md` | Claude Code |
| `AGENTS.md` | Codex, Cursor, Copilot, Jules, Aider and others |
| `GEMINI.md` | Gemini CLI |
| `.github/copilot-instructions.md` | GitHub Copilot |
| `.cursor/rules/unity-ai-console.mdc` | Cursor |

Manage them in **Project Settings → Utility Tools → AI Console → AI agents**: each file shows whether the section is
there, and has **Add** / **Update** / **Remove** buttons. **Preview section** shows the exact text.

## What gets written

Only the text between these markers is ever written or replaced; the rest of the file is yours:

```
<!-- utilitytools:ai-console:begin v11 — managed by Utility Tools … -->
…
<!-- utilitytools:ai-console:end -->
```

- With **Keep sections up to date** on, the section refreshes itself after a package update. Files without the
  section are never touched.
- Commit the files, so the whole team's agents get it.
- After updating the package, an older section shows as *outdated*; press **Update**.

## What the section costs

The section is kept under 2,800 characters (about 700 tokens); a test fails if it grows past that. Detail lives in
`AI-README.md`, which agents read only when they need it.

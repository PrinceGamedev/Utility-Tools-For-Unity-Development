# Setting up agents

Set up once, then never explain the AI Console to an agent again.

## One-time setup

1. Open the AI Console (`Ctrl+Shift+Alt+C`).
2. On the **Let AI agents use this console** card, press **Set up**.

This writes a short managed section (about 800 tokens) into the agent instruction files your project already has, or
creates `CLAUDE.md` and `AGENTS.md`. Agents read those files at the start of every session, so they know how to:

- read Unity's state (`status.txt` → `errors.md` → `session.jsonl`);
- drive the Editor through their own request file in `queue/`;
- take keys before changing scenes, prefabs or scripts that other agents may change;
- handle a blocked or busy Editor;
- ask you for help in the AI Console;
- read only the parts of your project's docs that the task needs (see below).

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
<!-- utilitytools:ai-console:begin v12 — managed by Utility Tools … -->
…
<!-- utilitytools:ai-console:end -->
```

- With **Keep sections up to date** on, the section refreshes itself after a package update. Files without the
  section are never touched.
- Commit the files, so the whole team's agents get it.
- After updating the package, an older section shows as *outdated*; press **Update**.

## Reading only the relevant docs

Agents load `CLAUDE.md` or `AGENTS.md` in every session. Other docs cost nothing until an agent opens them. The section
tells agents that for an `.md` over about 10 KB they list its headings first, then read only the sections for the job.
That also covers rules such as "read the UI rules before any screen": the agent reads the general rules plus, say,
*Text* and *Bars*.

It is an instruction, not a lock: an agent can still open a whole file. To help it:

- give each topic its own `##` heading, with a name that says what is in it;
- put the rules that always apply in the first section;
- keep your own part of `CLAUDE.md` short, and move details to docs it points to.

## What the section costs

The section is kept under 3,250 characters (about 800 tokens); a test fails if it grows past that. Detail lives in
`AI-README.md`, which agents read only when they need it.

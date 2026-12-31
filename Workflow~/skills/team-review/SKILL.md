---
name: team-review
description: Show how the agents work over time and where the time goes, then improve them - scores by agent and area, repeated mistakes, slow commands and test sessions. Use when the user asks how the team is doing, why work is slow, to improve, rate or replace an agent, or gives feedback on how you worked.
argument-hint: "[days, or feedback for the lead]"
---

# Team review

Follow `.claude/workflow/team.md`, sections 8 and 9. You are the lead.

1. **If the person gave feedback on your own work,** that comes first. Find which rule, lesson or habit led to it. Write one lesson in
   `.claude/workflow/lessons/lead.md`, show the person that line, and log it: `team_log.py add --agent lead --by <person> …` with the mistake, then `improve`.
2. **How the areas and agents do:** `python .claude/workflow/scripts/areas.py list`: what each area learned here, its corrections per job, and suggestions for a new area or one to merge or split. Then `team_log.py report --days <days, usually 14>` beside it.
3. **Where the time goes:** `times <days>d` in the AI Console. Unity closed → read the last `Logs/AIConsole/time-report.md`, and say how old it is.
   For the reason behind a number, search the newest files in `Logs/AIConsole/trace/`. `not-known` there, or a question they can't answer: write it in
   `Logs/AIConsole/trace/missing-data.txt` and in `.claude/workflow/to-share.md`, so the recorder in Utility Tools is extended. Never fill the gap with a guess.
4. **Read both together.** A slow job may be a slow agent, a slow test or a slow Unity; the numbers say which. With few jobs, say that it is too early instead of
   drawing conclusions.
5. **Act** on every IMPROVE and REPLACE line, as section 9 says. A rule that was ignored becomes a check (`areas.py check`), not a second rule. Corrections per job that don't come down → that folder's rules are rewritten, shorter.
6. **Tell the person,** short:
   - which area gets better and which does not; who does well; who does not, and what you changed;
   - the 1 to 3 biggest uses of time, each with what would make it shorter;
   - what needs their yes, and what you would like them to judge about **your** work.

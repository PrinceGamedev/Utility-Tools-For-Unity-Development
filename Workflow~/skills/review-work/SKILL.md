---
name: review-work
description: Get an unbiased check of work by an agent that did not make it and is not told how it was made - finished work or work in progress. Use when the user says "review this", "is this good", "check the quality", or before a big job is called done.
argument-hint: "[what to review; empty = the uncommitted changes]"
---

# Review work

Follow `.claude/workflow/teams/quality/outside-reviewer/rules.md`. You are the lead; the review is done by a **new** `team-outside-reviewer`.

1. **Find what to review:** what the person named, or the uncommitted changes (`git status`, `git diff`). Other people's changes may be in
   there too. Name the files that belong to this job.
2. **Find the goal** in the person's own words, and the design or done-check. No goal known → ask for it in one question. A review without a goal
   is only opinions.
3. **Send only this**, and nothing else:

   ```
   Review: <first piece | finished work>
   Goal, in the person's words: …
   Must match: <design file, spec, or "none">
   Done-check: …
   Look at: <files or diff range, captures, how to run it>
   Rules that apply: <files under .claude/workflow/, and project.md>
   Not built yet: …
   ```

   Read it once more before sending: remove how it was built, who built it, your doubts, and any praise.
4. **Check every finding yourself** against the real thing. Drop the wrong ones and say why.
5. **Tell the person:** the verdict, the confirmed problems (worst first), taste points as options, and what could not be checked.
6. **Rate** the reviewer (`team.md`, section 8): confirmed findings, false ones, and problems it missed that you or the person found.
7. **Fix only if they asked for fixes**, or if this review is a step of a job you are doing. Then at most 2 rounds.

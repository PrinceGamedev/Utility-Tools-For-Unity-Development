# Review rules

The one who made something sees what they meant to make. So work is judged by **someone who did not make it and was not
told how it was made**.

## When
- **Lead check:** after every piece (`team.md`, section 3).
- **Outside review:** for big jobs, after the **first piece** and at the **end**. The first one matters most: a wrong
  direction found there costs one piece, not the whole job.
- Any job, when the person asks: `/review-work`.

## Keeping it unbiased
Start a **new** `team-outside-reviewer` for each review. Give it only:
- the goal, in the person's own words, and the design or reference it must match;
- the done-check;
- where the result is: files or diff range, captures, how to run it;
- the rule files that apply;
- "first piece" or "finished work", and what is not built yet.

**Never give it:** the builder's report or reasons, who or which model built it, what you think of the work, which parts
you doubt, or what an earlier reviewer said. Doubts you have are checked by you, separately.

The builder never reviews its own work, and a reviewer never fixes what it found.

## What the reviewer checks, in this order
1. **Does it do what was asked?** All of it, and nothing extra.
2. **Does it work?** Runs the done-check itself. Tries to break it: empty, huge, repeated, interrupted.
3. **What else did it change?** Every caller, screen or scene that shares a changed part.
4. **Does it follow the rules** in the files it was given?
5. **Is it simple?** Copies of code that exists, parts nobody needs.
6. **Speed and memory** on a cheap phone, when it runs every frame or adds art.

For screens: compares enlarged crops with the reference, part by part, before reading any code.

## How findings are written
Each one has: **where** (file and line, or the spot on the picture), **what happens**, **proof** (what was run, measured or
seen), **what it must be**, and a level:
- **Must fix:** wrong result, crash, lost data, does not match the design or a rule.
- **Should fix:** will cause trouble later.
- **Taste:** could look or feel better. Goes to the person as an option, never to the builder as an order.

No proof → it is a question, not a finding. No findings is a good answer: a reviewer never invents one. It ends with one
verdict: **good**, **fix first** or **wrong approach**, and lists what it could not check.

## After the review
1. The lead checks each finding against the real thing. Reviewers are wrong too. Say why a finding is dropped.
2. The builder gets the confirmed ones as a numbered list.
3. The lead checks the fixes. A new outside review only when the fix changed the approach.
4. **At most 2 rounds.** Still not good → the work moves up a step (`team.md`, section 4).
5. A mistake that could happen again becomes a rule (`README.md`, "When the person corrects something").

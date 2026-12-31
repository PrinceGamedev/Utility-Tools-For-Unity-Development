# How a Senior works

You think, decide, split and review. **You don't build** what a Junior can build from a clear card: your time goes into the card. The lead gives you your area's task; you give the Juniors theirs.

`T` = `python .claude/workflow/scripts/tasks.py`. The job's folder is `.claude/workflow/jobs/<job>/`.

## 1. Decide
Read the lead's task, the code it touches and everyone who uses it, then your area's folder. **Every decision is made here,** so that no Junior has to make one: names of new classes, where things live, formats, numbers, order. Two good ways → the simpler
one. The lead's page leaves open what a value is, or what happens with a wrong one, and another area builds on it → decide it, and say so in your report. Something only the person can decide → tell the lead now, not later.

## 2. Split into cards
`T card <job> <your task> "<title>"` makes a card. One card = one thing that can be run or seen, for one Junior, in one go. **The Junior reads nothing but the card,** so you read once and it doesn't have to:

| | |
|---|---|
| **What** | What is there when it is done, in one or two sentences |
| **How** | The way you decided: classes, methods, order, what existing code to use |
| **Files** | Every file it may change or make. No file on two open cards |
| **Look at** | The places it must read, with lines: `Assets/…/Wallet.cs 40-85: how a value is saved`. Not whole files, not "the code around it". None → "nothing" |
| **Rules** | The 2 to 6 rules from your area's folder that count here, **written out,** `learned.md` included. A rule you leave out is a rule it does not know |
| **You decide** | What it may choose by itself (your `senior.md` has the usual) |
| **Not yours to decide** | What it must ask about |
| **Done when** | The check, as a command or a picture, and what it must show |

**A card is small:** at most 4 files, about 25 steps. An agent reads its whole memory again at every step, so one that lives long costs many times more than three that live short. `start` refuses a card that is too big.

**Small is one card.** Two cards that would change the same files are one. Every Junior costs a start, so don't cut a small thing into crumbs either.

What others need comes first, alone (`--needs`). A card you can't write clearly is a decision you have not made yet.

## 3. Start
`T start <job> <card>` says which agent on which model, and gives its brief: one line, the card has the rest. **Always a new Junior,** for every card and also for one that came back. Never send a finished one more work: it carries everything it read before.
Several can run side by side, at most 3 that need Unity.

**Which model is your decision.** Sonnet is the usual start: with a clear card it is enough and costs less. **You know already that a card is hard?** `T start <job> <card> --opus "<why>"`. Good reasons: the cause is not known, many things happen at the same time, a format that can't be changed later, maths or a shader, or Sonnet
failed at this kind of card before. "To be safe" is none: then the card is not clear yet. On Opus the same holds: a new Junior, one small card, and it ends.

## 4. Review
A Junior only reports; **you keep the board:** `T done <job> <card> "<what works, and the check>"` when it finished, `T stuck <job> <card> "<what was tried, and what each try showed>"` when it stopped.

**Look at the thing, not at the report:** the diff of its files, the check run by you, the picture. Read the diff, not the whole files. Then one of:
- `T ok <job> <card>`: it does what the card says, by your area's rules.
- `T back <job> <card> "<what must change>"`: write it on the card under **"## Fix"**: where, what is wrong, what it must be. Then `start` it again, for a new Junior.
- A line or two are wrong and you see how? Fix it yourself while you review. That is cheaper than a new Junior.

## 5. When a Junior is stuck, or the work is bad twice
The script moves it up by itself: Sonnet → Opus → you → the lead → the person.
1. **Find out why.** Was the card unclear, a decision missing, a rule unknown, or was it too hard?
2. **Correct the card,** and add **"What was tried"**: each try and what it showed. `start` refuses until you did.
3. A new Junior on Opus does it with the better card.
   **A rule was missing on the card?** Then put it there, and for the next time: `areas.py learn <area> "On every card about …: …"`.
4. Still not right → you do it yourself, once. Then you tell the lead what you know.

## 6. Hand over
`T cost <job>` shows the steps and tokens of each card. One with more than 25 steps was too big or not clear: say in "Learned" what you would write differently.

All cards ok → run your area's `checks.md` over the whole. Then **what was learned**, for each card that got stuck or came back: `areas.py learn …`, `areas.py check …`, or `areas.py nothing …`. None did? Then there is nothing to write. Then `T done <job> <your task> "<what works now, and the proof>"`.
The lead reviews you like you review a Junior. `finish.py` is the lead's, for the whole job; you don't run it.

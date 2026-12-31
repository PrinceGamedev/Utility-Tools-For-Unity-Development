"""
tasks.py - the board of one job: who does what, what is done and what is not.

  python .claude/workflow/scripts/tasks.py <command> JOB ...

THE LEAD (the main session: talks with the person, owns the goal)
  new JOB "goal"                          makes the job. Discuss the plan with the person, then fill job.md
  task JOB AREA "title" [--needs ID,ID]   one area's part of it, for that area's Senior. Fill its page
  show [JOB]                              what is done, what runs, what waits and for what, what can start now
  close JOB "what the person said"        when every part is done and the person has seen it
THE SENIOR of an area
  card JOB TASK "title" [--needs ID,ID]   one piece for one Junior. Fill its page
BOTH
  start JOB ID                            says which agent, on which model, with which brief. Refuses what is not clear or not free yet
  start JOB CARD --opus "why"             the Senior decides that this card's Junior starts on Opus
  stuck JOB ID "what was tried, and what each try showed"       a Junior or Senior stopped: the work moves up one step
  done JOB ID "what works now, and the proof"                   built, waits for its review
  ok JOB ID                               reviewed and good. A card by the Senior, an area's part by the lead (and a card the Senior built itself)
  back JOB ID "what must change"          reviewed and not good. The second time it moves up one step
  cost JOB                                steps and tokens of every card and every Senior, from this computer's own records

ID: an area's part is called after the area (data, ui-2), its cards data.1, data.2.
STEPS UP: a Junior on Sonnet → a Junior on Opus → the Senior → the lead → the person. The script counts, nobody has to remember.
EVERY CARD GETS A NEW JUNIOR, also one that came back: an agent reads its whole memory again at each step, so long lives are what costs.
All of it is kept in .claude/workflow/jobs/JOB/: job.md, one page for each part and card, and board.json (written only by this script).
"""
import argparse
import datetime
import json
import os
import pathlib
import re
import sys
import time

sys.dont_write_bytecode = True
import areas  # noqa: E402

JOBS = areas.WORKFLOW / "jobs"
STEPS = (("jr", "sonnet"), ("jr", "opus"), ("sr", "opus"), ("lead", ""), ("person", ""))
SENIOR = 2      # an area's part starts here
BACKS = 2       # reviews that failed before the work moves up
UNITY = 3
MOST_FILES, MOST_TEXT, MOST_CARDS, MOST_STEPS = 4, 9000, 8, 25  # one card: files, letters · one part: cards · one card: steps
CARD = ("What", "How", "Files", "Look at", "Rules", "You decide", "Not yours to decide", "Done when")
PART = ("What", "Not included", "Gets and gives", "Done when")
PLAN = ("Goal", "Agreed with the person", "Not included")
HINTS = {"What": "(what is there when it is done, in one or two sentences)", "How": "(the way it is decided: classes, methods, order, what existing code to use)", "Files": "- (every file it may change or make)",
         "You decide": "(what the Junior may choose by itself)", "Not yours to decide": "(what it must ask about)", "Look at": "(the places it must read, with lines, and what is there. None: nothing)", "Rules": "(the 2 to 6 rules that count here, written out: the Junior reads nothing else)", "Done when": "(the check, as a command or a picture, and what it must show)",
         "Not included": "(what is left out, so that nobody builds it)", "Gets and gives": "(what it needs from other areas, and what they need from it: names, kinds of values, moments, and what happens with a wrong value)", "Goal": "(what the player gets)",
         "Agreed with the person": "(what was discussed and decided, in their words where it matters)"}


def stop(text):
    sys.exit("ERROR: " + text)


def now():
    return datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")


class Job:
    """One job. Seniors work side by side, so every change is made alone, on what is on the disk now."""
    def __init__(self, name, new=False):
        if not re.fullmatch(r"[a-z0-9][a-z0-9-]{1,40}", name):
            stop("a job's name has small letters, numbers and -")
        self.name, self.folder = name, JOBS / name
        self.file, self.lock = self.folder / "board.json", self.folder / "board.lock"
        if not new and not self.file.exists():
            stop(f"no job {name}. There are: {', '.join(sorted(p.parent.name for p in JOBS.glob('*/board.json'))) or 'none'}")

    def __enter__(self):
        self.folder.mkdir(parents=True, exist_ok=True)
        for _ in range(100):
            try:
                os.close(os.open(self.lock, os.O_CREAT | os.O_EXCL))
                break
            except (FileExistsError, PermissionError):
                try:
                    if time.time() - self.lock.stat().st_mtime > 20:  # its owner died
                        self.lock.unlink()
                except OSError:
                    pass  # just given back
                time.sleep(.1)
        else:
            stop("the board is busy. Try again")
        self.data = areas.read(self.file, {"goal": "", "made": now(), "closed": "", "sessions": [], "tasks": {}})
        if areas.session() and areas.session() not in self.data["sessions"]:
            self.data["sessions"].append(areas.session())
        return self

    def __exit__(self, kind, *_):
        if kind is None:
            part = self.file.with_suffix(".tmp")
            part.write_text(json.dumps(self.data, indent=1, ensure_ascii=False) + "\n", encoding="utf-8", newline="\n")
            os.replace(part, self.file)
        for _ in range(20):
            try:
                self.lock.unlink(missing_ok=True)
                break
            except PermissionError:  # somebody looks at it
                time.sleep(.05)

    @property
    def tasks(self):
        return self.data["tasks"]

    def get(self, name):
        if name not in self.tasks:
            stop(f"no {name} in {self.name}. There are: {', '.join(self.tasks) or 'none'}")
        return self.tasks[name]

    def page(self, name):
        return self.folder / f"{name}.md"

    def cards(self, name):
        return {k: v for k, v in self.tasks.items() if v.get("of") == name}


def write_page(path, title, sections, top=""):
    if not path.exists():
        path.write_text(f"# {title}\n{top}\n" + "\n".join(f"## {s}\n{HINTS[s]}\n" for s in sections), encoding="utf-8", newline="\n")


def sections(path):
    text = path.read_text(encoding="utf-8") if path.exists() else ""
    return {p.split("\n", 1)[0].strip(): p.split("\n", 1)[1].strip() if "\n" in p else "" for p in re.split(r"(?m)^## ", text)[1:]}


def missing(path, needed):
    have = sections(path)
    return [s for s in needed if not have.get(s) or have[s] == HINTS[s] or re.fullmatch(r"-?\s*\([^)]*\)", have[s])]


def files_of(path):
    return {areas.relative(f).lower() for f in re.findall(r"(?m)^\s*[-*]\s+`?([^\s`]+)", sections(path).get("Files", ""))}


def shown(path):
    return path.relative_to(areas.ROOT).as_posix()


def who(task):
    kind, model = STEPS[task["step"]]
    return {"jr": f"Junior on {model.capitalize()}", "sr": f"Senior on {model.capitalize()}", "lead": "the lead", "person": "the person"}[kind]


def agent(task):
    return f"team-{task['area']}-{STEPS[task['step']][0]}"


def rate(task, moved_up=False, note=""):
    """Every run gets its rating from what happened, so nobody has to fill it in."""
    kind, model = STEPS[task["step"]]
    if kind not in ("jr", "sr"):
        return
    import team_log
    rows, _ = team_log.read()
    team_log.write({"type": "job", "agent": agent(task), "version": team_log.version_of(rows, agent(task)), "model": model, "area": task["area"], "task": task["title"], "by": "lead" if "of" not in task else f"team-{task['area']}-sr" if kind == "jr" else "lead",
                    "sent_back": task["back"], "moved_up": moved_up, "small": 0, "big": [], "seconds": 0, "tokens": 0, "note": note[:200]})


def up(job, name, task, what, started=True):
    """One step up, with what was tried."""
    if started:
        rate(task, True, what)
    task["tries"].append({"t": now(), "who": who(task), "what": what})
    task["step"] = min(task["step"] + 1, len(STEPS) - 1)
    task["back"], task["state"] = 0, "open"
    kind = STEPS[task["step"]][0]
    if kind == "jr":
        return (f"{name} moves up to {who(task)}. First the Senior: find out why, correct {shown(job.page(name))}, and add \"## What was tried\". Then `start` again.")
    if kind == "sr":
        return f"{name} moves up to the Senior: do it yourself, once, with everything that was tried. `start` it, so the board knows."
    if kind == "lead":
        return f"{name} moves up to the lead. Tell the lead what is known and what is ruled out."
    return f"{name} moves up to the person: say what is known, what was tried, and ask one clear question."


def free(job, name, task):
    """Why it can't start yet, or None."""
    wait = [n for n in task["needs"] if job.tasks.get(n, {}).get("state") != "ok"]
    if wait:
        return f"waits for {', '.join(wait)}"
    if "of" in task and STEPS[task["step"]][0] in ("jr", "sr"):
        mine = files_of(job.page(name))
        for other, t in job.tasks.items():
            both = mine & files_of(job.page(other)) if other != name and "of" in t and t["state"] in ("runs", "review") else set()
            if both:
                return f"{other} works on the same file: {', '.join(sorted(both)[:3])}"
    return None


# ---------------------------------------------------------------- commands
def cmd_new(a):
    if (JOBS / a.job / "board.json").exists():
        stop(f"{a.job} is there already. `show {a.job}`")
    with Job(a.job, new=True) as job:
        job.data["goal"] = a.text
        write_page(job.folder / "job.md", a.text, PLAN, "\nThe lead's page. Nothing starts before the plan was discussed with the person.\n")
    print(f"made {shown(job.folder)}/\n1. Discuss the plan with the person. 2. Fill job.md with what was agreed.\n"
          f"3. One `task {a.job} <area> \"<title>\"` for each area it touches: {', '.join(n for n in areas.names() if n != 'outside-reviewer')}")
    return 0


def cmd_task(a):
    if a.area not in areas.names() or a.area == "outside-reviewer":
        stop(f"no area {a.area}. There are: {', '.join(areas.names())}. A new one: areas.py new")
    with Job(a.job) as job:
        name, n = a.area, 1
        while name in job.tasks:
            n += 1
            name = f"{a.area}-{n}"
        needs = [job.get(x) and x for x in a.needs]
        job.tasks[name] = {"title": a.title, "area": a.area, "needs": needs, "state": "open", "step": SENIOR, "back": 0, "tries": []}
        write_page(job.page(name), f"{a.title}", PART, f"\nFor the Senior of {a.area}. Part of the job \"{job.data['goal']}\": read job.md too.\n")
    print(f"{name}: fill {shown(job.page(name))}, then `start {a.job} {name}`")
    return 0


def cmd_card(a):
    with Job(a.job) as job:
        part = job.get(a.task)
        if "of" in part:
            stop(f"{a.task} is a card itself. Cards belong to an area's part")
        name = f"{a.task}.{1 + max([int(k.rsplit('.', 1)[1]) for k in job.cards(a.task)], default=0)}"
        if len(job.cards(a.task)) >= MOST_CARDS:
            stop(f"{a.task} has {MOST_CARDS} cards already, too much for one Senior's memory. Ask the lead for a second part of {part['area']} for the rest")
        needs = [job.get(x) and x for x in a.needs]
        job.tasks[name] = {"title": a.title, "of": a.task, "area": part["area"], "needs": needs, "state": "open", "step": 0, "back": 0, "tries": []}
        write_page(job.page(name), a.title, CARD, f"\nA card for one Junior of {part['area']}.\n")
    print(f"{name}: fill {shown(job.page(name))}, then `start {a.job} {name}`")
    return 0


def cmd_start(a):
    with Job(a.job) as job:
        task, page = job.get(a.id), job.page(a.id)
        if task["state"] in ("ok", "review", "runs"):
            stop(f"{a.id} is not open: {task['state']}")
        plan = missing(job.folder / "job.md", PLAN)
        if plan:
            stop(f"{shown(job.folder / 'job.md')} has no {', '.join(plan)}. First discuss the plan with the person")
        empty = missing(page, CARD if "of" in task else PART)
        if empty:
            stop(f"{shown(page)} is not clear yet. Missing: {', '.join(empty)}")
        if task["tries"] and "of" in task and STEPS[task["step"]][0] == "jr":
            when = datetime.datetime.fromisoformat(task["tries"][-1]["t"].replace("Z", "+00:00")).timestamp()
            if page.stat().st_mtime < when or not sections(page).get("What was tried"):
                stop(f"{a.id} got stuck, and its card is still the same. The Senior corrects {shown(page)} first, and adds \"## What was tried\"")
        if task["back"] and "of" in task:
            when = datetime.datetime.fromisoformat(task["came_back"].replace("Z", "+00:00")).timestamp()
            if page.stat().st_mtime < when or not sections(page).get("Fix"):
                stop(f"{a.id} came back, and a new Junior knows only the card. Write what must change into {shown(page)} under \"## Fix\" first")
        if "of" in task and STEPS[task["step"]][0] == "jr":
            many, long = len(files_of(page)), len(page.read_text(encoding="utf-8"))
            if many > MOST_FILES or long > MOST_TEXT:
                stop(f"{a.id} is too big for one card: {f'{many} files, at most {MOST_FILES}' if many > MOST_FILES else f'{long} letters, at most {MOST_TEXT}'}. Split it")
        why = free(job, a.id, task)
        if why:
            stop(f"{a.id} can't start: {why}")
        if a.opus is not None:
            if "of" not in task or STEPS[task["step"]][0] != "jr":
                stop("--opus is for a Junior's card. A Senior is on Opus already")
            if len(a.opus.split()) < 3:
                stop("say in a few words why this card needs Opus")
            task["step"], task["opus"] = 1, " ".join(a.opus.split())
        task["state"] = "runs"
        kind, model = STEPS[task["step"]]
        if kind in ("lead", "person"):
            print(f"{a.id} is with {who(task)} now. What was tried: " + " | ".join(t["what"] for t in task["tries"]))
            return 0
        if kind == "sr" and "of" in task:
            print(f"{a.id}: the Senior does it itself now. What was tried: " + " | ".join(t["what"] for t in task["tries"]) + f"\nThen `done {a.job} {a.id} \"…\"`")
            return 0
        running = sum(t["state"] == "runs" and "of" in t for t in job.tasks.values())
        brief = (f"Your card is {shown(page)}. It is all you need." if "of" in task else
                 f"Your part of the job \"{a.job}\" is {shown(page)}, and the whole plan is {shown(job.folder / 'job.md')}. Work as .claude/workflow/teams/seniors.md says; your part is called {a.id}.")
        print(f"start {'a NEW agent' if 'of' in task else 'the agent'} {agent(task)}, model {model}, with this brief:\n  {brief}\n"
              f"When it reports: `done {a.job} {a.id} \"…\"`, or `stuck {a.job} {a.id} \"…\"` when it stopped." + (f"\n{running} cards run now: at most {UNITY} of them may need Unity." if running > UNITY else ""))
    return 0


def cmd_stuck(a):
    if len(a.text.split()) < 5:
        stop("say what was tried and what each try showed: the next one builds on it")
    with Job(a.job) as job:
        task = job.get(a.id)
        if task["state"] != "runs":
            stop(f"{a.id} does not run: {task['state']}")
        print(up(job, a.id, task, a.text))
    return 0


def cmd_done(a):
    if len(a.text.split()) < 4:
        stop("say what works now, and the proof: which check, and what it showed")
    with Job(a.job) as job:
        task = job.get(a.id)
        if task["state"] != "runs":
            stop(f"{a.id} does not run: {task['state']}. `start` it first")
        if "of" not in task:
            cards = job.cards(a.id)
            left = [k for k, v in cards.items() if v["state"] != "ok"]
            if left:
                stop(f"not all cards of {a.id} are ok: {', '.join(left)}")
            taught = not_learned(cards, task["area"])
            if taught:
                stop(f"{', '.join(taught)} got stuck or came back twice, and nothing was written down for next time. `areas.py learn {task['area']} …`, `areas.py check {task['area']} …`, or `areas.py nothing \"<why>\"`")
        task["state"], task["proof"] = "review", a.text
        print(f"{a.id} waits for its review by {'the Senior' if STEPS[task['step']][0] == 'jr' else 'the lead'}: look at the thing itself, then `ok` or `back`")
    return 0


def not_learned(cards, area):
    tries = {k: max(t["t"] for t in v["tries"]) for k, v in cards.items() if v["tries"]}
    told = max([r["t"] for r in areas.rows() if r.get("type") == "nothing" or r.get("type") in ("rule", "check") and r.get("area") == area], default="")
    return [k for k, t in tries.items() if t > told]


def cmd_ok(a):
    with Job(a.job) as job:
        task = job.get(a.id)
        if task["state"] != "review":
            stop(f"{a.id} is not waiting for a review: {task['state']}")
        rate(task)
        task["state"] = "ok"
        can = [k for k, v in job.tasks.items() if v["state"] == "open" and a.id in v["needs"] and not free(job, k, v)]
        parts = [v for v in job.tasks.values() if "of" not in v]
        print(f"{a.id} is ok." + (f" Can start now: {', '.join(can)}" if can else "") + (f"\nEvery part of the job is ok. The lead: check the whole against job.md, show the person, then `close {a.job}`" if all(v["state"] == "ok" for v in parts) else ""))
    return 0


def cmd_back(a):
    if len(a.text.split()) < 4:
        stop("say where, what is wrong, and what it must be")
    with Job(a.job) as job:
        task = job.get(a.id)
        if task["state"] != "review":
            stop(f"{a.id} is not waiting for a review: {task['state']}")
        task["back"] += 1
        if task["back"] >= BACKS:
            print(up(job, a.id, task, "came back twice: " + a.text))
        elif "of" in task and STEPS[task["step"]][0] == "jr":
            rate(task, note=a.text)
            task["state"], task["came_back"] = "open", now()
            print(f"{a.id} came back once. Write this into {shown(job.page(a.id))} under \"## Fix\", then `start` it for a new Junior ({who(task)}): {a.text}")
        else:
            task["state"] = "runs"
            print(f"{a.id} goes back to {who(task)}, once. Send it this: {a.text}")
    return 0


def cmd_close(a):
    with Job(a.job) as job:
        left = [k for k, v in job.tasks.items() if v["state"] != "ok"]
        if left or not job.tasks:
            stop(f"not done yet: {', '.join(left) or 'it has no parts'}")
        job.data["closed"] = now()
        job.data["said"] = a.text
    print(f"{a.job} is closed")
    return 0


def runs_of(job):
    """[(card or part, agent, model, steps, biggest memory, new, written)] of every agent that worked on this job."""
    import glob
    import job_time
    out = []
    for session in job.data.get("sessions", []):
        for file in sorted(glob.glob(os.path.join(os.path.dirname(job_time.RECORDS), "*", f"{session}*", "subagents", "agent-*.jsonl"))):
            text = open(file, encoding="utf-8", errors="replace").read()
            found = re.search(rf"jobs/{re.escape(job.name)}/([a-z][\w-]*(?:\.\d+)?)\.md", text[:60000].replace("\\\\", "/"))
            meta = pathlib.Path(file[:-6] + ".meta.json")
            if not found or found[1] not in job.tasks:
                continue
            r = job_time.read(file)
            total = lambda *keys: sum(u.get(k) or 0 for u in r["usage"].values() for k in keys)
            # The model of its own answers: its first lines can also name the one that started it.
            model = next((m[1] for line in text.splitlines() if '"assistant"' in line and '"usage"' in line for m in [re.search(r"claude-(\w+)", str((json.loads(line).get("message") or {}).get("model")))] if m), None)
            out.append((found[1], areas.read(meta, {}).get("agentType", "?"), model or "?", len(r["usage"]), r["peak"], total("cache_creation_input_tokens", "input_tokens"), total("output_tokens")))
    return out


def cmd_cost(a):
    job = Job(a.job)
    job.data = areas.read(job.file, {})
    found = runs_of(job)
    if not found:
        print("no records of its agents on this computer")
        return 0
    k = lambda n: f"{n / 1000:.0f}k"
    print(f"{'card':<12}{'model':<9}{'steps':>6}{'memory':>9}{'read':>8}{'written':>9}")
    for name, _, model, steps, peak, new, written in found:
        print(f"{name:<12}{model:<9}{steps:>6}{k(peak):>9}{k(new):>8}{k(written):>9}" + ("   too big, or not clear?" if "." in name and steps > MOST_STEPS else ""))
    print("memory = the most it carried, and read again at every step. read = what was new to it")
    return 0


WORDS = {"open": "waits", "runs": "RUNS", "review": "TO REVIEW", "ok": "ok"}


def board(job):
    out = [f"{job.name}: {job.data['goal']}" + ("  [closed]" if job.data["closed"] else "")]
    in_order = [x for part, t in job.tasks.items() if "of" not in t for x in (part, *job.cards(part))]  # each part with its cards below it
    for name, t in ((n, job.tasks[n]) for n in in_order):
        why = free(job, name, t) if t["state"] == "open" else None
        state = "can start" if t["state"] == "open" and not why else WORDS[t["state"]]
        if t["state"] == "open" and "of" in t and job.tasks[t["of"]]["state"] == "open":
            state = "waits"
        out.append(f"{'    ' if 'of' in t else '  '}{'[x]' if t['state'] == 'ok' else '[ ]'} {name}  {t['title']}: {state}" + (f", {why}" if why else "") + ("" if t["state"] == "ok" else f"  ({who(t)}{', chosen: ' + t['opus'] if t.get('opus') and t['step'] == 1 else ''}{', tried before: ' + str(len(t['tries'])) if t['tries'] else ''})"))
    count = lambda some: f"{sum(t['state'] == 'ok' for t in some)} of {len(some)}"
    parts, cards = ([t for t in job.tasks.values() if ("of" in t) == is_card] for is_card in (False, True))
    out.append(f"  areas done: {count(parts)}" + (f" · cards done: {count(cards)}" if cards else ""))
    return "\n".join(out)


def every():
    """All jobs, read only."""
    for file in sorted(JOBS.glob("*/board.json")):
        job = Job(file.parent.name)
        job.data = areas.read(file, {})
        yield job


def cmd_show(a):
    jobs = [j for j in every() if (j.name == a.job if a.job else not j.data["closed"])]
    if a.job and not jobs:
        stop(f"no job {a.job}")
    print("\n\n".join(map(board, jobs)) or "no open job")
    return 0


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    sys.stderr.reconfigure(encoding="utf-8")
    if len(sys.argv) < 2:
        print(__doc__)
        return 0
    p = argparse.ArgumentParser(usage=__doc__)
    sub = p.add_subparsers(dest="command", required=True)
    several = lambda text: [x.strip() for x in text.split(",") if x.strip()]
    for name, extra in {"new": ("text",), "task": ("area", "title"), "card": ("task", "title"), "start": ("id",), "stuck": ("id", "text"), "done": ("id", "text"), "ok": ("id",), "back": ("id", "text"), "cost": (), "close": ("text",), "show": ()}.items():
        c = sub.add_parser(name)
        c.add_argument("job", nargs="?" if name == "show" else None)
        for e in extra:
            c.add_argument(e)
        if name in ("task", "card"):
            c.add_argument("--needs", type=several, default=[])
        if name == "start":
            c.add_argument("--opus", metavar="WHY")
    a = p.parse_args()
    return globals()["cmd_" + a.command](a)


if __name__ == "__main__":
    sys.exit(main())

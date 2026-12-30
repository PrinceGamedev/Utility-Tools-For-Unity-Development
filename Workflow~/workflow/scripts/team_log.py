"""
team_log.py - rate finished work, and see how each agent does over time.

  python .claude/workflow/scripts/team_log.py <command> ...

  add      after every piece or task, by whoever checked it
           --agent NAME --model MODEL --by CHECKER --area ui|motion|code|art|testing|review|planning --task "short name"
           [--sent-back N] [--moved-up] [--small N] [--seconds N] [--tokens N] [--note "..."]
           [--big KIND:CAUSE:"what happened"]   once per big mistake
  improve  after an agent's lessons were changed        --agent NAME --by WHO --note "what was added"
  replace  keep the old agent file, start a new version --agent NAME --by WHO --note "why"
  report   [--days N] [--agent NAME]

KIND   wrong-direction, broke-other, out-of-scope, false-claim, loop, missed-rule, guessed,
       missed-problem and false-finding (reviewers), bad-brief and late-check (the lead)
CAUSE  brief   the brief was wrong or incomplete: counts against the lead, who wrote it, not the agent
       rule    no rule covered it
       ignored a rule covered it and was not followed
       model   the work was too hard for this model

The score is worked out from these facts, never typed in: 5, minus 1 for each time sent back (at most 2), minus 1 when the work
moved up a step (neither counts when the brief was bad), minus 2 for each big mistake of the agent's own, minus 1 when there were 3 or more small ones. Lowest 1.
"""
import argparse
import datetime
import json
import pathlib
import shutil
import sys

WORKFLOW = pathlib.Path(__file__).resolve().parents[1]
LOG = WORKFLOW / "team-log.jsonl"
LEAD = "lead"
KINDS = ("wrong-direction", "broke-other", "out-of-scope", "false-claim", "loop", "missed-rule", "guessed",
         "missed-problem", "false-finding", "bad-brief", "late-check")
CAUSES = ("brief", "rule", "ignored", "model")
AREAS = ("ui", "motion", "code", "art", "testing", "review", "planning")
RECENT = 10       # how many of the last jobs decide the verdict
ENOUGH = 5        # fewer jobs than this say nothing yet
TOO_MANY_BIG = 3  # big mistakes in the recent jobs


def read():
    rows, broken = [], 0
    if LOG.exists():
        for line in LOG.read_text(encoding="utf-8").splitlines():
            if not line.strip():
                continue
            try:
                rows.append(json.loads(line))
            except ValueError:
                broken += 1  # merge markers, for example
    # A merge can mix the order of two people's lines.
    rows.sort(key=lambda r: r["t"])
    return rows, broken


def write(row):
    row = {"t": datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"), **row}
    with LOG.open("a", encoding="utf-8", newline="\n") as f:
        f.write(json.dumps(row, ensure_ascii=False) + "\n")


def version_of(rows, agent):
    return 1 + sum(r["type"] == "replace" and r["agent"] == agent for r in rows)


def from_brief(row):
    """The lead's mistakes in someone else's job."""
    return [b for b in row["big"] if b["cause"] == "brief" and row["agent"] != LEAD]


def own(row):
    return [b for b in row["big"] if b not in from_brief(row)]


def right_first_time(row):
    return not row["sent_back"] and not row["moved_up"] and not own(row)


def score(row):
    redone = 0 if from_brief(row) else min(2, row["sent_back"]) + row["moved_up"]
    lost = redone + 2 * len(own(row)) + (row["small"] >= 3)
    return max(1, 5 - lost)


def parse_big(text):
    parts = text.split(":", 2)
    if len(parts) != 3 or parts[0] not in KINDS or parts[1] not in CAUSES or not parts[2].strip():
        sys.exit(f"--big must be KIND:CAUSE:what happened\n  KIND  {', '.join(KINDS)}\n  CAUSE {', '.join(CAUSES)}")
    return {"kind": parts[0], "cause": parts[1], "what": parts[2].strip()}


def cmd_add(a):
    if a.agent == a.by:
        sys.exit("nobody rates their own work: --by is whoever checked it")
    rows, _ = read()
    row = {"type": "job", "agent": a.agent, "version": version_of(rows, a.agent), "model": a.model, "area": a.area, "task": a.task, "by": a.by,
           "sent_back": a.sent_back, "moved_up": a.moved_up, "small": a.small, "big": [parse_big(b) for b in a.big],
           "seconds": a.seconds, "tokens": a.tokens, "note": a.note}
    write(row)
    rows.append(row)
    print(f"{a.agent}: {score(row)}/5 for {a.task}\n  {verdict(rows, a.agent)}")
    if from_brief(row):
        print(f"{LEAD}:\n  {verdict(rows, LEAD)}")


def cmd_improve(a):
    write({"type": "improve", "agent": a.agent, "by": a.by, "note": a.note})
    print(f"noted: {a.agent} improved ({a.note})")


def cmd_replace(a):
    rows, _ = read()
    version = version_of(rows, a.agent)
    agent_file = WORKFLOW.parent / "agents" / f"{a.agent}.md"
    if not agent_file.exists():
        sys.exit(f"no agent file {agent_file}")
    kept = WORKFLOW / "retired" / f"{a.agent}-v{version}.md"
    kept.parent.mkdir(exist_ok=True)
    shutil.copyfile(agent_file, kept)
    lessons = WORKFLOW / "lessons" / f"{a.agent}.md"
    if lessons.exists():
        shutil.move(str(lessons), str(kept.with_name(f"{a.agent}-v{version}-lessons.md")))
    write({"type": "replace", "agent": a.agent, "by": a.by, "note": a.note})
    print(f"kept {kept.relative_to(WORKFLOW.parent).as_posix()}\n"
          f"Now write version {version + 1} in {agent_file.relative_to(WORKFLOW.parent).as_posix()} (team.md, section 9)")


def verdict(rows, agent):
    """What to do about the agent, from its last jobs with its present instructions."""
    start = max((i + 1 for i, r in enumerate(rows) if r["type"] == "replace" and r["agent"] == agent), default=0)
    recent = [(i, r) for i, r in enumerate(rows) if i >= start and r["type"] == "job" and r["agent"] == agent][-RECENT:]
    improved = [i for i, r in enumerate(rows) if i >= start and r["type"] == "improve" and r["agent"] == agent]
    big = [(i, b) for i, r in recent for b in own(r)]
    # New instructions don't help when the work is too hard for the model, so those don't count towards replacing.
    fixable = [i for i, b in big if b["cause"] != "model"]
    if agent != LEAD and len(fixable) >= TOO_MANY_BIG and improved and fixable[-1] > improved[0]:
        return f"REPLACE: {len(fixable)} big mistakes in the last {len(recent)} jobs, and improving it did not stop them"
    if agent == LEAD:
        big += [(i, b) for i, r in enumerate(rows) if r["type"] == "job" for b in from_brief(r)]
    since = [b for i, b in sorted(big, key=lambda x: x[0]) if not improved or i > improved[-1]]
    if since:
        return "IMPROVE NOW: " + "; ".join(f"{b['kind']} ({b['cause']}): {b['what']}" for b in since)
    if len(recent) < ENOUGH:
        return f"too early to judge ({len(recent)} of {ENOUGH} jobs)"
    mean = sum(score(r) for _, r in recent) / len(recent)
    first = sum(right_first_time(r) for _, r in recent) / len(recent)
    if mean < 3.5:
        return f"IMPROVE: average {mean:.1f}, usually sent back or moved up"
    if mean >= 4 and first >= 0.6 and not big:
        return f"GOOD: average {mean:.1f}, {first:.0%} right first time, reuse it"
    return f"ok: average {mean:.1f}, {first:.0%} right first time, keep watching"


def average(values):
    values = [v for v in values if v]
    return sum(values) / len(values) if values else None


def table(title, rows, key):
    print(f"\n## {title}\n\n| {title[3:].capitalize()} | Jobs | Score | Right first time | Big mistakes | Minutes per job | Tokens per job |\n|---|---|---|---|---|---|---|")
    groups = {}
    for r in rows:
        groups.setdefault(key(r), []).append(r)
    for name, jobs in sorted(groups.items()):
        first = sum(map(right_first_time, jobs))
        seconds, tokens = average(r["seconds"] for r in jobs), average(r["tokens"] for r in jobs)
        print(f"| {name} | {len(jobs)} | {sum(map(score, jobs)) / len(jobs):.1f} | {100 * first // len(jobs)}% | {sum(len(own(r)) for r in jobs)} | "
              f"{f'{seconds / 60:.1f}' if seconds else '-'} | {f'{tokens:,.0f}' if tokens else '-'} |")


def cmd_report(a):
    rows, broken = read()
    since = (datetime.datetime.now(datetime.timezone.utc) - datetime.timedelta(days=a.days)).strftime("%Y-%m-%dT%H:%M:%SZ") if a.days else ""
    period = [r for r in rows if r["type"] == "job" and r["t"] >= since]
    jobs = [r for r in period if a.agent in (None, r["agent"])]
    briefs = [(r, b) for r in period for b in from_brief(r)] if a.agent in (None, LEAD) else []
    print(f"# How the team works: {f'last {a.days} days' if a.days else 'everything recorded'}")
    if broken:
        print(f"\n{broken} damaged lines in {LOG.name} were left out.")
    if not jobs and not briefs:
        print("\nNo rated work yet.")
        return
    if jobs:
        table("By agent", jobs, lambda r: f"{r['agent']} v{r['version']} ({r['model']})")
        table("By area", jobs, lambda r: r["area"])
        table("By area and agent", jobs, lambda r: f"{r['area']}: {r['agent']} v{r['version']}")

    print("\n## What to do\n")
    for agent in sorted({r["agent"] for r in jobs} | ({LEAD} if briefs else set())):
        print(f"- **{agent}**: {verdict(rows, agent)}")
    mistakes = [(r, b) for r in jobs for b in own(r)] + briefs
    if mistakes:
        print("\n## Latest big mistakes, and the cause that was chosen\n")
        for r, b in sorted(mistakes, key=lambda m: m[0]["t"])[-10:]:
            print(f"- {r['t'][:10]} {r['agent']}, {r['task']}: {b['kind']}, cause {b['cause']}: {b['what']} (rated by {r['by']})")
    kinds = {}
    for r in jobs:
        for b in own(r):
            kinds.setdefault((b["kind"], b["cause"]), []).append(r["agent"])
    repeated = {k: v for k, v in kinds.items() if len(v) > 1}
    if repeated:
        print("\n## Mistakes made more than once\n")
        for (kind, cause), agents in sorted(repeated.items(), key=lambda k: -len(k[1])):
            print(f"- {kind} ({cause}), {len(agents)} times: {', '.join(sorted(set(agents)))}")


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        return
    sys.stdout.reconfigure(encoding="utf-8")
    p = argparse.ArgumentParser(usage=__doc__)
    sub = p.add_subparsers(dest="command", required=True)
    add = sub.add_parser("add")
    for name in ("--agent", "--model", "--by", "--task"):
        add.add_argument(name, required=True)
    add.add_argument("--area", required=True, choices=AREAS)
    add.add_argument("--note", default="")
    for name in ("--sent-back", "--small", "--seconds", "--tokens"):
        add.add_argument(name, type=int, default=0)
    add.add_argument("--moved-up", action="store_true")
    add.add_argument("--big", action="append", default=[])
    for command in ("improve", "replace"):
        c = sub.add_parser(command)
        for name in ("--agent", "--by", "--note"):
            c.add_argument(name, required=True)
    report = sub.add_parser("report")
    report.add_argument("--days", type=int, default=0)
    report.add_argument("--agent")
    a = p.parse_args()
    {"add": cmd_add, "improve": cmd_improve, "replace": cmd_replace, "report": cmd_report}[a.command](a)


if __name__ == "__main__":
    main()

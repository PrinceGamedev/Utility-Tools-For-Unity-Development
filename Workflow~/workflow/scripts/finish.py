"""
finish.py - the last step of every job. Says FINISHED, or what is still open.

  python .claude/workflow/scripts/finish.py [--session ID]
  python .claude/workflow/scripts/finish.py --others      only the skills and agents in .claude/ that are not from Utility Tools

It looks at this session: commands that still run, Unity left in Play Mode or reserved, agents nobody rated, and motion that was made
without a look into the library, other skills than those of Utility Tools (also-allowed.txt: one name in a line may stay), motion the person asked for and never got to pick on a page, a page the written rules were not checked on, marks without an answer, and
corrections from which nothing was learned (areas.py). Then it says what repeated (repeats.py). Each open point says what to do about it. A point that is meant to stay open: say so, and why, to the
person. It changes nothing and stops nothing.
"""
import collections
import datetime
import glob
import json
import os
import pathlib
import re
import subprocess
import sys

sys.dont_write_bytecode = True  # no __pycache__ in the game's repository
import areas  # noqa: E402
import job_time  # noqa: E402
import marks  # noqa: E402
import repeats  # noqa: E402
import unity as console  # noqa: E402

ROOT = pathlib.Path(job_time.ROOT)
OLD = 5  # minutes: a younger command is probably still wanted
SHELLS = r"(bash|sh|zsh|pwsh|powershell)(\.exe)?"
MOTION = re.compile(r"\bDO(Scale|Fade|Move\w*|Anchor\w*|Punch\w*|Shake\w*|Rotate|Color|Local\w+|Jump\w*|Size\w*)\(|DOTween\.(Sequence|To)|MotionPlayer")
WRITES = re.compile(r"<<|cat >|write\(|write_text|sed -i|Set-Content")
PAGE = re.compile(r"(?i)page\.js|(mock-?ups?|previews?)[\\/][^\"' ]*\.(js|html)")
CHECKED = re.compile(r"film\.py[\"' ]+check")
EFFECTS = re.compile(r"ParticleSystem|UIParticle|\.Emit\(")
ASKED = re.compile(r"(?i)\banimat|\bparticle|\bv?fx\b|\beffects?\b|\bmotion\b|\bjuic")   # the person names motion or effects ...
WISH = re.compile(r"(?i)\badd|improv|\bbetter|\bnew\b|\bnicer?\b|\bmore\b|polish|juic|revamp|rework|redo|redesign|smooth|\blively|\bdetails?\b")   # ... and wants them made or made better
SHOWN = re.compile(r"marks\.py[\"' ]+(show|wait)|run (ui|motion|fx)\.build|picked_\w+")   # a page went to the person, or a pick was built
NO_PAGE = re.compile(r"(?i)\b(no|without|skip|don'?t)\b[^.\n]{0,24}(mock-?up|page|preview|\blab\b|options|versions)|direct(ly)? in(to)? unity|straight in(to)? unity|you decide|your choice")


RIVAL = re.compile(r"(?i)unity|\bui\b|ugui|uitk|tween|game-?feel|animat|motion|particle|mock-?up|design|architect|implement|decompos|planner|planning|framing|dependency-aware|logic-context|bug-solver|sr-dev|jr-dev")
WORKFLOW = ROOT / ".claude/workflow"


def ours():
    """The names of the skills and agents Utility Tools installed here, and of those that may stay beside them."""
    try:
        files = json.loads((WORKFLOW / "installed.json").read_text(encoding="utf-8-sig"))["files"]
    except (OSError, ValueError, KeyError):
        return None
    names = {re.split(r"[\\/]", f["path"])[1].removesuffix(".md") for f in files if re.match(r"(skills|agents)[\\/]", f["path"])}
    extra = WORKFLOW / "also-allowed.txt"
    lines = extra.read_text(encoding="utf-8-sig").splitlines() if extra.exists() else []
    return names | {x.split("#")[0].strip() for x in lines if x.split("#")[0].strip()}


def others():
    """Skills and agents that lie in this project and are not from Utility Tools."""
    known = ours()
    if known is None:
        return []
    found = [("skill", p.parent.name) for p in (ROOT / ".claude/skills").glob("*/SKILL.md")] + [("agent", p.stem) for p in (ROOT / ".claude/agents").glob("*.md")]
    return sorted((kind, name) for kind, name in found if name not in known)


def other_ways(said, calls):
    """Skills and agents of this job that do what Utility Tools does, and that the person did not name."""
    known = ours()
    if known is None:
        return []
    words = " ".join(text for _, text in said).lower()
    used = {str(c["in"].get("skill") if c["name"] == "Skill" else c["in"].get("subagent_type") or "") for c in calls if c["name"] in ("Skill", "Agent", "Task") and not c["bad"]}
    return sorted(n for n in used if RIVAL.search(n) and n.split(":")[-1] not in known and n.split(":")[-1].lower() not in words)


def processes():
    """(id, parent, minutes, command) of everything that runs. Empty when the system doesn't tell."""
    if os.name == "nt":
        script = ("[Console]::OutputEncoding=[Text.Encoding]::UTF8; Get-CimInstance Win32_Process | ForEach-Object { '{0}|{1}|{2}|{3}|{4}' -f $_.ProcessId, $_.ParentProcessId, "
                  "[int]((Get-Date) - $_.CreationDate).TotalMinutes, $_.Name, $_.CommandLine }")
        command = ["powershell", "-NoProfile", "-NonInteractive", "-Command", script]
    else:
        command = ["ps", "-axo", "pid=,ppid=,etime=,comm=,args="]
    try:
        out = subprocess.run(command, capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=40).stdout
    except (OSError, subprocess.TimeoutExpired):
        return []
    rows = []
    for line in out.splitlines():
        parts = line.split("|", 4) if os.name == "nt" else line.split(None, 4)
        if len(parts) < 4 or not parts[0].strip().isdigit():
            continue
        minutes = int(parts[2] or 0) if os.name == "nt" else elapsed(parts[2])
        rows.append((int(parts[0]), int(parts[1]), minutes, os.path.basename(parts[3]), parts[4] if len(parts) > 4 else ""))
    return rows


def elapsed(text):
    """Minutes of ps's [[days-]hours:]minutes:seconds."""
    days, _, clock = text.rpartition("-")
    numbers = [int(x) for x in clock.split(":")]
    while len(numbers) < 3:
        numbers.insert(0, 0)
    return int(days or 0) * 1440 + numbers[0] * 60 + numbers[1]


def leftover(rows, session_process, me):
    """The session's own commands that still run: shells it started, without the one this script runs in."""
    parents = {pid: parent for pid, parent, *_ in rows}
    mine = set()
    while me and me not in mine:
        mine.add(me)
        me = parents.get(me)
    return [r for r in rows if r[1] == session_process and r[0] not in mine and r[2] >= OLD and re.fullmatch(SHELLS, r[3], re.I)]


def running_commands():
    process = os.environ.get("CLAUDE_PID", "")
    if not process.isdigit():
        return []
    return [f"a command runs since {minutes} minutes (process {pid}): {command[:120] or name}\n    Not needed any more → stop it as a background task. Still needed → wait for it."
            for pid, _, minutes, name, command in leftover(processes(), int(process), os.getpid())]


def unity(names):
    """What this job's agents left behind in the Editor."""
    folder = pathlib.Path(job_time.HISTORY).parent
    status = (folder / "status.txt").read_text(encoding="utf-8", errors="replace") if (folder / "status.txt").exists() else ""
    out = []
    holder = re.search(r" lease=(\S+)", status)
    if holder and holder[1] in names:
        out.append(f"Unity is still reserved by {holder[1]} → `lease release`")
        if " mode=play" in status:
            out.append("the game still runs → `stop`, and put the save back")
    waiting = [p.name for p in folder.glob("queue/*.txt") if p.name.split("_")[0] in names]
    if waiting:
        out.append(f"requests still wait in line: {', '.join(waiting)} → wait for them, or delete the files")
    keys = re.findall(r'"agent"\s*:\s*"([^"]+)"', (folder / "keys.json").read_text(encoding="utf-8", errors="replace")) if (folder / "keys.json").exists() else []
    for name in sorted(set(keys) & names):
        out.append(f"{name} still holds keys → `release`")
    return out


def unrated(agents, began):
    """Agents of this session without a rating since it began."""
    log = pathlib.Path(__file__).with_name("team_log.py").parents[1] / "team-log.jsonl"
    rated = []
    for line in log.read_text(encoding="utf-8").splitlines() if log.exists() else []:
        try:
            row = json.loads(line)
        except ValueError:
            continue
        if row.get("type") == "job" and row["t"] >= began:
            rated.append(row["agent"])
    out = []
    for meta in agents:
        name = meta.get("agentType", "")
        if not name.startswith("team-"):
            continue
        if name in rated:
            rated.remove(name)
            continue
        out.append(f"nobody rated {name}: {meta.get('description', '?')}\n    python .claude/workflow/scripts/team_log.py add --agent {name} --model {meta.get('model', '?')} --by lead "
                   f"--area <{'|'.join(areas.names())}|art|testing|review> --task \"{meta.get('description', '?')}\" --sent-back <how often>")
    return out


def wrote_motion(calls):
    """Motion in code that was written, not only searched or read."""
    return any((c["name"] in ("Edit", "Write") or WRITES.search(json.dumps(c["in"]))) and MOTION.search(json.dumps(c["in"])) for c in calls)


def wrote_effects(calls):
    return any((c["name"] in ("Edit", "Write") or WRITES.search(json.dumps(c["in"]))) and EFFECTS.search(json.dumps(c["in"])) for c in calls)


def not_picked(said, calls):
    """Motion or effects the person asked for were written, and no page was shown to pick from. Their "no mock-up" ends it."""
    own = [text for _, text in said]
    if not any(ASKED.search(x) and WISH.search(x) for x in own) or any(NO_PAGE.search(x) for x in own):
        return False
    return (wrote_motion(calls) or wrote_effects(calls)) and not any(SHOWN.search(json.dumps(c["in"])) and not c["bad"] and not c["lost"] for c in calls)


def unchecked_page(calls):
    """A page that was changed after its last check, or never checked."""
    wrote = [c["t"] for c in calls if (c["name"] in ("Edit", "Write") and PAGE.search(str(c["in"].get("file_path", "")))) or (c["name"] in ("Bash", "PowerShell") and WRITES.search(json.dumps(c["in"])) and PAGE.search(json.dumps(c["in"])))]
    checks = [c["end"] for c in calls if c["end"] and CHECKED.search(json.dumps(c["in"]))]
    return bool(wrote) and max(wrote) > max(checks, default=0)


def open_marks():
    count = 0
    for file in marks.project_marks():
        try:
            count += sum(not i.get("done") for i in json.loads(file.read_text(encoding="utf-8-sig")).get("items", []))
        except (ValueError, OSError, AttributeError):
            pass
    return count


WROTE = re.compile(r"(?:Assets|Packages|ProjectSettings|ProjectDocs|Previews|Mock-?ups?)/[\w./()-]+\.\w{1,12}")


def changed_files(calls):
    """What this job wrote to. From commands only when they write."""
    out = []
    for c in calls:
        if c["name"] in ("Edit", "Write", "NotebookEdit"):
            out.append(str(c["in"].get("file_path", "")))
        elif c["name"] in ("Bash", "PowerShell") and WRITES.search(json.dumps(c["in"])):
            out += WROTE.findall(json.dumps(c["in"], ensure_ascii=False).replace("\\\\", "/"))
    return [f for f in out if f]


def not_learned(session, corrections):
    """Corrections made after this job last wrote down what it learned."""
    told = [job_time.seconds(r["t"]) for r in areas.rows() if r.get("session") == session[:8] and r.get("type") in ("rule", "check", "good", "nothing")]
    return [c for c in corrections if c[0] > max(told, default=0)]


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    if "-h" in sys.argv or "--help" in sys.argv:
        print(__doc__)
        return 0
    strangers = others()
    if "--others" in sys.argv:
        print("\n".join(f"{kind} {name}" for kind, name in strangers) or "only Utility Tools' own")
        return 0
    session = sys.argv[sys.argv.index("--session") + 1] if "--session" in sys.argv else os.environ.get("CLAUDE_CODE_SESSION_ID")
    found = glob.glob(os.path.join(job_time.RECORDS, f"{session}*.jsonl")) if session else []
    if len(found) != 1:
        print("NOT CHECKED: this session has no record on this computer. Check by hand: commands that still run, Unity free, every agent rated.")
        return 2
    files = sorted(glob.glob(os.path.join(found[0][:-6], "subagents", "*.jsonl")))
    records = [job_time.read(f) for f in [found[0], *files]]
    metas = [json.load(open(f[:-6] + ".meta.json", encoding="utf-8")) for f in files if os.path.exists(f[:-6] + ".meta.json")]
    calls = [c for r in records for c in r["calls"]]
    text = "\n".join(json.dumps(c["in"], ensure_ascii=False) for c in calls)
    names = set(re.findall(r"\b[\w.-]+-\d{3,5}\b", text))  # AI Console names: ui-4821
    began = datetime.datetime.fromtimestamp(min((t for r in records for t, _ in r["marks"]), default=0), datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")

    name = os.path.basename(found[0])[:-6]
    points = running_commands() + unity(names) + unrated(metas, began)
    if unchecked_page(calls):
        points.append("a page was changed and not checked against the written rules since → `python .claude/workflow/preview/film.py check <page>`, and fix what it finds")
    if "marks.py" in text and open_marks():
        points.append(f"{open_marks()} marks have no answer → `python .claude/workflow/scripts/marks.py list`, then `marks.py answer` for each")
    files_ = changed_files(calls)
    most = collections.Counter(filter(None, map(areas.area_of, files_))).most_common(1)
    corrected = repeats.corrections(found[0], calls, most[0][0] if most else "ui")
    areas.job(name, files_, dict(collections.Counter(a for _, _, a in corrected)))
    open_ = not_learned(name, corrected)
    if open_:
        points.append(f"{len(open_)} corrections, and nothing written down for next time: " + ", ".join(f"{repeats.short(x)} ({a})" for _, x, a in open_[-5:])
                      + "\n    One kind of mistake = one line: `python .claude/workflow/scripts/areas.py learn <area> \"<rule>\" --why \"<reason>\"`. It says so when it is a rule already; then `areas.py check`."
                        "\n    Nothing for next time → `areas.py nothing \"<why>\"`. Tell the person each new line.")
    if wrote_motion(calls) and not job_time.looked_up(calls):
        points.append("motion was made without a look into the library → `python .claude/library/lib.py best <moment>`: is a known one better? Then use it. Tell the person what you compared.")
    if not_picked(list(repeats.said(found[0])), calls):
        points.append("the person asked for motion or effects, and it was built without a page to pick from → `/animation-lab` (effects: `/particle-lab`) on the built screen: versions, "
                      "`marks.py show`, then the pick with `run motion.build`.\n    Only a repair of a motion that exists → say so, and what you chose. No page wanted → they say \"no mock-up\".")
    if other_ways(list(repeats.said(found[0])), calls):
        points.append("work was done with other skills or agents than Utility Tools' (mandatory: only these here): " + ", ".join(other_ways(list(repeats.said(found[0])), calls))
                      + "\n    Check that work against the rules of its area (the index), correct what differs, and tell the person.")
    if strangers:
        points.append("another way of working lies in this project: " + ", ".join(f"{kind} {name}" for kind, name in strangers)
                      + "\n    Tell the person, and propose `/project-setup`, step 6: what it knows about this game is kept, then it is removed. It may stay → its name in .claude/workflow/also-allowed.txt")
    for i, point in enumerate(points, 1):
        print(f"{i}. {point}")
    main_time = job_time.split(records[0], [t for r in records[1:] for t, _ in r["marks"]])
    print(f"Time so far: {sum(main_time.values()) - main_time['person']} min of work, {main_time['person']} min waiting for the person, {len(files)} agents. More: job_time.py this")
    again, _ = repeats.report([found[0], *files])
    if again:
        print("REPEATED. Tell the person, and suggest what ends it:\n" + "\n".join(f"  - {what}\n    → {ends}" for what, ends in again[:4]))
    for line in areas.suggestions():
        print("SUGGEST to the person: " + line)
    if not points and "unity.py dialogs" in text and console.watched():
        console.lead(0, "end", "")  # this session's watcher for dialogs has done its work
    print(f"NOT FINISHED: {len(points)} open" if points else "FINISHED: nothing left open")
    return int(bool(points))


if __name__ == "__main__":
    sys.exit(main())

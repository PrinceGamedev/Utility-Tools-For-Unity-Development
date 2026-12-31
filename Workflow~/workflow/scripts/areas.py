"""
areas.py - the areas of work, one folder for each agent, and what they learn from every job.

  python .claude/workflow/scripts/areas.py <command> ...

  list                                      every team and area: rules, what it learned here, jobs, corrections per job
  of FILE ...                               which area a file belongs to, and the folder to read
  learn AREA "rule" --why "reason" [--from correction|bug|review]     one new rule of this game. Says so when it is a rule already
  check AREA "what it finds" "command"      a check instead of a second rule, once the same mistake came again
  good AREA "what, and where it is"         right the first time and liked: an example to start from
  nothing "why"                             the corrections of this job teach nothing for next time
  suggest                                   a new area, or one to merge or split, from the work so far
  new NAME --team TEAM --what "…" --files "pattern[,pattern]"         makes it, after the person's yes: folder, agent, place in the list
  part AREA NAME --what "…" --files "pattern[,pattern]"               a part of an area that only this game has, such as its play field, after the person's yes
  folder PATH AREA                          this folder of the game belongs to that area

AREA can name a part too: learn gameplay/tutorial "…".

Everything it writes is this game's own and never overwritten: teams/<team>/<area>/learned.md and examples.md, areas.json and learn-log.jsonl.
"""
import argparse
import collections
import datetime
import json
import os
import pathlib
import re
import sys

sys.dont_write_bytecode = True

WORKFLOW = pathlib.Path(__file__).resolve().parents[1]
ROOT = WORKFLOW.parents[1]
TEAMS, OWN, LOG = WORKFLOW / "teams", WORKFLOW / "areas.json", WORKFLOW / "learn-log.jsonl"
NEW_AFTER = 3     # jobs around the same folder that fit no area
UNUSED = 10       # jobs without one for this area
TOO_MANY = 40     # learned rules in one folder
SMALL = {"the", "and", "a", "an", "is", "it", "its", "of", "to", "in", "on", "for", "not", "never", "no", "be", "are", "as", "at", "or", "that", "this", "with", "always", "must", "when", "by", "does", "do", "has"}


def stop(text):
    sys.exit("ERROR: " + text)


def read(path, empty):
    try:
        return json.loads(path.read_text(encoding="utf-8-sig")) if path.exists() else empty
    except ValueError as problem:
        stop(f"{path} can't be read: {problem}")


def known():
    """{area: {"team", "what", "files"}}, the game's own first: they are the more exact ones."""
    base, own = read(TEAMS / "areas.json", {"teams": {}, "areas": {}}), read(OWN, {})
    team = {a: t for source in (base, own) for t, names in source.get("teams", {}).items() for a in names}
    found = {a: {**v, "team": team.get(a, "game")} for source in (own, base) for a, v in source.get("areas", {}).items()}
    for a in team:
        found.setdefault(a, {"what": "", "files": [], "team": team[a]})
    return found


def names():
    return tuple(known())


def folder(area):
    areas = known()
    if area not in areas:
        stop(f"no area {area}. There are: {', '.join(areas)}. A new one: areas.py new")
    return TEAMS / areas[area]["team"] / area


def relative(file):
    file = str(file).replace("\\", "/")
    root = str(ROOT).replace("\\", "/")
    return file[len(root) + 1:] if file.lower().startswith(root.lower() + "/") else re.sub(r"^\./", "", file)


def area_of(file):
    """The area of one file, None when it fits none, "" when it is not the game's work (notes, the kit itself)."""
    file = relative(file)
    if file.startswith((".claude/", ".git", "Logs/", "Library/", "Temp/", "/")) or re.match(r"^[A-Za-z]:", file) or file.lower().endswith((".md", ".txt", ".meta", ".unity", ".log", ".zip")) or re.match(r"(?i)^(ProjectDocs|Docs?|Documentation~?)/(?!.*mock-?up)", file):
        return ""
    folders = read(OWN, {}).get("folders", {})
    best = max((f for f in folders if file.lower().startswith(f.lower().rstrip("/") + "/")), key=len, default=None)
    if best:
        return folders[best]
    inside = re.sub(r"^Assets/(_[^/]+/)?(Scripts?/)?", "", file)
    # the file's own name says more than its folders: Ui/ShopSave.cs is about saving
    for part in (inside.rsplit("/", 1)[-1], inside):
        for area, v in known().items():
            if any(re.search(p, part) for p in v.get("files", [])):
                return area
    return None


def where(file):
    """The folder that would give a new area its name: the nearest one that says something. None when none does."""
    parts = [p for p in relative(file).split("/")[:-1] if not re.match(r"(?i)^(assets|packages|_.*|scripts?|editor|runtime|resources|prefabs?|scenes?|src|code|(\w+)?data(script)?|\w*managers?|commons?|core|utils?|utilit\w+|helpers?|extras?|misc|other|"
                                                                      r"dev ?tools?|tools?|temp|test\w*|settings?|shared|plugins?|third ?party|render\w*|meta|editmode|playmode|games?|features?|presentation|art|debug|config\w*|notuse)$", p)]
    return parts[0] if parts else None


def parts(area):
    """{part: {"what", "files", "own"}} of one area: the ones every game has, and this game's own."""
    base, own = read(TEAMS / "areas.json", {}).get("parts", {}).get(area, {}), read(OWN, {}).get("parts", {}).get(area, {})
    return {**{k: {**v, "own": True} for k, v in own.items()}, **{k: {**v, "own": False} for k, v in base.items() if k not in own}}


def part_of(file, area):
    inside = re.sub(r"^Assets/(_[^/]+/)?(Scripts?/)?", "", relative(file))
    for text in (inside.rsplit("/", 1)[-1], inside):
        for name, v in parts(area).items():
            if any(re.search(p, text) for p in v.get("files", [])):
                return name
    return None


def split(name):
    """"gameplay/tutorial" → ("gameplay", "tutorial")."""
    area, _, part = name.partition("/")
    folder(area)
    if part and part not in parts(area):
        stop(f"{area} has no part {part}. It has: {', '.join(parts(area)) or 'none'}. A new one: areas.py part")
    return area, part


# ---------------------------------------------------------------- the log
def rows():
    out = []
    for line in LOG.read_text(encoding="utf-8").splitlines() if LOG.exists() else []:
        try:
            out.append(json.loads(line))
        except ValueError:
            pass  # merge markers, for example
    return sorted(out, key=lambda r: r.get("t", ""))


def session():
    return (os.environ.get("CLAUDE_CODE_SESSION_ID") or "")[:8]


def log(kind, **more):
    row = {"t": datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"), "type": kind, "session": session(), **more}
    with LOG.open("a", encoding="utf-8", newline="\n") as f:
        f.write(json.dumps(row, ensure_ascii=False) + "\n")


def job(name, files, corrections):
    """Keeps what one session worked on, once per session. Returns {area: files} and the files that fit none."""
    count, none, loose = collections.Counter(), [], set()
    for file in dict.fromkeys(files):
        area = area_of(file)
        if area:
            count[area] += 1
            if parts(area) and not part_of(file, area) and where(file):
                loose.add(f"{area}/{where(file)}")
        elif area is None:
            none.append(relative(file))
    if count or none:
        kept = [r for r in rows() if not (r.get("type") == "job" and r.get("session") == name[:8])]
        kept.append({"t": datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"), "type": "job", "session": name[:8], "areas": dict(count), "none": sorted(filter(None, {where(f) for f in none})), "loose": sorted(loose), "corrections": corrections})
        LOG.write_text("".join(json.dumps(r, ensure_ascii=False) + "\n" for r in kept), encoding="utf-8", newline="\n")
    return count, none


# ---------------------------------------------------------------- learning
def words(text):
    text = re.sub(r"[*_`]", "", text.lower())
    return {re.sub(r"(ing|ed|es|s)$", "", w) for w in re.findall(r"[a-z]{3,}", text) if w not in SMALL}


def rules(area):
    """[(file, rule)] of everything written for this area."""
    out = []
    for file in [*sorted(folder(area).glob("*.md")), *sorted(folder(area).glob("parts/*.md"))]:
        if file.name in ("README.md", "examples.md", "checks.md", "senior.md"):
            continue
        out += [(file.name, line[2:].strip()) for line in file.read_text(encoding="utf-8").splitlines() if line.startswith("- **")]
    return out


def same(area, rule):
    """The written rule that says the same, or None. Compared by the words that carry the meaning."""
    mine, best = words(rule), (0, None)
    for file, other in rules(area):
        theirs = words(re.match(r"\*\*(.+?)\*\*", other)[1] if re.match(r"\*\*(.+?)\*\*", other) else other)
        if mine and theirs:
            best = max(best, (len(mine & theirs) / min(len(mine), len(theirs)), (file, other)), key=lambda x: x[0])
    return best[1] if best[0] >= .6 and len(mine) > 1 else None


def write_line(area, name, title, line):
    file = folder(area) / name
    file.parent.mkdir(parents=True, exist_ok=True)
    text = file.read_text(encoding="utf-8").rstrip("\n") if file.exists() else f"# {title}\n\nThis game's own, newest last. Written by `areas.py`, never overwritten by updates."
    file.write_text(text + ("\n" if text.splitlines()[-1].startswith("- ") else "\n\n") + line + "\n", encoding="utf-8", newline="\n")
    return file.relative_to(ROOT).as_posix()


def today():
    return datetime.date.today().isoformat()


def one_line(text):
    return " ".join(text.split()).strip().rstrip(".")


def cmd_learn(a):
    a.area, part = split(a.area)
    rule = one_line(a.rule).strip("*")
    if len(words(rule)) < 2:
        stop("a rule says what to do, in one sentence")
    old = same(a.area, rule)
    if old and not a.anyway:
        log("again", area=a.area, rule=rule)
        print(f"IT IS A RULE ALREADY, in {old[0]}: {old[1][:200]}\nIt was not followed, so a second rule won't help. Make a check that finds it by itself:\n"
              f"  areas.py check {a.area} \"<what it finds>\" \"<command, test or tool>\"\nReally another rule? Add --anyway.")
        return 1
    # A part that only this game has is its own file already; one from Utility Tools must not be edited.
    own = part and parts(a.area)[part]["own"]
    file = write_line(a.area, f"parts/{part}.md" if own else "learned.md", f"Learned: {a.area}", f"- **{rule}.** {f'[{part}] ' if part and not own else ''}{one_line(a.why)}. ({today()}, {a.source})")
    log("rule", area=a.area, rule=rule, source=a.source)
    print(f"written in {file}. Tell the person this line, so they can say no.\nTrue for any game? Also in to-share.md, without this game's names.")
    return 0


def cmd_check(a):
    a.area, _ = split(a.area)
    file = write_line(a.area, "learned.md", f"Learned: {a.area}", f"- CHECK {one_line(a.what)}: `{a.run.strip()}` ({today()})")
    log("check", area=a.area, rule=one_line(a.what))
    print(f"written in {file}. Run it once now: does it find the mistake?")
    return 0


def cmd_good(a):
    a.area, _ = split(a.area)
    file = write_line(a.area, "examples.md", f"Right the first time: {a.area}", f"- {one_line(a.what)}. ({today()})")
    log("good", area=a.area, rule=one_line(a.what))
    print(f"written in {file}")
    return 0


def cmd_nothing(a):
    if len(a.why.split()) < 2:
        stop("say why, in a few words")
    log("nothing", rule=one_line(a.why))
    print("noted")
    return 0


# ---------------------------------------------------------------- the areas themselves
def per_job(area, jobs):
    mine = [r for r in jobs if area in r.get("areas", {})]
    rate = lambda part: sum(r.get("corrections", {}).get(area, 0) for r in part) / len(part)
    if not mine:
        return "no job yet"
    text = f"{len(mine)} job{'s' if len(mine) > 1 else ''}, {rate(mine):.1f} corrections each"
    return text + (f" (the last 5: {rate(mine[-5:]):.1f}, before: {rate(mine[:-5]):.1f})" if len(mine) >= 8 else "")


def cmd_list(_):
    areas, jobs, team = known(), [r for r in rows() if r.get("type") == "job"], None
    for area, v in sorted(areas.items(), key=lambda x: (x[1]["team"], x[0])):
        if v["team"] != team:
            team = v["team"]
            print(f"{team}/")
        all_ = rules(area)
        own = sum(f == "learned.md" for f, _ in all_)
        inside = [f"{n}{' (this game)' if p['own'] else ''}" for n, p in parts(area).items()]
        print(f"  {area}: {v['what'] or 'reviews'}{f' · parts: ' + ', '.join(inside) if inside else ''}\n      {len(all_) - own} rules, {own} learned here, {per_job(area, jobs)}")
    for line in suggestions():
        print("SUGGEST: " + line)
    return 0


def cmd_of(a):
    for file in a.files:
        area = area_of(file)
        part = area and part_of(file, area)
        print(f"{file}: " + (f"{area} → read {folder(area).relative_to(ROOT).as_posix()}/README.md" + (f" and parts/{part}.md" if part else "") if area else "not the game's work" if area == "" else "fits no area. Which one? areas.py folder <path> <area>"))
    return 0


def together(around):
    """Places that were worked on in the same jobs, as groups: they are one subject."""
    groups = []
    for place in sorted(around, key=lambda p: (-len(around[p]), p)):
        mine = around[place]
        near = next((g for g in groups if len(mine & around[g[0]]) >= 2 and len(mine & around[g[0]]) / len(mine) > .6), None)
        near.append(place) if near else groups.append([place])
    return groups


def slug(name):
    return re.sub(r"[^a-z0-9]+", "-", re.sub(r"(?<=[a-z])(?=[A-Z])", "-", name).lower()).strip("-")


def suggestions():
    jobs, out = [r for r in rows() if r.get("type") == "job"], []
    around = collections.defaultdict(set)
    for r in jobs:
        for place in r.get("none", []):
            around[place].add(r["session"])
    mapped = [f.lower().rstrip("/") for f in read(OWN, {}).get("folders", {})]
    open_ = {p: s for p, s in around.items() if area_of(f"Assets/Scripts/{p}/_.cs") is None and not any(f.endswith(p.lower()) for f in mapped)}
    for places in together(open_):
        sessions = set.union(*(open_[p] for p in places))
        if max(len(open_[p]) for p in places) < NEW_AFTER:
            continue
        files = ",".join(p + "/" for p in places)
        out.append(f"{len(sessions)} jobs worked in {', '.join(places)}, which {'fit' if len(places) > 1 else 'fits'} no area{', mostly in the same jobs, so it is one subject' if len(places) > 1 else ''}. "
                   f"Ask the person: a new area, or does it belong to a known one?\n    areas.py new <name of the subject> --team <game|design|quality> --what \"…\" --files \"{files}\"\n    areas.py folder \"<path>\" <area>")
    loose = collections.defaultdict(set)
    for r in jobs:
        for place in r.get("loose", []):
            loose[place].add(r["session"])
    for place, sessions in sorted(loose.items(), key=lambda x: (-len(x[1]), x[0])):
        area, name = place.split("/", 1)
        if len(sessions) >= NEW_AFTER and area in known() and not part_of(f"Assets/Scripts/{name}/_.cs", area):
            out.append(f"{len(sessions)} jobs worked in {name}, {area} without a part of its own. Ask the person: a part that only this game has?\n    areas.py part {area} {slug(name)} --what \"…\" --files \"{name}/\"")
    own = set(read(OWN, {}).get("areas", {}))
    for area in known():
        if len(jobs) >= UNUSED and area in own and not any(area in r.get("areas", {}) for r in jobs[-UNUSED:]):
            out.append(f"{area} had no work in the last {UNUSED} jobs. Merge it into another?")
        learned = [r for f, r in rules(area) if f == "learned.md"]
        if len(learned) > TOO_MANY:
            out.append(f"{area} learned {len(learned)} rules, too many to read each time. Split it, or turn the oldest into checks?")
    return out


def cmd_suggest(_):
    print("\n".join(suggestions()) or "nothing to change")
    return 0


def save_own(change):
    data = read(OWN, {})
    for key in ("teams", "areas", "parts", "folders"):
        data.setdefault(key, {})
    change(data)
    OWN.write_text(json.dumps(data, indent=1, ensure_ascii=False) + "\n", encoding="utf-8", newline="\n")


def cmd_new(a):
    if not re.fullmatch(r"[a-z][a-z0-9-]{1,30}", a.name):
        stop("a name has small letters, numbers and -")
    if a.name in known():
        stop(f"{a.name} is there already")
    teams = [p.name for p in TEAMS.iterdir() if p.is_dir() and p.name != "template"]
    if a.team not in teams and not a.new_team:
        stop(f"no team {a.team}. There are: {', '.join(teams)}. A new team: --new-team, only when it gets a second agent soon")
    files, agents = patterns(a.files), {level: ROOT / ".claude/agents" / f"team-{a.name}-{level}.md" for level in ("sr", "jr")}
    if any(f.exists() for f in agents.values()):
        stop(f"the agents of {a.name} are there already")
    here, what = TEAMS / a.team / a.name, one_line(a.what)
    here.mkdir(parents=True, exist_ok=True)
    fill = lambda name: (TEAMS / "template" / name).read_text(encoding="utf-8").replace("NAME", a.name).replace("WHAT", what).replace("TEAM", a.team)
    for page in ("README.md", "senior.md"):
        (here / page).write_text(fill(page), encoding="utf-8", newline="\n")
    for level, file in agents.items():
        file.parent.mkdir(parents=True, exist_ok=True)
        file.write_text(fill(f"agent-{level}.md"), encoding="utf-8", newline="\n")
    save_own(lambda d: (d["teams"].setdefault(a.team, []).append(a.name), d["areas"].__setitem__(a.name, {"what": what, "files": files})))
    log("area", area=a.name, rule=what)
    print(f"made {here.relative_to(ROOT).as_posix()}/ and its Senior and Junior, team-{a.name}-sr and team-{a.name}-jr\nNow: fill README.md and senior.md there, and `areas.py learn {a.name}` for each thing those jobs taught. New agents are seen by the next session.")
    return 0


def patterns(text):
    files = [p.strip() for p in text.split(",") if p.strip()]
    for p in files:
        try:
            re.compile(p)
        except re.error as problem:
            stop(f"the pattern {p} is wrong: {problem}")
    return files


def cmd_part(a):
    folder(a.area)
    if not re.fullmatch(r"[a-z][a-z0-9-]{1,30}", a.name):
        stop("a name has small letters, numbers and -")
    if a.name in parts(a.area):
        stop(f"{a.area} has a part {a.name} already")
    files, what, file = patterns(a.files), one_line(a.what), folder(a.area) / "parts" / f"{a.name}.md"
    file.parent.mkdir(parents=True, exist_ok=True)
    if not file.exists():
        file.write_text(f"# {a.name}: {what}\n\nThis game's own part of {a.area}. Written by `areas.py learn {a.area}/{a.name}`, never overwritten by updates.\n\n## How it works here\n(the few things a Senior must know: which class decides, where the state lives, what must never change)\n\n## Rules\n", encoding="utf-8", newline="\n")
    save_own(lambda d: d["parts"].setdefault(a.area, {}).__setitem__(a.name, {"what": what, "files": files}))
    log("part", area=a.area, rule=f"{a.name}: {what}")
    print(f"made {file.relative_to(ROOT).as_posix()}. Fill \"How it works here\" from the code, and `areas.py learn {a.area}/{a.name}` for what its jobs taught")
    return 0


def cmd_folder(a):
    folder(a.area)
    path = relative(a.path).rstrip("/")
    if not (ROOT / path).is_dir():
        stop(f"{path} is no folder of this project")
    save_own(lambda d: d["folders"].__setitem__(path, a.area))
    print(f"{path} belongs to {a.area}")
    return 0


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    sys.stderr.reconfigure(encoding="utf-8")
    if len(sys.argv) < 2:
        print(__doc__)
        return 0
    p = argparse.ArgumentParser(usage=__doc__)
    sub = p.add_subparsers(dest="command", required=True)
    make = {n: sub.add_parser(n) for n in ("list", "of", "learn", "check", "good", "nothing", "suggest", "new", "part", "folder")}
    make["of"].add_argument("files", nargs="+")
    for n in ("learn", "check", "good"):
        make[n].add_argument("area")
    make["learn"].add_argument("rule")
    make["learn"].add_argument("--why", required=True)
    make["learn"].add_argument("--from", dest="source", choices=("correction", "bug", "review"), default="correction")
    make["learn"].add_argument("--anyway", action="store_true")
    make["check"].add_argument("what")
    make["check"].add_argument("run")
    make["good"].add_argument("what")
    make["nothing"].add_argument("why")
    make["new"].add_argument("name")
    make["new"].add_argument("--team", required=True)
    make["new"].add_argument("--what", required=True)
    make["new"].add_argument("--files", required=True)
    make["new"].add_argument("--new-team", action="store_true")
    make["part"].add_argument("area")
    make["part"].add_argument("name")
    make["part"].add_argument("--what", required=True)
    make["part"].add_argument("--files", required=True)
    make["folder"].add_argument("path")
    make["folder"].add_argument("area")
    a = p.parse_args()
    return {"list": cmd_list, "of": cmd_of, "learn": cmd_learn, "check": cmd_check, "good": cmd_good, "nothing": cmd_nothing, "suggest": cmd_suggest, "new": cmd_new, "part": cmd_part, "folder": cmd_folder}[a.command](a)


if __name__ == "__main__":
    sys.exit(main())

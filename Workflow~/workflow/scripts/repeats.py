"""
repeats.py - what had to be said or done again and again, and what would end it.

  python .claude/workflow/scripts/repeats.py [SESSION] [--days 14]

Without SESSION: the one you are in. It reads what the person wrote and marked, in this job and in the days before, and the commands of this job.
Reads only, on this computer; it keeps nothing. finish.py shows the short form at the end of every job.
Tell the person what repeated, and suggest the one change that ends it. A correction for which a rule was already written needs a check, not a second rule.
"""
import collections
import datetime
import glob
import json
import os
import pathlib
import re
import sys

sys.dont_write_bytecode = True
import job_time  # noqa: E402
import marks  # noqa: E402

KIT = pathlib.Path(__file__).resolve().parents[1]
WRONG = re.compile(r"\bnot\b|n['’]?t\b|\bdnt\b|\bno\b|too |bad|worst|weird|wierd|ugly|cheap|fix|adjust|remove|wrong|again|still|look(s|ed)? (like|so)|make s(ure|eme)|\bcut\b|un ?even|improve|instead|revert|hurts", re.I)
# topic: (how people say it, what the rules call it, what ends it)
TOPICS = {
    "centring and alignment": (r"cent(er|re|ner)|cenetr|al+a?i?gn|un ?even|vert(i?c?)al+y", r"centre|centred", "Unity: `run ui.check`; a page: `film.py check`. Run it before the person looks"),
    "spacing": (r"spac(e|ing)|specing|margin|gap", r"gap|inset", "`run ui.check` and `film.py check` measure gaps and margins"),
    "shine, rays and glow": (r"shin(e|y)|\brays?\b|glow|\blight\b", r"light|shine", "`lib.py best idle` first, then `film.py check`"),
    "particles and stars": (r"particle|\bstars?\b|sparkl|confetti|burst|petal", r"star|burst|particle", "`lib.py best <moment>` says what was rejected before; `film.py check` finds the known mistakes"),
    "too much or too often": (r"too (much|many|high|fast|at+r\w+)|frequen|hurts|less\b", r"strength|accent", "write the number they accepted into game-rules.md, such as \"once in 25 s\""),
    "cut off or clipped": (r"\bcut\b|cropped|clip(ped)?\b|sharp edge", r"cut off|fades out", "look at the edges enlarged (`sheet --crop`) in the first round"),
    "tablet": (r"i-?pad|tablet|\btab\b", r"tablet", "`run ui.check` and `film.py check` look at a tablet by themselves"),
    "sizes that differ": (r"same.{0,12}siz|siz.{0,20}(same|diff?rent)|too (small|big|large)", r"same size|one size", "one shared part for all of them, instead of a size on each"),
    "asking you to read or to look": (r"^\s*(\w+ )?(re+a?d+|done|doen)\b.{0,22}$", None, "the Send button: `marks.py show`, then `marks.py wait` as a background command"),
    "starting the page again": (r"\bhost\b|open (the |it )?(page|mock)|not (open|load)ing", None, "`marks.py show`: its server stays up and comes back at the same address"),
    "questions about progress": (r"what.{0,10}progress|still running|not start(e|a)|stuck|struck|how long|is it done", None, "say how long it takes when a long run starts, and report when it ends"),
    "a dialog in Unity": (r"press (dev|rel|debug|yes|no|ok)|dialog|popup in unity", None, "ask once if the answer may be remembered: `unity.py answer \"<button>\" --remember`"),
}

# whose folder a correction about it belongs in; the other topics are about working together
AREA = {
    "centring and alignment": "ui", "spacing": "ui", "shine, rays and glow": "motion", "particles and stars": "motion", "cut off or clipped": "ui", "tablet": "ui", "sizes that differ": "ui"}

def said(file, since=0.0):
    """(time, text) of all the person wrote in one session."""
    for line in open(file, encoding="utf-8", errors="replace"):
        if '"user"' not in line[:4000] or '"tool_use_id"' in line:
            continue
        try:
            d = json.loads(line)
        except ValueError:
            continue
        if d.get("type") != "user" or d.get("isMeta") or not d.get("timestamp"):
            continue
        content = (d.get("message") or {}).get("content")
        text = content if isinstance(content, str) else " ".join(b.get("text", "") for b in content or [] if isinstance(b, dict) and b.get("type") == "text")
        text, when = text.strip(), job_time.seconds(d["timestamp"])
        if text and not text.startswith(("<", "This session is being continued", "[Request interrupted", "[SYSTEM", "Caveat:")) and when >= since:
            yield when, text


def marked(since):
    """(time, text, file) of every mark in this project, the deleted ones that were answered too."""
    for file in marks.project_marks():
        try:
            data = json.loads(file.read_text(encoding="utf-8-sig"))
        except (ValueError, OSError):
            continue
        for item in [*data.get("items", []), *data.get("old", [])] if isinstance(data, dict) else []:
            try:
                when = datetime.datetime.strptime(item.get("saved", ""), "%Y-%m-%d %H:%M:%S").timestamp()
            except (ValueError, TypeError, AttributeError):
                continue
            if when >= since and (item.get("text") or "").strip():
                yield when, item["text"].strip(), file


def topics(rows, is_mark):
    """{topic: texts}. A mark is a correction by itself; a message only when it says that something is wrong."""
    found, rest = collections.defaultdict(list), []
    for (when, text), mark in zip(rows, is_mark):
        hits = set()  # a long message about one thing counts once
        for piece in re.split(r"\s/\s|\n|(?<=[.!?])\s", text):
            for topic, (words, rule, _) in TOPICS.items():
                if re.search(words, piece, re.I) and (mark or rule is None or WRONG.search(piece)):
                    if topic not in hits:
                        found[topic].append((when, piece.strip()))
                    hits.add(topic)
        if not hits and (mark or WRONG.search(text)) and len(text) < 400:
            rest.append(text)
    return found, rest


def rule_for(topic):
    """The files in which a rule about it stands already."""
    words = TOPICS[topic][1]
    if not words:
        return []
    files = [*sorted((KIT / "teams").glob("*/*/*.md")), KIT / "game-rules.md"]
    return [f.name for f in files if f.exists() and f.name not in ("README.md", "checks.md", "examples.md") and re.search(rf"\*\*[^*]*(?:{words})", f.read_text(encoding="utf-8", errors="replace"), re.I)]


def commands(calls):
    """What was run again and again in this job: failing ones, builds, tests."""
    failed, runs = collections.Counter(), collections.Counter()
    for c in calls:
        text = c["in"].get("command", "") if c["name"] in ("Bash", "PowerShell") else ""
        for run in re.findall(r"\brun ([a-z][\w-]*(?:\.[\w-]+)+)", text):
            runs[run] += 1
        text = re.sub(r"^\s*cd [^;&\n]+(;|&&|\n)\s*", "", text)
        if text and (c["bad"] or c.get("lost")):
            tool = re.search(r"([\w-]+\.(?:py|sh|js))(?:\W+([a-z]\w+))?", text)
            failed[" ".join(filter(None, tool.groups())) if tool else " ".join(text.split()[:2])[:60]] += 1
    for name, n in failed.most_common(4):
        if n >= 3:
            yield f"`{name}` failed {n} times", "find out why once, and write it into project.md or tell Utility Tools"
    for name, n in runs.most_common(6):
        if n >= 4 and re.search(r"build(?!er)|play-?test|test$", name) and not name.startswith(("ui.build", "motion.build", "fx.build")):
            yield f"`run {name}` {n} times", "collect the small fixes and run it once for all of them"


# A fault they saw in the game, and the words that say whose it is.
BUG = re.compile(r"\bstuck|stucking|crash|freez|\bmissing\b|(does ?n.?t|did ?n.?t|do ?n.?t|does not|not) (appear|show|work|open|close|see|save|count)|(is|are|was) (wrong|lost|broken|gone)|\blost\b|disappear|\btwice\b|results? in\b|works? behind|over ?lap|\blag(s|gy)?\b|still ?not|\bbugs?\b", re.I)
TASK = re.compile(r"make sure|\b(find|test|check|if|analy[sz]e|explain|should i|why|commit|push)\b|bug (we|list)|\?\s*$", re.I)  # work they give, not a fault they saw
WHOSE = {  # a tie goes to the first: there a mistake costs the player the most
    "data": r"\bsav(e|ed|ing)\b|coins?|gems?|dimond|reward|purchase|currenc|\bmail|log ?in|sign ?in|price|\bpaid\b",
    "events": r"\bleague|weekly|\bdaily\b|leader ?board|\brank|\bevent\b|season|tournament|quest",
    "gameplay": r"board|merg|\bitems?\b|\borders?\b|\blevels?\b|\btap|gameplay|combo|hint|tutorial|booster|power ?up|\bwin\b|\blose\b|\bgame (is |got )?stuck",
    "performance": r"\blag|\bslow\b|\bfps\b|frame ?rate|\bhot\b|memory|\bhang",
    "motion": r"animat|particle|\bstars?\b|\brays?\b|glow|shine|smooth|jerk|petal|cloud",
    "ui": r"popup|pop up|screen|button|text|spelling|menu|icon|title|scroll|cent(er|re)"}


def whose(text, main):
    """The area a text is about, by its words. None of them → the one this job worked on most."""
    counts = {area: len(re.findall(p, text, re.I)) for area, p in WHOSE.items()}
    best = max(counts, key=counts.get)
    return best if counts[best] else main


def corrections(session_file, calls, main="ui"):
    """[(time, text, area)]: what the person corrected in this job, in the chat or as a mark, and the faults they reported. A wish is none."""
    own = list(said(session_file))
    if not own:
        return []
    began, out = min(t for t, _ in own), {}
    rows = [(t, piece.strip(), False) for t, x in own for piece in re.split(r"\s/\s|\n|(?<=[.!?])\s", x) if 8 < len(piece.strip()) < 400]
    rows += [(t, x, True) for t, x in answered_marks(list(marked(began)), calls)]
    for when, text, mark in rows:
        about = next((AREA[t] for t, (words, _, _) in TOPICS.items() if t in AREA and re.search(words, text, re.I)), None)
        judged = WRONG.search(text) and (mark or any(re.search(TOPICS[t][0], text, re.I) for t in (*AREA, "too much or too often")))
        if judged or BUG.search(text) and not TASK.search(text):
            out[(when, text)] = about if judged and about else whose(text, main)
    return sorted((when, text, area) for (when, text), area in out.items())


def answered_marks(all_marks, calls):
    """The marks this job worked off: soon after each, it wrote to that page or its marks. Two jobs side by side look at each other's pages, but answer their own."""
    writes = []
    for c in calls:
        text = worked_on([c])
        if c["name"] in ("Edit", "Write") or re.search(r"marks\.py\W+answer|comments\.json", text) and re.search(r"<<|write|dump|replace|answer", text):
            writes.append((c["t"], text))
    out = []
    for when, text, file in all_marks:
        place = "marks.py" if file == marks.UNITY else file.parent.relative_to(marks.ROOT).as_posix() + "/"
        if any(when <= t <= when + 2 * 3600 and place in w for t, w in writes):
            out.append((when, text))
    return out


def worked_on(calls):
    return re.sub(r"[\\/]+", "/", json.dumps([c["in"] for c in calls], ensure_ascii=False))


def job_marks(all_marks, began, worked):
    """Of this job are the marks on the pages it worked on; another session can have had its own at the same time."""
    return [(t, x) for t, x, f in all_marks if t >= began and ("marks.py" in worked and f == marks.UNITY or f.parent.relative_to(marks.ROOT).as_posix() + "/" in worked)]


def short(text):
    text = " ".join(text.split())
    return f"\"{text if len(text) <= 90 else text[:88] + '…'}\""


def report(session_files, days=14, now=None):
    """[(what repeated, what ends it)] and the corrections that fit no topic."""
    main, *_ = session_files
    own = [(t, x) for t, x in said(main)]
    now = now or max([t for t, _ in own], default=datetime.datetime.now().timestamp())
    began, since = min([t for t, _ in own], default=now), now - days * 86400
    before = [row for f in glob.glob(os.path.join(job_time.RECORDS, "*.jsonl")) if f != main and os.path.getmtime(f) >= since for row in said(f, since)]
    calls = [c for f in session_files for c in job_time.read(f)["calls"]]
    all_marks = list(marked(since))
    drawn = [(t, x) for t, x, _ in all_marks]
    mine_marks = job_marks(all_marks, began, worked_on(calls))
    rows = own + before + drawn
    found, _ = topics(rows, [False] * (len(own) + len(before)) + [True] * len(drawn))
    here, rest = topics(own + mine_marks, [False] * len(own) + [True] * len(mine_marks))
    lines = []
    for topic, all_ in sorted(found.items(), key=lambda x: -len(here.get(x[0], []))):
        mine = here.get(topic, [])
        if not mine or len(all_) < 2:
            continue
        files = rule_for(topic)
        known = f" It is a rule already ({', '.join(files[:3])}), so it was not followed." if files else " No rule says it yet: `areas.py learn`." if TOPICS[topic][1] else ""
        lines.append((f"{topic}: {'once' if len(mine) == 1 else f'{len(mine)} times'} in this job, {len(all_)} times in {days} days, such as {', '.join(short(x) for _, x in mine[-2:])}.{known}", TOPICS[topic][2]))
    return lines + list(commands(calls)), rest


def main(a):
    sys.stdout.reconfigure(encoding="utf-8")
    if "-h" in a or "--help" in a:
        print(__doc__)
        return 0
    days = int(a[a.index("--days") + 1]) if "--days" in a else 14
    names = [x for i, x in enumerate(a) if not x.startswith("--") and (i == 0 or a[i - 1] != "--days")]
    session = names[0] if names else os.environ.get("CLAUDE_CODE_SESSION_ID", "")
    found = glob.glob(os.path.join(job_time.RECORDS, f"{session}*.jsonl")) if session else []
    if len(found) != 1:
        sys.exit(f"{len(found)} sessions start with \"{session}\". See: job_time.py list")
    lines, rest = report([found[0], *sorted(glob.glob(os.path.join(found[0][:-6], "subagents", "*.jsonl")))], days)
    for i, (what, ends) in enumerate(lines, 1):
        print(f"{i}. {what}\n   → {ends}")
    if not lines:
        print("nothing repeated")
    if rest:
        print("Other corrections of this job. Do two of them mean the same? Then that is a repeat too:\n" + "\n".join("  " + short(x) for x in rest[-10:]))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))

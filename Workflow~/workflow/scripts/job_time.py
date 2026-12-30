"""
job_time.py - where the time of a job went, from this computer's own Claude Code records and the AI Console's log.
Reads only, sends nothing anywhere. Keeps counts, times and command names, never text of the conversation.

  python .claude/workflow/scripts/job_time.py <command> ...

  this [screens]                              the session you are in, so far
  list                                        this project's sessions, newest last
  job SESSION NAME [screens] [from..to]       keeps that job in Logs/JobTimes.json and compares all kept jobs
  phases SESSION "name=from..to" ...          the clock of each phase of a job, and what everybody did in it
  again                                       works out every kept job again

SESSION is the first letters of its id. from..to is in UTC, 2026-01-31T09:30..2026-01-31T14:00, several with a comma: for a session
with more than one job. Without screens there is no "per screen".

HOW TO READ IT. Tell the person the whole time first: started, ended, work and the hours nobody worked. Per screen only after that.
  clock_min = work_min + person_min. person_min is waiting for the person: answers, breaks, the night.
  model_min the main session thinks and writes, unity_min it waits for Unity, tools_min other commands, agents_min it waits for its agents
  or its own background commands. all_workers_min adds everybody's work, as if one had done it alone; did_* splits it:
  think, test (the running game, with its queue), background (long runs by themselves, mostly tests), build (compile, build, pictures, with
  the queue), look (reads and compares pictures), files (other commands), review (all that outside reviewers do).
  UNITY queue_min: how long requests waited for their turn, and why. run_min: how long Unity worked.
"""
import collections, datetime, glob, json, os, re, sys
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))
RECORDS = os.path.join(os.environ.get("CLAUDE_CONFIG_DIR") or os.path.join(os.path.expanduser("~"), ".claude"), "projects", re.sub(r"[^A-Za-z0-9]", "-", ROOT))
KEPT = os.path.join(ROOT, "Logs", "JobTimes.json"); HISTORY = os.path.join(ROOT, "Logs", "AIConsole", "history.jsonl")
UNITY = re.compile(r"AIConsole|unity_bridge|Unity\.exe|aic\.sh|FINISHED|lease|\bsleep\b|(again|poll|wait|play)\.sh|scripts[\\/]+unity\.py")
MISSING = re.compile(r"can't open file|No such file or directory|is not recognized|ERROR: (about is one of|no kind)")      # it ran, and nothing came of it
seconds = lambda t: datetime.datetime.fromisoformat(t.replace("Z", "+00:00")).timestamp()


def read(file, spans=((0, 9e12),)):
    """One record file: tokens, calls (each once) and the timeline."""
    usage, calls, marks, users, peak, compacted = {}, {}, [], 0, 0, 0
    for line in open(file, encoding="utf8", errors="replace"):
        try: d = json.loads(line)
        except ValueError: continue
        kind = d.get("type")
        if kind not in ("assistant", "user") or not d.get("timestamp"): continue
        t = seconds(d["timestamp"])
        if not any(lo <= t <= hi for lo, hi in spans): continue
        m = d.get("message") or {}; c = m.get("content")
        blocks = [b for b in c if isinstance(b, dict)] if isinstance(c, list) else []
        if kind == "assistant":
            if m.get("usage"):
                usage[m["id"]] = u = m["usage"]; peak = max(peak, sum(u.get(k) or 0 for k in ("input_tokens", "cache_creation_input_tokens", "cache_read_input_tokens")))
            for b in blocks:
                if b.get("type") == "tool_use" and b["id"] not in calls: calls[b["id"]] = {"name": b["name"], "in": b["input"], "t": t, "end": None, "bad": False, "lost": False}
            marks.append((t, "model"))
        else:
            answers = [b for b in blocks if b.get("type") == "tool_result"]
            for b in answers:
                k = calls.get(b.get("tool_use_id"))
                if k and k["end"] is None: k["end"], k["bad"], k["lost"] = t, bool(b.get("is_error")), bool(MISSING.search(json.dumps(b.get("content"))[:4000]))
            text = c if isinstance(c, str) else " ".join(b.get("text", "") for b in blocks if b.get("type") == "text")
            if answers: marks.append((t, "answer"))
            elif "<task-notification>" in text: marks.append((t, "agents"))
            elif text.startswith("This session is being continued"): compacted += 1; marks.append((t, "model"))
            elif text.strip() and not d.get("isMeta"):
                marks.append((t, "person"))
                if not text.startswith("<") or text.startswith(("<pasted", "<command-message")): users += 1
    if marks: marks += [(lo, "person") for lo, _ in spans[1:] if lo > min(marks)[0]]      # what lies between two windows is another job: never work of this one
    return {"usage": usage, "calls": list(calls.values()), "marks": sorted(marks), "users": users, "peak": peak, "compacted": compacted}


def cause(call):
    if call["name"] == "AskUserQuestion": return "person"
    if call["name"] in ("Bash", "PowerShell") and UNITY.search(json.dumps(call["in"])): return "unity"
    return "tools"


def split(r, others=()):
    """Minutes by cause. A wait for the person during which an agent worked (others = the moments of the agents) is a wait for the agents. A moment with several open calls belongs to Unity first, then the person, then other tools."""
    out = collections.Counter(); events = [(t, 0, kind) for t, kind in r["marks"]]
    for c in r["calls"]:
        if c["end"]: events += [(c["t"], 1, cause(c)), (c["end"], -1, cause(c))]
    events.sort(key=lambda e: (e[0], e[1])); open_ = collections.Counter()
    for (t, n, what), (after, _, nxt) in zip(events, events[1:]):
        if n: open_[what] += n
        busy = next((k for k in ("unity", "person", "tools") if open_[k] > 0), None)
        if after > t and not busy and nxt == "person" and after - t <= 3600 and any(t < o < after for o in others): out["agents"] += after - t
        elif after > t: out[busy or ("person" if nxt == "agents" and after - t > 3600 else nxt if nxt in ("person", "agents") else "model")] += after - t
    return {k: round(out[k] / 60) for k in ("model", "unity", "tools", "agents", "person")}


TEST = re.compile(r"play-?test|FINISHED|Tests?/|unity\.py[\"' ]+(tests|until)|lease|report\.txt|(again|poll|play)\.sh|[\"'\\n ]play[\"'\\n ]")
LOOK = re.compile(r"\.(png|jpg)\"|compare|measure\.py|PIL")


def did(r, review=False, others=()):
    """Minutes of one worker by what it did. Waiting for the person or for other workers is left out;
    a wait in which no other worker did anything is its own background command, mostly a long test."""
    out = collections.Counter(); events = [(t, 0, kind) for t, kind in r["marks"]]
    for c in r["calls"]:
        if not c["end"] or cause(c) == "person": continue
        x = json.dumps(c["in"]); what = ("test" if TEST.search(x) else "build") if cause(c) == "unity" else "look" if LOOK.search(x) else "files"
        events += [(c["t"], 1, what), (c["end"], -1, what)]
    asked = [(c["t"], c["end"]) for c in r["calls"] if c["end"] and cause(c) == "person"]
    events.sort(key=lambda e: (e[0], e[1])); open_ = collections.Counter()
    for (t, n, what), (after, _, nxt) in zip(events, events[1:]):
        if n: open_[what] += n
        busy = next((k for k in ("test", "build", "look", "files") if open_[k] > 0), None)
        if after <= t or (not busy and (nxt in ("person", "agents") or any(a <= t < b for a, b in asked))):
            if after > t and nxt == "agents" and after - t <= 3600 and not any(t < o < after for o in others): out["background"] += after - t
            continue
        out["review" if review else busy or "think"] += after - t
    return out


def console(names, began, ended):
    """What Unity did for this job's agents."""
    if not os.path.exists(HISTORY): return {}
    rows = []
    for line in open(HISTORY, encoding="utf8", errors="replace"):
        try: d = json.loads(line)
        except ValueError: continue
        if d.get("agent") in names and began <= seconds(d["t"]) <= ended + 600: rows.append(d)
    out = {"requests": len(rows), "failed_commands": sum(d.get("failed", 0) for d in rows)}
    rows = [d for d in rows if "cmds" in d]
    if not rows: return out
    why, did, runs, spent = collections.Counter(), collections.Counter(), collections.Counter(), collections.Counter()
    for d in rows:
        for w in d.get("waited_for") or []: why[w["why"]] += w["s"]
        for w in d.get("worked_on") or []: did[w["why"]] += w["s"]
        for c in d["cmds"]: word = " ".join(c["c"].split()[:2 if c["c"].startswith("run ") else 1]); runs[word] += 1; spent[word] += c["s"]
    whole = lambda c: {k: round(v / 60, 1) for k, v in c.most_common() if v >= 60}
    builds = {k: v for k, v in runs.items() if ".build" in k}
    return {**out, "queue_min": round(sum(d["wait_s"] for d in rows) / 60), "queue_why": whole(why), "run_min": round(sum(d["run_s"] for d in rows) / 60), "run_why": whole(did),
            "refreshes": runs["refresh"], "plays": runs["play"], "builds": sum(builds.values()), "most_built": dict(collections.Counter(builds).most_common(5)), "slowest_commands": whole(spent)}


LIBRARY = re.compile(r"lib\.py[\"' ]+(best|index|show|learn|remember)|\$L\W+(best|index|show|learn)")


def looked_up(calls):
    """Looks into the library that gave something. One from the wrong folder is none."""
    return sum(bool(LIBRARY.search(json.dumps(c["in"]))) and not c["bad"] and not c["lost"] for c in calls)


def job(session, name, screens=None, window=None):
    found = glob.glob(os.path.join(RECORDS, session + "*.jsonl"))
    if len(found) != 1: sys.exit(f"{len(found)} sessions start with {session}. See: list")
    spans = [[seconds(x + ":00Z") for x in w.split("..")] for w in window.split(",")] if window else [(0, 9e12)]
    main, agents = read(found[0], spans), [(f, read(f, spans)) for f in sorted(glob.glob(os.path.join(found[0][:-6], "subagents", "*.jsonl")))]; agents = [(f, a) for f, a in agents if a["marks"]]
    every = [main] + [a for _, a in agents]; calls = [c for r in every for c in r["calls"]]
    total = lambda *keys: sum(u.get(k) or 0 for r in every for u in r["usage"].values() for k in keys)
    text = [json.dumps(c["in"], ensure_ascii=False) for c in calls]; blob = "\n".join(text); uses = lambda p: sum(bool(re.search(p, x)) for x in text)
    now, side = split(main, [t for _, a in agents for t, _ in a["marks"]]), collections.Counter()
    for _, a in agents: side.update(split(a))
    kinds, acts = collections.Counter(), did(main, others=[t for _, a in agents for t, _ in a["marks"]])
    for f, a in agents:
        meta = f[:-6] + ".meta.json"; kind = json.load(open(meta, encoding="utf8")).get("agentType", "?") if os.path.exists(meta) else "?"
        kinds[kind] += 1; acts.update(did(a, "reviewer" in kind))
    known = {json.loads(l).get("agent") for l in open(HISTORY, encoding="utf8", errors="replace") if l.startswith("{") and l.rstrip().endswith("}")} if os.path.exists(HISTORY) else set()
    times = [t for r in every for t, _ in r["marks"]]
    clock = lambda t: datetime.datetime.fromtimestamp(t).strftime("%d %b %H:%M")
    if not times: sys.exit("nothing happened in " + str(window))
    out = {"name": name, "session": os.path.basename(found[0])[:8], "screens": screens, "window": window, "started": clock(min(times)), "ended": clock(max(times)),
           "all_workers_min": round(sum(acts.values()) / 60), **{"did_" + k: round(acts[k] / 60) for k in ("think", "test", "background", "build", "look", "files", "review")},
           "clock_min": sum(now.values()), "work_min": sum(now.values()) - now["person"], **{k + "_min": v for k, v in now.items()},
           "agents": len(agents), "agent_model_min": side["model"], "agent_unity_min": side["unity"], "agent_tools_min": side["tools"],
           "steps": sum(len(r["usage"]) for r in every), "read_new": total("cache_creation_input_tokens", "input_tokens"), "read_again": total("cache_read_input_tokens"), "written": total("output_tokens"),
           "biggest_memory": main["peak"], "compacted": main["compacted"], "calls": len(calls), "calls_failed": sum(c["bad"] for c in calls),
           "wait_calls": uses(r"\bsleep\b|(again|poll|wait)\.sh"), "one_wait_calls": uses(r"scripts[\\/]+unity\.py"), "pictures_read": sum(c["name"] == "Read" and str(c["in"].get("file_path", "")).lower().endswith((".png", ".jpg")) for c in calls), "your_messages": main["users"],
           "kit": {"skills": dict(collections.Counter(c["in"].get("skill") for c in calls if c["name"] == "Skill")), "agents": dict(kinds), "rules_read": uses(r"\.claude[\\/]+workflow"),
                   "library": looked_up(calls), "built_from_page": uses(r"run (ui|motion|fx)\.build"), "ratings": uses(r"team_log\.py[\"' ]+add")},
           "unity": console({a for a in known if a and a in blob}, min(times), max(times))}
    if screens:
        for k in ("clock_min", "work_min", "all_workers_min", "read_new", "written", "steps", "read_again"): out[k + "_per_screen"] = round(out[k] / screens, 1 if out[k] / screens < 100 else None)
    return out


def table(jobs):
    show = lambda v: "-" if v is None or v == {} else f"{v:,}" if isinstance(v, (int, float)) else ", ".join(f"{k} {n}" for k, n in v.items()) if isinstance(v, dict) else str(v)
    keys = [k for k in max(jobs, key=len, default={}) if k not in ("name", "session", "window", "kit", "unity")]
    print("".ljust(24) + "".join(j["name"][:18].rjust(20) for j in jobs))
    for k in keys: print(k.ljust(24) + "".join(show(j.get(k)).rjust(20) for j in jobs))
    for part in ("kit", "unity"):
        print("\n" + part.upper())
        for j in jobs: print(" ", j["name"]); [print("     ", k.ljust(18), show(v)) for k, v in j[part].items()]


def main(a):
    sys.stdout.reconfigure(encoding="utf8")
    if not a: return print(__doc__)
    if a[0] == "list":
        for f in sorted(glob.glob(os.path.join(RECORDS, "*.jsonl")), key=os.path.getmtime):
            r = read(f); s = split(r); print(f"{os.path.basename(f)[:8]}  {datetime.datetime.fromtimestamp(os.path.getmtime(f)):%Y-%m-%d %H:%M}  {sum(s.values()) - s['person']:4} min of work  {len(r['usage']):5} steps  {sum(u.get('output_tokens') or 0 for u in r['usage'].values()) // 1000:4}k written")
        return
    if a[0] == "this":
        session = os.environ.get("CLAUDE_CODE_SESSION_ID") or sys.exit("not inside a Claude Code session: use list and job")
        return table([job(session, "this session", int(a[1]) if len(a) > 1 else None)])
    if a[0] == "phases" and len(a) > 2:
        rows = [job(a[1], *(lambda n, w: (n, None, w))(*x.split("=", 1))) for x in a[2:]]
        shown = ("clock_min", "work_min", "person_min", "agents", "all_workers_min", "did_think", "did_test", "did_background", "did_build", "did_look", "did_files", "did_review")
        print("phase".ljust(34) + "started".rjust(13) + "ended".rjust(13) + "".join(k.replace("_min", "").replace("did_", "").replace("all_workers", "all")[:7].rjust(9) for k in shown))
        for j in rows: print(j["name"][:33].ljust(34) + j["started"].rjust(13) + j["ended"].rjust(13) + "".join(str(j[k]).rjust(9) for k in shown))
        return
    jobs = json.load(open(KEPT, encoding="utf8")) if os.path.exists(KEPT) else []
    if a[0] == "again": jobs = [job(j["session"], j["name"], j.get("screens"), j.get("window")) for j in jobs]
    elif a[0] == "job" and len(a) > 2:
        window = next((x for x in a[3:] if ".." in x), None); screens = next((int(x) for x in a[3:] if x.isdigit() and int(x)), None)
        new = job(a[1], a[2], screens, window); jobs = [j for j in jobs if (j["session"], j.get("window")) != (new["session"], new["window"])] + [new]
    else: sys.exit("unknown command. Run it without arguments for the help.")
    os.makedirs(os.path.dirname(KEPT), exist_ok=True)
    json.dump(jobs, open(KEPT, "w", encoding="utf8"), indent=1, ensure_ascii=False)
    if jobs: table(jobs)


if __name__ == "__main__":
    main(sys.argv[1:])

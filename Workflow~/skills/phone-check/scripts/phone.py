"""Measures the game on a real Android phone over USB. Needs nothing in the game and changes no setting or file on the phone.

  python phone.py info                              the phone, the app and what is missing
  python phone.py record <folder> [--seconds 180]   records frames and the game's log until the time is over or "stop" is used.
                                                    Start it BEFORE the person plays: many phones keep no log for later.
                                                    --restart closes and opens the game first, to see its first use of everything.
                                                    Progress the game has not saved is lost: ask the person first
  python phone.py stop <folder>                     ends a recording early
  python phone.py report <folder> [--target 60]     smoothness, slowest frames, each marked effect, errors, memory, heat
                                                    --against <folder> compares with an earlier recording
  python phone.py shot <file.png>                   a picture of the phone's screen

--app com.company.game (default: the Android id in ProjectSettings) · --phone <serial> when more than one is connected.
Marks: a line the game logs as "[Check] <name>" when an effect starts gets its own row in the report. --mark changes the pattern.
"""
import argparse
import json
import math
import os
import re
import shutil
import statistics
import subprocess
import sys
import time
from pathlib import Path

ADB = []  # filled by find_adb
PENDING = 2 ** 63 - 1
MARK = r"\[(?:Check|Effect)\]\s*([^:|=]+)"
FREEZE = 1.0  # from here a gap is told apart: the picture stood still, or another app was in front
CLOSE = 45  # ms: how well a log line can be matched to a frame


def stop_with(text):
    sys.exit("ERROR: " + text)


def find_adb():
    if ADB:
        return
    exe = "adb.exe" if os.name == "nt" else "adb"
    places = [shutil.which("adb")] + [Path(os.environ[n]) / "platform-tools" / exe for n in ("ANDROID_HOME", "ANDROID_SDK_ROOT") if os.environ.get(n)]
    inside = "PlaybackEngines/AndroidPlayer/SDK/platform-tools/" + exe
    version = re.search(r"m_EditorVersion: (\S+)", read("ProjectSettings/ProjectVersion.txt"))
    for hub in (Path("C:/Program Files/Unity/Hub/Editor"), Path("/Applications/Unity/Hub/Editor"), Path.home() / "Unity/Hub/Editor"):
        editors = sorted(hub.glob("*"), reverse=True) if hub.is_dir() else []
        if version:  # this project's own Unity first
            editors.sort(key=lambda e: e.name != version.group(1))
        places += [p for e in editors for p in (e / "Editor/Data" / inside, e / inside)]
    for place in places:
        if place and Path(place).exists():
            ADB.append(str(place))
            return
    stop_with("adb not found. Add Android Build Support in Unity Hub, or put adb on the PATH.")


def read(path):
    path = Path(path)
    return path.read_text(encoding="utf8", errors="replace") if path.exists() else ""


def adb(*args, check=True, raw=False, timeout=30):
    try:
        r = subprocess.run([*ADB, *args], capture_output=True, timeout=timeout)
    except subprocess.TimeoutExpired:
        if check:
            stop_with("the phone did not answer: adb " + " ".join(args))
        return b"" if raw else ""
    if check and r.returncode:
        stop_with(f"adb {' '.join(args)}: {(r.stderr or r.stdout).decode('utf8', 'replace').strip()}")
    return r.stdout if raw else r.stdout.decode("utf8", "replace").replace("\r\n", "\n")


def connect(args):
    find_adb()
    found = [line.split() for line in adb("devices").splitlines()[1:] if line.strip()]
    ready = [d[0] for d in found if d[1] == "device"]
    if args.phone:
        ready = [d for d in ready if d == args.phone]
    if not ready:
        waiting = [d for d in found if d[1] == "unauthorized"]
        stop_with("the phone is connected but has not allowed this computer: unlock it and accept the USB debugging question." if waiting else
                  "no phone connected. Plug it in with a data cable and turn on USB debugging in its developer options.")
    if len(ready) > 1:
        stop_with("more than one phone is connected, choose with --phone: " + ", ".join(ready))
    ADB.extend(["-s", ready[0]])
    app = args.app
    if not app:
        settings = re.search(r"applicationIdentifier:\n((?:    .*\n)+)", read("ProjectSettings/ProjectSettings.asset").replace("\r\n", "\n"))
        android = re.search(r"Android: (\S+)", settings.group(1)) if settings else None
        app = android.group(1) if android else stop_with("which app? Run this in the Unity project's folder, or give --app com.company.game")
    if not re.fullmatch(r"[\w.]+", app):
        stop_with("not an app id: " + app)
    return app


def phone_facts(app):
    get = lambda name: adb("shell", "getprop", name).strip()
    memory = re.search(r"MemTotal:\s+(\d+)", adb("shell", "cat", "/proc/meminfo"))
    package = adb("shell", "dumpsys", "package", app, check=False)
    version = re.search(r"versionName=(\S+)", package)
    return {
        "phone": f"{get('ro.product.manufacturer')} {get('ro.product.model')}", "android": get("ro.build.version.release"), "chip": get("ro.soc.model") or get("ro.board.platform"),
        "memory_gb": round(int(memory.group(1)) / 1024 ** 2, 1) if memory else None, "screen": adb("shell", "wm", "size").strip().split(":")[-1].strip(),
        "app": app, "installed": version.group(1) if version else None, "development_build": "DEBUGGABLE" in package if version else None}


def running(app):
    return adb("shell", "pidof", app, check=False).strip()


def heat():
    found = re.search(r"temperature: (\d+)", adb("shell", "dumpsys", "battery", check=False))
    return int(found.group(1)) / 10 if found else None


def memory(app):
    found = re.search(r"TOTAL(?: PSS:)?\s+(\d+)", adb("shell", "dumpsys", "meminfo", app, check=False))
    return round(int(found.group(1)) / 1024) if found else None


def frames_of(layer):
    """(screen refresh in ns, the times the layer's last frames were shown, the phone's own date in s). The phone remembers 127 frames."""
    lines = adb("shell", f"dumpsys SurfaceFlinger --latency '{layer}'; echo; echo date $(date +%s.%N)", check=False).split("\n")
    if not lines[0].strip().isdigit():
        return 0, [], None
    shown = [int(p[1]) for p in (line.split() for line in lines[1:]) if len(p) == 3 and p[1].isdigit()]
    date = next((re.fullmatch(r"date (\d+\.\d{3,})", line.strip()) for line in lines if line.startswith("date ")), None)
    return int(lines[0]), [t for t in shown if 0 < t < PENDING], float(date.group(1)) if date else None


def screen_of(name):
    """The app/activity in a surface's or window's name. None when it has none."""
    found = re.search(r"([A-Za-z]\w*(?:\.\w+)+)/([\w.$]+)", name or "")
    return found and found.group(1) + "/" + (found.group(1) if found.group(2).startswith(".") else "") + found.group(2)


def in_front(screen):
    """Whether the game's own screen has the person's attention: not an ad, the notification shade or another app. None when the phone doesn't say."""
    windows = [w for w in re.findall(r"mCurrentFocus=(.*)", adb("shell", "dumpsys window | grep mCurrentFocus", check=False)) if w.strip() not in ("", "null")]
    return any(screen_of(w) == screen for w in windows) if windows else None


def start_screen(app):
    """The app/activity the phone starts, or None."""
    line = adb("shell", "cmd", "package", "resolve-activity", "--brief", "-c", "android.intent.category.LAUNCHER", app, check=False).strip().split("\n")[-1].strip()
    return line if "/" in line else None


def game_layer(app, screen=None):
    """The surface the game draws on. Once known, only surfaces of the same screen count: an ad draws on its own."""
    found = []
    for line in adb("shell", "dumpsys", "SurfaceFlinger", "--list", check=False).splitlines():
        name = re.sub(r"^RequestedLayerState\{(.*?)(?: parentId=.*)?\}?$", r"\1", line.strip())
        its = screen_of(name)
        if not its or not its.startswith(app + "/") or "'" in name or "Background" in name or "Bounds" in name or screen and its != screen:
            continue
        frames = frames_of(name)[1]
        if frames:
            found.append(("unity" in its.lower(), "SurfaceView" in name, frames[-1], name))
    if not found:
        return None
    if not screen and not any(f[0] for f in found):  # no screen is called Unity: the one the phone starts is the best guess
        first = start_screen(app)
        found = [f for f in found if screen_of(f[3]) == (first and screen_of(first))] or found
    return max(found)[3]


def info(args):
    app = connect(args)
    facts = phone_facts(app)
    print(json.dumps({**facts, "running": bool(running(app)), "heat": heat()}, indent=1, ensure_ascii=False))
    if not facts["installed"]:
        print(f"{app} is not installed on this phone")
    elif not facts["development_build"]:
        print("not a development build: frame times are right, but the game may write no log lines")


def record(args):
    app = connect(args)
    folder = args.folder
    if (folder / "frames.txt").exists():
        stop_with(f"{folder} already holds a recording. Use a new folder, so earlier numbers stay.")
    facts = phone_facts(app)
    if not facts["installed"]:
        stop_with(f"{app} is not installed on this phone")
    folder.mkdir(parents=True, exist_ok=True)
    with open(folder / "log.txt", "wb") as log:
        logging = subprocess.Popen([*ADB, "logcat", "-v", "epoch", "-v", "usec", "-T", "1", "Unity:V", "AndroidRuntime:E", "CRASH:E", "DEBUG:F", "libc:F", "*:S"], stdout=log, stderr=subprocess.DEVNULL)
        try:
            if args.restart:
                adb("shell", "am", "force-stop", app)
                start = start_screen(app)
                if not start:
                    stop_with(f"can't find how {app} is started. Open it by hand and record without --restart.")
                adb("shell", "am", "start", "-n", start)
            print(f"recording {app} on {facts['phone']}: play now", flush=True)
            facts.update(watch(app, folder, args.seconds, args.restart))
        finally:
            logging.terminate()
            logging.wait()
    facts["memory_end_mb"], facts["heat_end"] = memory(app), heat()
    (folder / "info.json").write_text(json.dumps(facts, indent=1, ensure_ascii=False), encoding="utf8")
    if not facts["frames"]:
        stop_with("no frames were seen. Was the game open and on the screen? This phone may also hide its frame times.")
    print(f"{facts['frames']} frames saved in {folder}. Now: phone.py report {folder}")


def connected():
    return adb("get-state", check=False).strip() == "device"


def watch(app, folder, seconds, from_start):
    """Writes every frame's time to frames.txt. Holes it can explain are noted by the frame they come after."""
    facts = {"heat_start": heat(), "memory_start_mb": memory(app) if running(app) else None, "refresh": 0, "frames": 0, "closed": 0, "unplugged": False, "still_at_end": 0, "lost_after": [], "away_after": [], "pids": [], "clock": None, "began": None}
    end, layer, screen, last, asked, front = time.time() + seconds, None, None, 0, 0, None
    pid, stopper, fresh = running(app), folder / "stop", time.time()
    with open(folder / "frames.txt", "w", encoding="utf8") as out:
        while time.time() < end and not stopper.exists():
            began = time.time()
            for p in pid.split():
                if p not in facts["pids"]:
                    facts["pids"].append(p)
            refresh, shown, date = frames_of(layer) if layer else (0, [], None)
            new = sorted({t for t in shown if t > last})
            facts["began"] = facts["began"] or date
            if new:
                # Every remembered frame is new: some were pushed out before they were read, so what lies before them is unknown.
                if last and len(shown) >= 120 and len(new) == len(set(shown)):
                    facts["lost_after"].append(last)
                out.writelines(f"{t}\n" for t in new)
                out.flush()
                last, fresh, front, facts["frames"] = new[-1], began, True, facts["frames"] + len(new)
                facts["refresh"] = min(facts["refresh"] or refresh, refresh)  # some screens slow down when little happens
                if date:  # the frames and the log use different clocks. The newest frame is never later than now, so the smallest difference is the true one
                    facts["clock"] = min(facts["clock"] or 1e18, date - last / 1e9)
            elif pid:
                front = in_front(screen) if screen else None
                if last and front is False and last not in facts["away_after"]:
                    facts["away_after"].append(last)
                layer = game_layer(app, screen) or layer  # not drawing yet, or on a new surface
                screen = screen or screen_of(layer)
            if began - asked > 5 or not new:
                asked, now = began, running(app)
                if pid and not now and not connected():
                    facts["unplugged"] = True
                    break
                facts["closed"] += bool(pid) and not now
                pid = now
            time.sleep(max(0, .5 - (time.time() - began)))
    # Without a next frame a hang leaves no gap, so it is written down here.
    if facts["began"] and facts["clock"]:
        facts["began"] = facts["began"] - facts["clock"] if not from_start else None  # on the frames' clock
    if last and pid and front is not False and not facts["unplugged"]:
        facts["still_at_end"] = round(time.time() - fresh, 1)
    return facts


def stop(args):
    if not (args.folder / "frames.txt").exists():
        stop_with(f"{args.folder} has no recording")
    (args.folder / "stop").write_text("", encoding="utf8")
    print("stopping")


def shot(args):
    connect(args)
    args.file.write_bytes(adb("exec-out", "screencap", "-p", raw=True))
    print(args.file)


# ---------------------------------------------------------------- the report
def gaps_of(times, facts):
    """(start in s, length in s) between frames, without the holes that are not the game's: other apps in front, and frames this tool missed."""
    skip = set(facts.get("away_after", [])) | set(facts.get("lost_after", []))
    gaps = [(a / 1e9, (b - a) / 1e9) for a, b in zip(times, times[1:]) if a not in skip]
    if facts.get("still_at_end", 0) >= FREEZE:
        gaps.append((times[-1] / 1e9, facts["still_at_end"]))
    return gaps


def limits(target, refresh):
    """From which length a frame is late, a hitch, a big hitch. A screen shows frames only at whole refreshes, so every limit lies between two of them."""
    rate = 1e9 / refresh if refresh else 60
    late = (math.ceil(rate / target - .1) + .5) / rate
    return late, max(.047, 2.4 / target), max(.096, 3.6 / target)


def measure(gaps, limit):
    """What the player felt: frames per second, and how many frames came too late. A freeze counts as what it is."""
    if not gaps:
        return None
    lengths = [g for _, g in gaps]
    return {"fps": len(gaps) / sum(lengths), "seconds": sum(lengths), "frames": len(gaps), "late": sum(g > limit[0] for g in lengths), "worst_ms": max(lengths) * 1000,
            "hitches": sum(g > limit[1] for g in lengths), "big": sum(g > limit[2] for g in lengths), "usual_ms": statistics.median(lengths) * 1000, "freezes": [(when, g) for when, g in gaps if g >= FREEZE]}


def log_entries(folder, facts):
    """Each thing the game logged once, as (time on the frames' clock, level, first line). Its stack is part of the same entry."""
    pids, clock, before = set(facts.get("pids") or []), facts.get("clock") or 0, None
    for line in read(folder / "log.txt").splitlines():
        found = re.match(r"\s*(\d+\.\d+)\s+(\d+)\s+\d+\s+([VDIWEF])\s+(\S+?)\s*: ?(.*)", line)
        if not found or not found.group(5).strip():
            continue
        when, pid, level, tag, text = found.groups()
        entry = (when, pid, tag)
        if entry == before:
            continue
        # A crash is written down by another process, which names the one that crashed.
        if pids and pid not in pids and not (tag == "DEBUG" and str(facts.get("app")) in text):
            continue
        before = entry
        yield float(when) - clock, level, text.strip()


def analyse(folder, target, pattern, after):
    if not (folder / "frames.txt").exists():
        stop_with(f"{folder} has no recording")
    facts = json.loads(read(folder / "info.json") or "{}")
    began = facts.get("began") if facts.get("clock") else None  # the phone still remembers frames from before the recording
    times = sorted({t for t in map(int, read(folder / "frames.txt").split()) if t / 1e9 >= (began or 0) - .05})
    if len(times) < 10:
        stop_with(f"{folder} has only {len(times)} frames")
    target = min(target, round(1e9 / facts["refresh"]) if facts.get("refresh") else target)
    limit = limits(target, facts.get("refresh"))
    start, end, marks, errors, logged = times[0] / 1e9, times[-1] / 1e9, {}, {}, 0
    for when, level, text in log_entries(folder, facts):
        logged += 1
        mark = re.search(pattern, text)
        if mark:
            marks.setdefault(mark.group(1 if mark.lastindex else 0).strip(), []).append(when)
        elif level in "EF" or re.match(r"\w*Exception\b", text):
            errors.setdefault(text[:160], []).append(when - start)
    gaps = gaps_of(times, facts)
    every = sorted((when, name) for name, all_ in marks.items() for when in all_)
    effects, unseen = {}, []
    for name, all_ in marks.items():
        # A gap counts when any of it lies in the effect's time: the frame an effect freezes on begins before it.
        runs = [measure([g for g in gaps if g[0] + g[1] > when - CLOSE / 1000 and g[0] < when + after], limit) for when in all_]
        seen = [r for r in runs if r]
        if len(seen) < len(runs):
            unseen.append(name)
        if seen:
            later = seen[1:]
            effects[name] = {"runs": len(seen), "fps": statistics.mean(r["fps"] for r in seen), "late": sum(r["late"] for r in seen) / len(seen), "first_worst": seen[0]["worst_ms"] if runs[0] else None, "later_worst": max((r["worst_ms"] for r in later), default=None)}
    near = lambda when, length: next((n for w, n in reversed(every) if w - CLOSE / 1000 < when + length and when - w < after), "")
    slow = sorted(((g, when) for when, g in gaps if g > limit[0]), reverse=True)[:10]
    parts = [(i * 30, m) for i in range(int((end - start) // 30) + 1) for m in [measure([g for g in gaps if start + 30 * i <= g[0] < start + 30 * (i + 1)], limit)] if m and m["seconds"] > 5]
    return {"facts": facts, "target": target, "limit": limit, "all": measure(gaps, limit), "effects": effects, "unseen": unseen, "slow": [(g * 1000, when - start, near(when, g)) for g, when in slow], "errors": errors, "parts": parts, "logged": logged, "begin": start,
            "away": sum((b - a) / 1e9 for a, b in zip(times, times[1:]) if a in set(facts.get("away_after", [])))}


def verdict(r):
    m, target = r["all"], r["target"]
    minutes, late = max(1, m["seconds"] / 60), m["late"] / m["frames"]
    if r["facts"].get("closed"):
        return f"THE GAME CLOSED {r['facts']['closed']} TIME(S)"
    if m["freezes"]:
        return f"THE PICTURE STOOD STILL {len(m['freezes'])} TIME(S), up to {m['worst_ms'] / 1000:.1f} s"
    if m["fps"] >= target * .95 and late < .01 and m["hitches"] <= minutes and m["big"] <= minutes / 3 + .7 and m["worst_ms"] < 250:
        return "SMOOTH"
    return "MOSTLY SMOOTH, with hitches" if m["fps"] >= target * .9 and late < .04 and m["big"] <= 3 * minutes else "NOT SMOOTH"


def report(args):
    r = analyse(args.folder, args.target, args.mark, args.after)
    f, m, before = r["facts"], r["all"], analyse(args.against, args.target, args.mark, args.after) if args.against else None
    say = lambda name, value, old: f"{name}: {value}" + (f"   (before: {old})" if before else "")
    b = before["all"] if before else m
    longer = [max(low, round(limit * 1000)) for low, limit in zip((50, 100), r["limit"][1:])]
    rate = lambda x, key: f"{x[key] / max(x['seconds'], 1) * 60:.1f}"
    lines = [f"# Phone check: {verdict(r)}", "", f"{f.get('phone')}, Android {f.get('android')}, {f.get('memory_gb')} GB, {f.get('chip')} · {f.get('app')} {f.get('installed')}{' (development build)' if f.get('development_build') else ''}", ""]
    lines += ["- " + t for t in (
        say("Frames per second", f"{m['fps']:.1f} of {r['target']}", f"{b['fps']:.1f}"),
        say("Late frames", f"{m['late']} of {m['frames']} ({m['late'] / m['frames']:.1%})", f"{b['late'] / b['frames']:.1%}"),
        say("Hitches", f"{m['hitches']} of {longer[0]} ms or more ({rate(m, 'hitches')} a minute), {m['big']} of {longer[1]} ms or more ({rate(m, 'big')} a minute), worst {m['worst_ms']:.0f} ms", f"{rate(b, 'hitches')} and {rate(b, 'big')} a minute, worst {b['worst_ms']:.0f} ms"),
        say("Memory", f"{f.get('memory_start_mb')} MB at the start, {f.get('memory_end_mb')} MB at the end", f"{before['facts'].get('memory_end_mb') if before else ''} MB at the end"),
        say("Heat", f"{f.get('heat_start')} °C at the start, {f.get('heat_end')} °C at the end", f"{before['facts'].get('heat_end') if before else ''} °C at the end"),
        f"Measured: {m['seconds']:.0f} s of play" + (f". Left out: {r['away']:.0f} s with another app or an ad in front" if r["away"] else ""))]
    if m["freezes"]:
        lines.append("- **Stood still:** " + ", ".join(f"{g:.1f} s at {when - r['begin']:.0f} s" for when, g in m["freezes"][:10]) + ". A loading screen without movement, or a game that only draws when something changes, looks the same: ask the person what they saw.")
    if m["usual_ms"] - 1000 / r["target"] > 4:
        lines.append(f"- **The usual frame takes {m['usual_ms']:.1f} ms, so the game runs at about {1000 / m['usual_ms']:.0f}, not {r['target']}.** Look for a frame rate limit first: `Application.targetFrameRate`, frame pacing, the phone's battery saver.")
    if r["effects"]:
        lines += ["", f"## Marked effects ({args.after} s after each start)", "", "| Effect | Times | FPS | Late frames each time | Worst, first time | Worst, later |", "|---|---|---|---|---|---|"]
        for name, e in sorted(r["effects"].items(), key=lambda kv: -max(kv[1]["first_worst"] or 0, kv[1]["later_worst"] or 0)):
            old = before["effects"].get(name) if before else None
            was = " (before %.1f)" % old["fps"] if old else ""
            later = "-" if e["later_worst"] is None else "%.0f ms" % e["later_worst"]
            first = "-" if e["first_worst"] is None else "%.0f ms" % e["first_worst"]
            lines.append(f"| {name} | {e['runs']} | {e['fps']:.1f}{was} | {e['late']:.1f} | {first} | {later} |")
        lines += ["", "Slow only the first time: something is loaded or prepared at that moment, so do it earlier. Slow every time: the effect itself costs too much."]
    if r["slow"]:
        lines += ["", "## Slowest frames", ""] + [f"- {ms:.0f} ms at {when:.1f} s" + (f", during {name}" if name else "") for ms, when, name in r["slow"]]
    if len(r["parts"]) > 2:
        lines += ["", "## Over time", "", ", ".join(f"{int(s)} s: {p['fps']:.0f}" for s, p in r["parts"]) + " FPS. Falling steadily means heat or a leak."]
    lines += ["", f"## Errors in the log: {len(r['errors'])}", ""] + [f"- {len(w)}× {t} (first at {w[0]:.0f} s)" for t, w in sorted(r["errors"].items(), key=lambda kv: -len(kv[1]))[:15]]
    doubts = []
    if not r["logged"]:
        doubts.append("The game wrote no log lines, so errors and marks could not be seen. Use a development build.")
    if r["unseen"]:
        doubts.append(f"No frames were seen for some starts of: {', '.join(r['unseen'])}. Those are not in the table.")
    if r["logged"] and not f.get("clock"):
        doubts.append("The phone's clock could not be read, so log lines may belong to other moments than shown.")
    if f.get("lost_after"):
        doubts.append(f"{len(f['lost_after'])} time(s) the phone answered too slowly and frames were missed. Those moments are left out; a hitch in them is not seen.")
    if f.get("closed"):
        doubts.append(f"The game closed {f['closed']} time(s) during the recording. If nobody closed it, it crashed.")
    if f.get("unplugged"):
        doubts.append("The phone was disconnected before the recording was over.")
    if before:
        for key, what in (("phone", "phones"), ("app", "apps"), ("development_build", "kinds of build")):
            if before["facts"].get(key) != f.get(key):
                doubts.append(f"The two recordings are from different {what} ({before['facts'].get(key)} and {f.get(key)}): the comparison proves nothing.")
    if f.get("refresh") and round(1e9 / f["refresh"]) < args.target:
        doubts.append(f"The phone's screen shows only {round(1e9 / f['refresh'])} frames a second, so that was the goal, not {args.target}.")
    if m["seconds"] < 60:
        doubts.append("Less than a minute of play: too short to say anything about heat or leaks.")
    lines += ["", "## Can this be trusted", ""] + (["- " + d for d in doubts] or ["- Nothing suspicious in the recording."])
    text = "\n".join(lines) + "\n"
    (args.folder / "report.md").write_text(text, encoding="utf8")
    print(text)


def main():
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf8")
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    commands = parser.add_subparsers(dest="command", required=True)
    for name, f in (("info", info), ("record", record), ("stop", stop), ("report", report), ("shot", shot)):
        p = commands.add_parser(name)
        p.set_defaults(run=f)
        p.add_argument("--app")
        p.add_argument("--phone")
        if name in ("record", "stop", "report"):
            p.add_argument("folder", type=Path)
        if name == "record":
            p.add_argument("--seconds", type=float, default=180)
            p.add_argument("--restart", action="store_true")
        if name == "report":
            p.add_argument("--target", type=int, default=60)
            p.add_argument("--against", type=Path)
            p.add_argument("--mark", default=MARK)
            p.add_argument("--after", type=float, default=1.5)
        if name == "shot":
            p.add_argument("file", type=Path)
    if len(sys.argv) == 1:
        parser.print_help()
        return
    args = parser.parse_args()
    args.run(args)


if __name__ == "__main__":
    main()

"""
unity.py - one wait instead of many: sends work to Unity, or watches a file, and ends once, with the result.

  python .claude/workflow/scripts/unity.py <command> ...

  send  AGENT CODE "command" ["command" ...]   one request to the AI Console; ends when it is answered
  until FILE TEXT                              ends when FILE is written after now and has TEXT in it (a regular expression)
  tests AGENT CODE [NAME ...]                  the shared test run: every registered game test, or the named ones, one after another
  tests --list                                 what is registered
  answer "BUTTON" [--remember]                 presses that button of the dialog Unity shows, once the person chose it.
                                               --remember: they said it may always be so. Asked while your command runs, it counts only for
                                               builds that agents start, and only for that kind (development or release)

AGENT and CODE are your AI Console name and session code, such as ui-4821 s7f3k.
Start it as a background command: you are told when it ends. Never ask in between, never send the same work twice.

It ends early, and says why, when a Unity dialog waits for an answer, Unity is closed, nothing happened for --quiet minutes
(10), or --limit minutes are over (60).  Ends with 0 = all fine, 1 = something failed, 2 = stopped early.

GAME TESTS are small files, one for each test, so that several builders can add theirs: .claude/workflow/game-tests/<name>.json
  {"run": "run shop.playtest", "report": "Logs/Tests/shop.txt"}
  "done": the text that ends the report ("FINISHED"), "bad": lines that count as a fault ("FAIL|EXCEPTION|STOPPED"),
  "before": ["run tutorial.prepare"]: what only this test needs, done before its game starts,
  "fresh": false when it may go on in the game the test before it left open. That saves a start.
_start.json, for all of them:  {"before": ["run save.backup"], "after": ["run save.restore"]}
Each test gets Play Mode for itself, and "after" always runs, also when the test fails.
"""
import argparse
import json
import pathlib
import re
import sys
import time

ROOT = pathlib.Path(__file__).resolve().parents[3]
TESTS = ROOT / ".claude/workflow/game-tests"
RENEW = 8 * 60  # a lease is at most 15 minutes


class Stopped(Exception):
    """The wait ended without the result."""


def console():
    """The AI Console's folder; the project can choose another one."""
    settings = ROOT / "ProjectSettings/UtilityToolsConsole.asset"
    found = re.search(r"^\s*aiFolder: (.+)$", settings.read_text(encoding="utf-8", errors="replace"), re.M) if settings.exists() else None
    return ROOT / (found[1].strip() if found else "Logs/AIConsole")


def read(path):
    for _ in range(20):
        try:
            return path.read_text(encoding="utf-8", errors="replace")
        except FileNotFoundError:
            return ""
        except OSError:  # Unity is writing it
            time.sleep(0.05)
    return ""


def changed(*paths):
    times = [0.0]
    for p in paths:
        try:
            times.append(p.stat().st_mtime)
        except OSError:
            pass
    return max(times)


def watch(done, signs, a, meanwhile=None):
    """Waits for done(). signs are files whose changes show that work goes on. meanwhile is called every few minutes."""
    folder, began = console(), time.time()
    signs = [folder / "session.jsonl", folder / "history.jsonl", *signs]
    closed = blocked = None
    called = began
    while True:
        result = done()
        if result is not None:
            return result
        now = time.time()
        status = read(folder / "status.txt")
        state = re.match(r"state=(\S+)", status)
        state = state[1] if state else ""
        blocked = (blocked or now) if state == "blocked" else None
        closed = (closed or now) if state == "closed" else None
        if blocked and now - blocked > 2:
            raise Stopped(question(status))
        if closed and now - closed > 30:
            raise Stopped("Unity is closed. Ask the person to open the project.")
        if now - max(began, changed(*signs)) > a.quiet * 60:
            raise Stopped(f"nothing happened for {a.quiet:g} minutes. Unity says: {status.splitlines()[0][:200] if status else 'nothing'}\nFind out why before you send anything again.")
        if now - began > a.limit * 60:
            raise Stopped(f"{a.limit:g} minutes are over and it still runs.")
        if meanwhile and now - called > RENEW:
            called = now
            meanwhile()
        time.sleep(0.25)


def question(status):
    """What to ask the person about an open dialog, with the offer to remember their answer."""
    part = lambda name: (re.search(rf'{name}="([^"]*)"', status) or ["", ""])[1]
    seen, buttons = int((re.search(r"seen=(\d+)", status) or [0, 1])[1]), part("buttons").replace("|", " | ")
    text = f"a Unity dialog waits for an answer. Ask the person which button: \"{part('dialog')}\": {part('text')}\n  Buttons: {buttons or 'none'}"
    if part("fix"):
        text += f"\n  It can be ended for good: {part('fix')}"
    if "write its label" not in status:
        return text + "\n  They must click it in Unity: agents may not answer dialogs in this project."
    if seen > 1 or "builds you start" in status:
        text += f"\n  It came {seen} times. Ask in the same question: \"May I always answer this so, for what I start?\" Never choose for them."
    return text + '\n  Then: python .claude/workflow/scripts/unity.py answer "<button>"   (and --remember, if they said always)'


def cmd_answer(a):
    folder = console()
    if not read(folder / "status.txt").startswith("state=blocked"):
        print("no dialog is open")
        return True
    since = time.time()
    part = folder / "dialog.txt.tmp"
    part.write_text(a.button + ("\nremember" if a.remember else "") + "\n", encoding="utf-8", newline="\n")
    part.replace(folder / "dialog.txt")
    result = folder / "dialog-result.txt"
    while time.time() - since < 20:
        if result.exists() and result.stat().st_mtime >= since - 1 and not (folder / "dialog.txt").exists():
            text = read(result)
            print(text.strip())
            return not text.startswith("pressed")
        time.sleep(0.2)
    print("Unity did not take the answer within 20 seconds")
    return True


def drop(agent, code, commands):
    """Puts a request in line. Returns its file and its answer's file."""
    folder = console()
    if not folder.exists():
        sys.exit(f"no {folder}: is the project open in Unity, with the AI Console on?")
    name = f"{agent}_{time.time_ns() // 1000}.txt"
    queue, answer = folder / "queue" / name, folder / "results" / name
    queue.parent.mkdir(exist_ok=True)
    part = queue.with_suffix(".tmp")
    part.write_text("\n".join([f"session {code}", *commands]) + "\n", encoding="utf-8", newline="\n")
    part.rename(queue)
    return queue, answer


def send(a, commands):
    queue, answer = drop(a.agent, a.code, commands)

    def done():
        text = read(answer)
        return text if text.startswith("state=done") else None

    try:
        return watch(done, [answer], a)
    except Stopped:
        if queue.exists():  # never taken: it must not run later, when nobody waits for it any more
            queue.unlink()
        raise


def short(text):
    return "\n".join(line[:600] for line in text.splitlines())


def failed(text):
    return re.search(r"^#\d+ .* -> failed", text, re.M) is not None


def cmd_send(a):
    text = send(a, a.commands)
    print(short(text))
    return failed(text)


def finished(path, pattern, since):
    """The file's text, once it was written after since and the pattern is in it."""
    def done():
        if changed(path) < since:
            return None
        text = read(path)
        return text if re.search(pattern, text) else None
    return done


def cmd_until(a):
    path = ROOT / a.file
    text = watch(finished(path, a.text, time.time()), [path], a)
    print("\n".join(line[:300] for line in text.splitlines()[-a.lines:]))
    return False


# ---------- the shared test run ----------

def registered(names):
    found = {p.stem: json.loads(p.read_text(encoding="utf-8")) for p in sorted(TESTS.glob("*.json")) if p.stem != "_start"} if TESTS.exists() else {}
    unknown = [n for n in names if n not in found]
    if unknown or not found:
        sys.exit(f"not registered: {', '.join(unknown)}" if unknown else f"no tests in {TESTS.relative_to(ROOT).as_posix()}/. How to add one: run this without arguments.")
    for name, t in found.items():
        if not t.get("run") or not t.get("report"):
            sys.exit(f"{name}.json needs \"run\" and \"report\"")
    return [(n, found[n]) for n in (names or found)]


def in_games(tests):
    """Tests that may share one started game, together."""
    games = []
    for name, t in tests:
        if games and t.get("fresh") is False and not t.get("before"):
            games[-1].append((name, t))
        else:
            games.append([(name, t)])
    return games


def faults(text):
    return "\n".join("    " + x[:300] for x in text.splitlines() if "-> failed" in x)


def open_game(a, commands):
    """Starts the game. Returns why it did not, or nothing."""
    text = send(a, [*commands, "play"])
    if "`play` again" in text:  # a script was saved while the game started
        text = send(a, ["play"])
    return faults(text)


def play_one(a, name, t):
    """Runs one test in the started game. Returns its line for the table and whether it passed."""
    since = time.time()
    text = send(a, ["lease renew 15", t["run"]])
    if f"{t['run']} -> failed" in text:
        return f"{name}: DID NOT START\n{faults(text)}", False
    report, began = ROOT / t["report"], time.time()
    renew = lambda: drop(a.agent, a.code, ["lease renew 15"])
    try:
        text = watch(finished(report, t.get("done", "FINISHED"), since), [report], a, renew)
    except Stopped as e:
        return f"{name}: DID NOT FINISH, {e}", False
    bad = [x.strip()[:300] for x in text.splitlines() if re.search(t.get("bad", "FAIL|EXCEPTION|STOPPED"), x)]
    head = f"{name}: {'FAILED' if bad else 'passed'}, {time.time() - began:.0f} s"
    return "\n".join([head, *(f"    {x}" for x in dict.fromkeys(bad))]), not bad


def cmd_tests(a):
    tests = registered(a.names)
    if a.list:
        for name, t in tests:
            print(f"{name}: {t['run']} -> {t['report']}{'' if t.get('fresh') is not False else ' (same game as the one before)'}")
        return False
    start = json.loads(read(TESTS / "_start.json") or "{}")
    lines, good, stopped = [], 0, None
    for game in in_games(tests):
        names = ", ".join(n for n, _ in game)
        try:
            # A test never runs outside the game: there it could touch the real save.
            why = open_game(a, [f"lease take 15 game tests: {names}"[:120], "refresh", *start.get("before", []), *game[0][1].get("before", [])])
            for name, t in game:
                line, passed = (f"{name}: DID NOT START\n{why}", False) if why else play_one(a, name, t)
                lines.append(line)
                good += passed
                print(line, flush=True)
        except Stopped as e:
            stopped = e
        try:
            send(a, ["stop", *start.get("after", []), "lease release"])
        except Stopped as e:
            stopped = stopped or e
        if stopped:
            break
    missing = len(tests) - len(lines)
    print(f"{good} of {len(tests)} passed" + (f", {missing} not run" if missing else ""))
    if stopped:
        raise stopped
    return good < len(tests)


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    if len(sys.argv) < 2:
        print(__doc__)
        return 0
    p = argparse.ArgumentParser(usage=__doc__)
    sub = p.add_subparsers(dest="command", required=True)
    s = sub.add_parser("send")
    u = sub.add_parser("until")
    t = sub.add_parser("tests")
    for c in (s, u, t):
        c.add_argument("--limit", type=float, default=60)
        c.add_argument("--quiet", type=float, default=10)
    for c, needed in ((s, None), (t, "?")):
        c.add_argument("agent", nargs=needed)
        c.add_argument("code", nargs=needed)
    s.add_argument("commands", nargs="+")
    u.add_argument("file")
    u.add_argument("text")
    u.add_argument("--lines", type=int, default=15)
    t.add_argument("names", nargs="*")
    t.add_argument("--list", action="store_true")
    r = sub.add_parser("answer")
    r.add_argument("button")
    r.add_argument("--remember", action="store_true")
    a = p.parse_args()
    if a.command == "tests" and not a.list and not a.code:
        sys.exit("tests needs your AI Console name and session code")
    try:
        return int(bool({"send": cmd_send, "until": cmd_until, "tests": cmd_tests, "answer": cmd_answer}[a.command](a)))
    except Stopped as e:
        print(f"STOPPED: {e}")
        return 2


if __name__ == "__main__":
    sys.exit(main())

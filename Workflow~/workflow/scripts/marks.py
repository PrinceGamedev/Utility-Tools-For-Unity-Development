"""
marks.py - what a person marks on a page or on the game's screen in Unity, and sends with one button.

  python .claude/workflow/scripts/marks.py <command> ...

  show PAGE                 puts the page on this computer only and says its address. The server stays up by itself
  wait PAGE|unity           ends when the person presses Send, with everything they marked. Start it as a background command
  list [PAGE|unity] [--all] the open marks of one, or of the whole project; --all also what is done
  answer PAGE|unity ID "what you did" [--open]     the person sees it beside their mark; --open: not done yet, a question
  stop PAGE                 ends the page's server

PAGE is an .html file. Loop: show → wait → do the work → answer each mark → wait again. Nobody has to type "read".
Nobody listens? Then the page says so, and the marks are kept for the next wait.

ONE FORMAT for both, in git with the project. A page's marks lie beside it as comments.json, Unity's in .claude/workflow/marks/unity.json:
  {"format": 1, "next": 4, "items": [{"id": 3 (never used twice), "number": 2 (what the person sees), "text", "box": [x, y, w, h], "parts": ["what is under it, best first"],
   "saved", "answer", "done", … where it was}], "old": [deleted ones that had an answer: what was asked for once is not lost]}
"""
import json
import os
import pathlib
import re
import subprocess
import sys
import threading
import time
import urllib.request
import zlib
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

HERE = pathlib.Path(__file__).resolve().parent
ROOT = pathlib.Path(os.environ.get("MARKS_ROOT") or HERE.parents[2])
UNITY = ROOT / ".claude/workflow/marks/unity.json"
IDLE = 12 * 3600  # a server nobody asked anything for so long ends
KEPT = 200        # old marks in one file
LOCK = threading.RLock()


def stop(text):
    sys.exit("ERROR: " + text)


class Place:
    """One page, or Unity: where its marks are, and the small files by which page and agent find each other."""
    def __init__(self, name):
        self.unity = name == "unity"
        self.page = None if self.unity else next((p.resolve() for p in (pathlib.Path(name), ROOT / name) if p.is_file()), None)
        if not self.unity and (not self.page or self.page.suffix.lower() not in (".html", ".htm")):
            stop(f"{name} is no .html file. Build the page first.")
        self.file = UNITY if self.unity else self.page.with_name("comments.json")
        self.name = "unity" if self.unity else f"{self.page.stem}-{zlib.crc32(str(self.page).lower().encode()):08x}"
        self.state = ROOT / "Logs/Marks"
        self.sent, self.waiting, self.port = (self.state / f"{self.name}.{end}" for end in ("sent", "waiting", "port"))

    def load(self):
        for _ in range(20):
            try:
                data = json.loads(self.file.read_text(encoding="utf-8-sig")) if self.file.exists() else {}
                return {"format": 1, "next": 1 + max([i.get("id", 0) for i in data.get("items", [])], default=0), "items": [], "old": [], **data}
            except (ValueError, OSError):  # being written right now
                time.sleep(.05)
        stop(f"{self.file} can't be read")

    def store(self, data):
        if not self.unity:  # Unity counts on each of its pictures
            for n, item in enumerate(data["items"], 1):
                item["number"] = n
        data["old"] = data["old"][-KEPT:]
        write(self.file, json.dumps(data, ensure_ascii=False, indent=1) + "\n")

    def listened(self):
        return self.waiting.exists() and time.time() - self.waiting.stat().st_mtime < 8


def write(path, text):
    path.parent.mkdir(parents=True, exist_ok=True)
    part = path.with_name(path.name + ".tmp")
    part.write_text(text, encoding="utf-8", newline="\n")
    for n in range(20):
        try:
            return os.replace(part, path)
        except PermissionError:  # somebody reads it
            time.sleep(.05)
    os.replace(part, path)


def change(place, d):
    """One change from the page. What the agent wrote is never overwritten by it."""
    with LOCK:
        data = place.load()
        if "remove" in d:
            gone = [i for i in data["items"] if i["id"] == d["remove"]]
            data["items"] = [i for i in data["items"] if i["id"] != d["remove"]]
            data["old"] += [i for i in gone if i.get("answer") and i.get("text")]
            place.store(data)
            return {"ok": True}
        new = {k: v for k, v in d["item"].items() if k not in ("answer", "done", "number")}
        new["saved"] = time.strftime("%Y-%m-%d %H:%M:%S")
        old = next((i for i in data["items"] if i["id"] == new.get("id")), None)
        if old:
            if old.get("done") and new.get("text", "") != old.get("text", ""):  # they wrote more under a finished one: it is open again
                old["done"] = False
            old.update(new)
        else:
            new["id"], data["next"] = data["next"], data["next"] + 1
            data["items"].append(new)
        place.store(data)
        return {"id": new["id"]}


# ---------------------------------------------------------------- the page's server
def serve(place, port):
    hosts, asked = {f"127.0.0.1:{port}", f"localhost:{port}"}, [time.time()]

    class Handler(BaseHTTPRequestHandler):
        def reply(self, code, body, kind="application/json"):
            body = body if isinstance(body, bytes) else (body if isinstance(body, str) else json.dumps(body, ensure_ascii=False)).encode()
            self.send_response(code)
            for name, value in (("Content-Type", kind + "; charset=utf-8"), ("Content-Length", str(len(body))), ("Cache-Control", "no-store")):
                self.send_header(name, value)
            self.end_headers()
            self.wfile.write(body)

        def do_GET(self):
            asked[0] = time.time()
            if self.headers.get("Host") not in hosts:  # only pages of this computer
                return self.reply(403, {})
            path = self.path.partition("?")[0]
            if path == "/":
                text, tag = place.page.read_text(encoding="utf-8", errors="replace"), '<script src="/marks.js"></script>'
                at = text.lower().rfind("</body>")
                return self.reply(200, text + tag if at < 0 else text[:at] + tag + text[at:], "text/html")
            if path == "/marks.js":
                return self.reply(200, (HERE.parent / "preview/marks.js").read_bytes(), "text/javascript")
            if path == "/comments":
                with LOCK:
                    return self.reply(200, {**place.load(), "page": place.name, "built": place.page.stat().st_mtime, "listening": place.listened()})
            self.reply(404, {})

        def do_POST(self):
            asked[0] = time.time()
            size, origin = int(self.headers.get("Content-Length") or 0), (self.headers.get("Origin") or "").replace("http://", "")
            if self.headers.get("Host") not in hosts or origin not in hosts or size > 200000:
                return self.reply(403, {})
            try:
                data = json.loads(self.rfile.read(size))
                if self.path == "/comments":
                    return self.reply(200, change(place, data))
                if self.path == "/send":
                    write(place.sent, json.dumps({"time": time.strftime("%H:%M:%S"), "answer": str(data.get("answer", ""))[:5000]}, ensure_ascii=False))
                    return self.reply(200, {"listening": place.listened()})
            except (ValueError, KeyError, TypeError, AttributeError):
                return self.reply(400, {})
            self.reply(404, {})

        def log_message(self, *_):
            pass

    class Server(ThreadingHTTPServer):
        allow_reuse_address = os.name != "nt"  # on Windows it would share the port with another program
        daemon_threads = True
    server = Server(("127.0.0.1", port), Handler)

    def end():
        while time.time() - asked[0] < IDLE:
            time.sleep(60)
        server.shutdown()
    threading.Thread(target=end, daemon=True).start()
    server.serve_forever()


def alive(place, port):
    try:
        with urllib.request.urlopen(f"http://127.0.0.1:{port}/comments", timeout=3) as answer:
            return json.loads(answer.read()).get("page") == place.name
    except (OSError, ValueError):
        return False


def address(place):
    """The page's address. Starts its server when it is not there, on the same port as before: a page that is still open goes on."""
    last = int(place.port.read_text()) if place.port.exists() else 0
    first = 8700 + zlib.crc32(place.name.encode()) % 900
    if last and alive(place, last):
        return f"http://localhost:{last}"
    place.state.mkdir(parents=True, exist_ok=True)
    for port in dict.fromkeys([last or first, *range(first, first + 8)]):
        flags = {"creationflags": 0x00000008 | 0x00000200} if os.name == "nt" else {"start_new_session": True}  # it lives on when this command ends
        command = [sys.executable, "-B", str(pathlib.Path(__file__).resolve()), "serve", str(place.page), str(port)]
        process = subprocess.Popen(command, stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, env={**os.environ, "MARKS_ROOT": str(ROOT)}, **flags)
        for _ in range(60):
            if alive(place, port):
                place.port.write_text(str(port))
                return f"http://localhost:{port}"
            if process.poll() is not None:
                break  # the port is taken
            time.sleep(.1)
    stop("no free port for the page's server")


# ---------------------------------------------------------------- the agent's side
def line(item):
    where = ", ".join(f"{k} {item[k]}" for k in ("version", "state", "moment", "shape", "scene", "picture", "row", "level", "t") if item.get(k) not in (None, ""))
    text = (item.get("text") or "(no words)").replace("\n", " / ")
    return f"  id {item['id']}, no. {item.get('number', '?')}{' [done]' if item.get('done') else ''}: {text}\n      [{where + ', ' if where else ''}area {' '.join(str(round(v)) for v in item.get('box', []))}] on: {', '.join(item.get('parts', [])[:6]) or '?'}" + (f"\n      answered: {item['answer']}" if item.get("answer") else "")


def shown(place, every=False):
    items = [i for i in place.load()["items"] if every or not i.get("done")]
    return "\n".join([f"{'all' if every else 'open'} marks: {len(items)}   ({place.file})", *map(line, items)])


def wait(place, limit):
    began = looked = time.time()
    place.state.mkdir(parents=True, exist_ok=True)
    if not place.unity:
        print(address(place), flush=True)
    try:
        while time.time() - began < limit * 60:
            place.waiting.write_text(str(os.getpid()))
            if place.sent.exists():
                time.sleep(.1)
                sent = json.loads(place.sent.read_text(encoding="utf-8"))
                place.sent.unlink()
                print(f"SENT at {sent.get('time')}")
                if sent.get("answer"):
                    print("Their answer to the versions:\n" + sent["answer"] + "\n(keep it: lib.py learn <page> \"<this answer>\")")
                print(shown(place) + "\nNow: do the work, `marks.py answer` for each, then `marks.py wait` again.")
                return 0
            if not place.unity and time.time() - looked > 10:
                looked = time.time()
                address(place)  # starts it again if it was ended
            time.sleep(1)
        print(f"nothing was sent in {limit:g} minutes. The marks are kept; wait again when they are back.")
        return 2
    finally:
        place.waiting.unlink(missing_ok=True)


def answer(place, number, text, still_open):
    data = place.load()
    item = next((i for i in data["items"] if i["id"] == number), None)
    if not item:
        stop(f"no mark with id {number}. There are: {', '.join(str(i['id']) for i in data['items']) or 'none'}")
    item["answer"], item["done"] = text, not still_open
    place.store(data)
    print(f"answered {number}. Open: {sum(not i.get('done') for i in data['items'])}")


def project_marks():
    """Every file with marks in this project, the older pages' too."""
    found = [UNITY] if UNITY.exists() else []
    for folder, names, files in os.walk(ROOT):
        names[:] = [n for n in names if n not in ("Library", "Temp", "Logs", "Assets", "Packages", "obj", "Builds", "node_modules") and not n.startswith(".")]
        if "comments.json" in files:
            found.append(pathlib.Path(folder) / "comments.json")
    return found


def everything(every):
    for file in project_marks():
        try:
            items = json.loads(file.read_text(encoding="utf-8-sig")).get("items", [])
        except (ValueError, AttributeError):
            continue
        items = [i for i in items if isinstance(i, dict) and "id" in i and (every or not i.get("done"))]
        if items:
            print(f"{file.relative_to(ROOT).as_posix()}: {len(items)}\n" + "\n".join(map(line, items)))


def main(a):
    sys.stdout.reconfigure(encoding="utf-8")
    if not a or a[0] in ("-h", "--help"):
        print(__doc__)
        return 0
    flags, a = {x for x in a if x.startswith("--")}, [x for x in a if not x.startswith("--")]
    if a[0] == "list" and len(a) == 1:
        everything("--all" in flags)
        return 0
    if len(a) < 2:
        stop("which page? Run it without arguments for the help.")
    place = Place(a[1])
    if a[0] == "list":
        print(shown(place, "--all" in flags))
    elif a[0] == "wait":
        return wait(place, float(a[2]) if len(a) > 2 else 600)
    elif a[0] == "answer" and len(a) > 3 and a[2].isdigit():
        answer(place, int(a[2]), a[3], "--open" in flags)
    elif a[0] in ("show", "serve", "stop") and not place.unity:
        if a[0] == "show":
            print(address(place) + "\nGive the person this address, then start `marks.py wait` as a background command.")
        elif a[0] == "serve":
            serve(place, int(a[2]))
        else:
            end_server(place)
    else:
        stop("unknown command, or something is missing. Run it without arguments for the help.")
    return 0


def end_server(place):
    port = int(place.port.read_text()) if place.port.exists() else 0
    if not port or not alive(place, port):
        return print("it was not running")
    if os.name == "nt":
        rows = subprocess.run(["netstat", "-ano", "-p", "TCP"], capture_output=True, text=True, errors="replace").stdout
        pid = next((r.split()[-1] for r in rows.splitlines() if re.search(rf"127\.0\.0\.1:{port}\s+0\.0\.0\.0:0", r)), None)
        if pid:
            subprocess.run(["taskkill", "/PID", pid, "/F"], capture_output=True)
    else:
        subprocess.run(["pkill", "-f", f"marks.py serve {re.escape(str(place.page))} {port}$"], capture_output=True)
    print("stopped")


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))

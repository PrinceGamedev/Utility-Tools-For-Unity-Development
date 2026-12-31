"""Looks at a built preview without a person: pictures, frame sheets, checks and the exact numbers.

  python .claude/workflow/preview/film.py check   preview.html                                 what is wrong, in every version, state, moment and shape
  python .claude/workflow/preview/film.py sheet   preview.html out.png --versions A,B --frames 10 [--from 0 --to 1.2]
  python .claude/workflow/preview/film.py still   preview.html out.png --version A [--t 0.4]   one frame at the design's full size
  python .claude/workflow/preview/film.py numbers preview.html --version C [--out picked.json] places, times, curves and particles for Unity (with --out also the particle pictures)
  python .claude/workflow/preview/film.py numbers preview.html --version C --all <folder>      the same for every state and moment, one file each
  python .claude/workflow/preview/film.py compare preview.html <folder of ui.shot> out.png --version C --state <id> --moment <id>   page and Unity, moment by moment
  python .claude/workflow/preview/film.py play    preview.html                                 runs the screen's C# logic: every button after every other, three taps deep
  python .claude/workflow/preview/film.py info    preview.html                                 the versions, states, moments and shapes it has
  python .claude/workflow/preview/film.py video   recording.mp4 out.png --frames 24 [--from 1.5 --to 2.6]   a frame sheet of a recording

Also for sheet, still, numbers and check: --state, --moment, --shape. For sheet: --states a,b · --t 0.1,0.3 or end (one time: states beside
each other) · --columns 10 (longer rows go on below) · --width 260 = one frame, so 8 frames are 2080 wide · --crop x0,y0,x1,y1 (enlarges that part, in design pixels).
Needs pillow and Edge, Chrome or Chromium (or set PREVIEW_BROWSER to one). video needs opencv-python.
"""
import argparse
import base64
import html
import io
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path
from urllib.parse import urlencode

BROWSERS = [
    r"%ProgramFiles%\Google\Chrome\Application\chrome.exe", r"%ProgramFiles(x86)%\Google\Chrome\Application\chrome.exe",
    r"%LocalAppData%\Google\Chrome\Application\chrome.exe", r"%ProgramFiles(x86)%\Microsoft\Edge\Application\msedge.exe",
    r"%ProgramFiles%\Microsoft\Edge\Application\msedge.exe", "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome",
    "/Applications/Microsoft Edge.app/Contents/MacOS/Microsoft Edge", "/Applications/Chromium.app/Contents/MacOS/Chromium"]
DRAWN = ("dot", "glow", "spark", "streak", "smoke", "chip", "wedge")
LARGEST = 16000  # a browser can't make a bigger picture


def stop(text):
    sys.exit("ERROR: " + text)


def browser():
    chosen = os.environ.get("PREVIEW_BROWSER")
    found = [chosen] if chosen else [os.path.expandvars(b) for b in BROWSERS] + [shutil.which(n) for n in ("google-chrome", "chromium", "chromium-browser", "microsoft-edge")]
    for path in found:
        if path and Path(path).exists():
            return path
    stop("no Edge, Chrome or Chromium found. Set PREVIEW_BROWSER to the program's path.")


def run(page, query, *options):
    """Opens the page in its own hidden browser, away from the person's own windows and settings."""
    if not page.exists():
        stop(f"{page} does not exist. Build it first with build.py.")
    profile = tempfile.mkdtemp(prefix="preview-")
    try:
        command = [browser(), "--headless=new", "--disable-gpu", "--hide-scrollbars", "--force-device-scale-factor=1", "--no-first-run", "--disable-extensions",
                   "--disable-background-networking", f"--user-data-dir={profile}", "--virtual-time-budget=20000", *options, page.resolve().as_uri() + "?" + urlencode(query)]
        try:
            return subprocess.run(command, capture_output=True, text=True, encoding="utf8", errors="replace", timeout=120).stdout
        except subprocess.TimeoutExpired:
            stop("the browser did not finish within 2 minutes")
    finally:
        shutil.rmtree(profile, ignore_errors=True)  # the browser can hold a file a moment longer


def ask(page, what, choice=None):
    text = run(page, {what: 1, **(choice or {})}, "--window-size=1400,3000", "--dump-dom")
    found = re.search(r'<pre id="answer">(.*?)</pre>', text, re.S)
    if found:
        return json.loads(html.unescape(found.group(1)))
    failed = re.findall(r'<pre class="fail">(.*?)</pre>', text, re.S)
    stop("; ".join(html.unescape(f) for f in failed) or "the page did not answer. Open it in a browser and look at its console.")


def picture(page, query, out, width, height):
    if max(width, height) > LARGEST:
        stop(f"the picture would be {width} x {height}. Use fewer frames or versions, or a smaller --width.")
    from PIL import Image
    out.parent.mkdir(parents=True, exist_ok=True)
    out.unlink(missing_ok=True)
    # A hidden browser window can lose some height to its own frame, so it is made taller and the picture is cut to size.
    run(page, query, f"--window-size={width + 40},{height + 200}", f"--screenshot={out.resolve()}")
    if not out.exists():
        stop("the browser made no picture")
    Image.open(out).convert("RGB").crop((0, 0, width, height)).save(out)
    print(f"{out}  {width} x {height}")


def selected(args):
    return {k: getattr(args, k) for k in ("version", "state", "moment", "shape") if getattr(args, k, None)}


# For a page that was not made with this kit: words in its code that broke a rule before. It proves nothing, it only says where to look.
WORDS = {"shine": r"shine|sweep|gloss", "ring": r"ripple|shock ?wave|\bring(s)?\b", "starburst": r"star ?burst|\bstars?\b", "bounce": r"elastic|OutBounce", "moving": r"infinite|setInterval|repeat: ?-1"}


def scan(path):
    text = "\n".join(f.read_text(encoding="utf8", errors="replace") for f in ([path] if path.is_file() else sorted(path.glob("*.js")) + sorted(path.glob("*.html"))))
    text = re.sub(r"data:[\w/+.;-]+,[\w+/=%-]+", "", text)
    print("NOT PROVED: this page was not made with the kit, so nothing in it can be measured.\nMove it onto the kit before you add anything (preview/README.md, \"Rules\"); its marks stay when page.js is in the same folder.\nWords in its code that point to a rule:")
    for rule, words in WORDS.items():
        found = sorted({m.group(0).lower() for m in re.finditer(words, text, re.I)})
        if found:
            print(f"  {rule}: {', '.join(found[:6])}")
    print("Read teams/design/motion/effects.md and motion.md beside it, and go through them one by one before the person sees the page.")
    sys.exit(1)


def same_everywhere(results):
    """One effect in different kinds of moments: the same burst everywhere was rejected."""
    where = {}
    for r in results:
        for effect in r.get("uses", []):
            where.setdefault((r["version"], effect), set()).add(r["kind"])
    for (version, effect), moments in where.items():
        if len(moments) > 1:
            name = json.loads(effect[4:])[0] + " particles" if effect.startswith("own ") else effect
            yield f'{version}: "{name}" plays in {", ".join(sorted(moments))}. Rule: each kind of moment has its own effect (effects.md). One moment in another case, such as many at once? Give it same: "<that moment>"'


def check(args):
    if not args.page.exists():
        stop(f"{args.page} does not exist. Build it first with build.py.")
    if args.page.is_dir() or "window.PREVIEW_ART" not in args.page.read_text(encoding="utf8", errors="replace"):
        scan(args.page)
    results = ask(args.page, "check", selected(args))
    problems = {("rules", text): [text.split(":")[0]] for text in same_everywhere(results)}
    for r in results:
        where = f"{r['version']} / {r['state']} / {r['moment']} / {r['shape']}"
        for kind in ("bad", "rules", "notes"):
            for text in (x if isinstance(x, str) else x["text"] + f" [{x['rule']}]" for x in r.get(kind, [])):
                problems.setdefault((kind, text), []).append(where)
    for kind, title in (("bad", "WRONG"), ("rules", "RULES BROKEN"), ("notes", "LOOK AT")):
        found = [(t, w) for (k, t), w in problems.items() if k == kind]
        print(f"{title}: {len(found)}")
        for text, where in found:
            print(f"  {text}   [{where[0]}{f' and {len(where) - 1} more' if len(where) > 1 else ''}]")
    longest = {}
    for r in results:
        key = (r["version"], r["moment"])
        longest[key] = max(longest.get(key, 0), r["seconds"])
    if any(r["particles"] for r in results):
        most = {}
        for r in results:
            most[r["version"]] = max(most.get(r["version"], 0), r["particles"])
        print("PARTICLES alive at once, at most: " + ", ".join(f"{v} {n}" for v, n in most.items() if n))
    print("LENGTH: " + ", ".join(f"{v} {m} {s} s" for (v, m), s in longest.items()))
    print(f"checked {len(results)} combinations. How it looks and feels is not checked: use sheet.")
    if any(k == "rules" for k, _ in problems):
        print('Fix each broken rule before the person sees it. Did they ask for it? Then write their words in page.js: asked: { <rule>: "their words" }')
    sys.exit(1 if any(k in ("bad", "rules") for k, _ in problems) else 0)


def sheet(args):
    info = ask(args.page, "info", selected(args))
    versions, states = (args.versions or args.version or info["versions"][0]).split(","), (args.states or args.state or info["states"][0]).split(",")
    for kind, chosen in (("versions", versions), ("states", states)):
        unknown = [c for c in chosen if c not in info[kind]]
        if unknown:
            stop(f"no {kind[:-1]} {', '.join(unknown)}. There are: {', '.join(info[kind])}")
    if args.t is None:
        last = args.to
        if last is None:  # to the end of the longest one shown
            last = max(ask(args.page, "info", {**selected(args), "version": v, "state": s})["seconds"] for v in versions for s in states)
        times = [round(args.start + (last - args.start) * i / max(1, args.frames - 1), 3) for i in range(args.frames)]
    else:
        times = args.t.split(",")
    w, h = info["shapes"][args.shape or "design"]
    if args.crop:
        x0, y0, x1, y1 = map(float, args.crop.split(","))
        w, h = x1 - x0, y1 - y0
        if w <= 0 or h <= 0:
            stop("--crop is x0,y0,x1,y1: left, top, right, bottom")
    rows, line = (len(versions), len(states)) if len(times) == 1 else (len(versions) * len(states), len(times))
    query = {"sheet": 1, "width": args.width, "columns": args.columns, "versions": ",".join(versions), "states": ",".join(states), "t": ",".join(map(str, times)), **selected(args), **({"crop": args.crop} if args.crop else {})}
    picture(args.page, query, args.out, round((args.width + 2) * min(line, args.columns)), round((h * args.width / w + 2) * rows * -(-line // args.columns)))
    for problem in info["problems"]:
        print("WRONG: " + problem)


def still(args):
    info = ask(args.page, "info", selected(args))
    w, h = info["shapes"][args.shape or "design"]
    picture(args.page, {"sheet": 1, "plain": 1, "width": w, "t": args.t or "end", **selected(args)}, args.out, w, h)
    for problem in info["problems"]:
        print("WRONG: " + problem)


def particle_pictures(args, result):
    """Unity needs a file for every particle picture, and it must be square. Drawn, stand-in and oblong ones are saved beside the numbers."""
    from PIL import Image
    needed = {e["picture"] for e in result["effects"]}
    for key, data in (ask(args.page, "pictures", selected(args)) if needed else {}).items():
        image = Image.open(io.BytesIO(base64.b64decode(data.split(",")[1]))).convert("RGBA")
        listed = next(e.get("file") for e in result["effects"] if e["picture"] == key)
        if listed and listed.startswith("Assets/") and "#" not in listed and image.width == image.height:
            continue
        side = max(image.size)
        square = Image.new("RGBA", (side, side), (255, 255, 255, 0))
        square.paste(image, ((side - image.width) // 2, (side - image.height) // 2))
        # A drawn picture is the same everywhere. Another one carries the preview's name, so two "star" pictures never replace each other.
        name = f"particle_{key}.png" if key in DRAWN else f"{result['prefix']}_{key}.png"
        square.save(args.out.parent / name)
        for e in result["effects"]:
            if e["picture"] == key:
                e["file"] = name


def play(args):
    result = ask(args.page, "play")
    if not result["lines"]:
        stop('page.js has nothing to play: logic: [{ name: "Rich player", run(view, L, say) { … } }]')
    print("\n".join(result["lines"]))
    print(f"WRONG: {len(result['wrong'])}" + "".join(f"\n  {w}" for w in result["wrong"]))
    sys.exit(1 if result["wrong"] else 0)


def compare(args):
    """The page beside pictures of the same moments from Unity (ui.shot), and how much they differ."""
    from PIL import Image, ImageChops, ImageDraw
    shots = sorted(args.shots.glob("*.png"), key=lambda f: 1e9 if f.stem == "end" else float(f.stem) if re.fullmatch(r"[\d.]+", f.stem) else -1)
    shots = [f for f in shots if f.stem == "end" or re.fullmatch(r"[\d.]+", f.stem)]
    if not shots:
        stop(f"{args.shots} has no pictures named by their time, such as 0.3.png. ui.shot makes them.")
    info = ask(args.page, "info", selected(args))
    w, h = info["shapes"][args.shape or "design"]
    if Image.open(shots[0]).size != (w, h):
        stop(f"the pictures are {Image.open(shots[0]).size}, the page's screen is {(w, h)}. Give ui.shot {w}x{h}.")
    columns, high = [], round(args.width * h / w)
    with tempfile.TemporaryDirectory() as folder:
        for f in shots:
            page = Path(folder) / f.name
            with open(os.devnull, "w") as quiet:
                out, sys.stdout = sys.stdout, quiet
                try:
                    picture(args.page, {"sheet": 1, "plain": 1, "width": w, "t": f.stem, **selected(args)}, page, w, h)
                finally:
                    sys.stdout = out
            a, b = Image.open(page).convert("RGB"), Image.open(f).convert("RGB")
            off = ImageChops.difference(a, b).convert("L")
            share = sum(off.histogram()[33:]) / (w * h)
            spot = off.point(lambda v: 255 if v > 32 else 0).getbbox()
            print(f"{f.stem} s: {share:.1%} of the picture differs clearly" + (f", inside {spot}" if share > .002 else ""))
            column = Image.new("RGB", (args.width, high * 3 + 40), "#111")
            for i, (name, image) in enumerate((("page", a), ("Unity", b), ("difference", off.point(lambda v: min(255, v * 3)).convert("RGB")))):
                column.paste(image.resize((args.width, high)), (0, i * (high + 20)))
                ImageDraw.Draw(column).text((4, i * (high + 20) + 4), f"{name} {f.stem} s", fill="yellow", stroke_width=2, stroke_fill="black")
            columns.append(column)
    whole = Image.new("RGB", (len(columns) * (args.width + 6), columns[0].height))
    for i, column in enumerate(columns):
        whole.paste(column, (i * (args.width + 6), 0))
    whole.save(args.out)
    print(args.out)


def numbers(args):
    if args.all:
        info = ask(args.page, "info", selected(args))
        states, moments = [args.state] if args.state else info["states"], [args.moment] if args.moment else info["moments"]
        for state in states:
            for moment in moments:
                args.state, args.moment, args.out = state, moment, args.all / f"picked_{state}_{moment}.json"
                write_numbers(args)
    else:
        write_numbers(args)


def write_numbers(args):
    result = ask(args.page, "numbers", selected(args))
    if args.out:
        args.out.parent.mkdir(parents=True, exist_ok=True)
        particle_pictures(args, result)
    # One line per part, move or effect: short to read, easy to search.
    line = lambda v: json.dumps(v, ensure_ascii=False)
    several = lambda v: "[\n  " + ",\n  ".join(map(line, v)) + "\n ]" if v and isinstance(v[0], dict) else line(v)
    text = "{\n" + ",\n".join(f" {line(k)}: {several(v) if isinstance(v, list) else line(v)}" for k, v in result.items()) + "\n}"
    if args.out:
        args.out.write_text(text + "\n", encoding="utf8", newline="\n")
        print(args.out)
    else:
        print(text)


def video(args):
    try:
        import cv2
    except ImportError:
        stop("video needs opencv: pip install opencv-python")
    from PIL import Image, ImageDraw
    film = cv2.VideoCapture(str(args.page))
    # Phones record with an uneven frame rate, so every frame's own time is read.
    times = []
    while film.grab():
        times.append(film.get(cv2.CAP_PROP_POS_MSEC) / 1000)
    if len(times) < 2:
        stop(f"can't read {args.page}")
    last = min(times[-1], args.to if args.to is not None else times[-1])
    wanted = [args.start + (last - args.start) * i / max(1, args.frames - 1) for i in range(args.frames)]
    chosen = sorted({min(range(len(times)), key=lambda n: abs(times[n] - t)) for t in wanted})
    film = cv2.VideoCapture(str(args.page))
    cells = []
    for n in range(chosen[-1] + 1):
        film.grab()
        if n not in chosen:
            continue
        ok, image = film.retrieve()
        if not ok:
            continue
        image = Image.fromarray(cv2.cvtColor(image, cv2.COLOR_BGR2RGB))
        if args.crop:
            image = image.crop(tuple(round(float(v)) for v in args.crop.split(",")))
        image = image.resize((args.width, round(image.height * args.width / image.width)))
        ImageDraw.Draw(image).text((4, 4), f"{times[n]:.3f} s", fill="yellow", stroke_width=2, stroke_fill="black")
        cells.append(image)
    columns = min(args.columns, len(cells))
    whole = Image.new("RGB", (columns * args.width, -(-len(cells) // columns) * cells[0].height))
    for i, image in enumerate(cells):
        whole.paste(image, (i % columns * args.width, i // columns * image.height))
    whole.save(args.out)
    print(f"{args.out}  {len(cells)} frames of {times[-1]:.1f} s, about {len(times) / times[-1]:.0f} frames a second")


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    commands = parser.add_subparsers(dest="command", required=True)
    for name, f in (("chains", None), ("play", play), ("check", check), ("sheet", sheet), ("still", still), ("compare", compare), ("numbers", numbers), ("info", None), ("video", video)):
        p = commands.add_parser(name)
        p.set_defaults(run=f)
        p.add_argument("page", type=Path)
        if name == "compare":
            p.add_argument("shots", type=Path)
            p.add_argument("--width", type=int, default=200)
        if name in ("sheet", "still", "video", "compare"):
            p.add_argument("out", type=Path)
        if name == "numbers":
            p.add_argument("--out", type=Path)
            p.add_argument("--all", type=Path, metavar="FOLDER")
        for option in ("version", "state", "moment", "shape"):
            p.add_argument("--" + option)
        if name in ("sheet", "still"):
            p.add_argument("--t")
        if name in ("sheet", "video"):
            p.add_argument("--frames", type=int, default=10)
            p.add_argument("--from", dest="start", type=float, default=0)
            p.add_argument("--to", type=float)
            p.add_argument("--width", type=int, default=260)
            p.add_argument("--columns", type=int, default=10)
            p.add_argument("--crop")
        if name == "sheet":
            p.add_argument("--versions")
            p.add_argument("--states")
    if len(sys.argv) == 1:
        parser.print_help()
        return
    args = parser.parse_args()
    if args.command in ("info", "chains"):
        print(json.dumps(ask(args.page, args.command, selected(args)), indent=1, ensure_ascii=False))
    else:
        args.run(args)


if __name__ == "__main__":
    main()

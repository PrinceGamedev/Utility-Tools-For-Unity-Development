"""The library of animation pieces and chains: look up, rate, learn. Needs only Python 3.9 or newer.

  python .claude/library/lib.py index [motion|particles|effects|ui|chains]   one line each; chains are ranked, the best first
  python .claude/library/lib.py best <about>                                 the best chains for one moment, ready to use, and what to avoid
  python .claude/library/lib.py show pop-in land ... [--all]                 what they do and their settings; --all also how they are made
  python .claude/library/lib.py learn <preview.html> "<the person's answer>" keeps every version they spoke about as a chain with its rating; plain words are enough
  python .claude/library/lib.py remember <about> "<what it was>" "<their words>"   the same for what no kit page shows: made by hand, or seen in the game
  python .claude/library/lib.py add <kind> <name> <piece.json>               keeps a new or better piece
  python .claude/library/lib.py check                                        is everything complete and usable?
  python .claude/library/lib.py merge <learned.json>                         only in Utility Tools itself: takes in what a project learned

The five kinds and ratings.json come with Utility Tools and are updated with it. What this project learns goes into learned.json, one file, which is never overwritten.
"""
import argparse
import ast
import json
import re
import sys
import uuid
from pathlib import Path

HERE = Path(__file__).resolve().parent
LEARNED = HERE / "learned.json"
KINDS = {
    "motion": ("one movement of a part", ("happens", "does", "settings", "moves", "hit", "wrong_when", "proof")),
    "particles": ("one kind of particle", ("like", "does", "settings", "recipe", "wrong_when", "proof")),
    "effects": ("particles combined", ("like", "does", "settings", "layers", "wrong_when", "proof")),
    "ui": ("looks, places and arrangements", ("for", "does", "settings", "in_unity", "wrong_when", "proof")),
    "chains": ("whole animations: pieces joined, with their timing", ("about", "does", "roles", "steps"))}
ABOUT = ("popup-opens", "popup-closes", "screen-changes", "button", "reward-appears", "reward-flies", "number-counts", "lands", "breaks", "line-clears", "hit", "wrong", "wins", "loses", "unlocks", "calls", "moves", "idle")
HAPPENS = ("before", "appears", "moves", "lands", "gets hit", "calls", "counts", "leaves", "rests")
MOVES = {"x", "y", "scale", "scaleX", "scaleY", "turn", "alpha", "fill", "flash", "lift", "count"}
EASES = {"Linear", *(w + n for w in ("In", "Out", "InOut") for n in ("Sine", "Quad", "Cubic", "Quart", "Expo", "Circ", "Back")), "OutElastic", "OutBounce"}
RECIPE = {"picture", "count", "over", "shape", "radius", "width", "height", "angle", "spread", "life", "speed", "size", "gravity", "drag", "turn", "spin", "colours", "alpha", "fadeIn", "fadeOut", "grow", "light", "along"}
FUNCTIONS = {"min", "max", "round", "abs", "dark", "light"}
KEEP, WEAK = 6, 2.6  # so many chains for one moment, and from which score down one is dropped
NOTES = 8  # so many liked and not liked things in words, for one moment
SAME = {"shine": "idle", "rays": "idle", "glow": "idle", "light": "idle", "always": "idle", "reward": "reward-appears", "level-up": "unlocks", "popup": "popup-opens", "open": "popup-opens", "close": "popup-closes", "tap": "button", "press": "button"}

# How people say it, also with typing mistakes. Checked in this order: "not good" must not count as "good".
BAD = r"(?:do ?n.?t|does ?n.?t|did ?n.?t|dnt|not|never|no)\s+(?:\w+\s+){0,2}(?:like|want|need(?:ed)?|good|great|nice|match(?:es|ing)?|fan|work)|wo ?n.?t match|worst|worse|\bbad\b|ugly|weird|wierd|cheap|boring|jerky|hate|hurts?|muddy|remove|reject\w*|\btoo?\s+(?:\w+\s+)?(?:much|many|high|low|fast|slow|soft|hard|flashy|big|small|bright|attr\w+|simple)|laggy|cut off"
WORST = r"worst|hate|ugly|reject\w*"
GOOD = r"(?<!looks )(?<!look )(?<!feels )\blike(?:d|s)?\b(?! (?:a|an|we|in|this|that|it is)\b)|love|great|gerst|\bgood\b|\bnice\b|best|better|perfect|awesome|amazing|craz+y|beautiful|\byes\b"
BEST = r"love|best|the most|perfect|awesome|amazing|craz+y"
PICK = r"\bpick(?:ed)?\b|go with|\btake\b|\bbuild\b|choose|chose|\bfinal\b|\buse\b"


def stop(text):
    sys.exit("ERROR: " + text)


def read(path, empty):
    try:
        return json.loads(path.read_text(encoding="utf-8-sig")) if path.exists() else empty
    except ValueError as problem:
        stop(f"{path} can't be read: {problem}")


def learned():
    return read(LEARNED, {"project": uuid.uuid4().hex[:6], "pieces": {}, "chains": {}, "ratings": [], "avoid": [], "liked": []})


def shipped():
    return {**{kind: read(HERE / f"{kind}.json", {}) for kind in KINDS}, "dropped": [], "liked": [], **read(HERE / "ratings.json", {"ratings": [], "avoid": []})}


def everything():
    """What came with the package, with what this project learned on top."""
    base, own = shipped(), learned()
    for kind in KINDS:
        base[kind] = {**base[kind], **(own["chains"] if kind == "chains" else own["pieces"].get(kind, {}))}
    known = {r["id"] for r in base["ratings"]}
    base["ratings"] = base["ratings"] + [r for r in own["ratings"] if r["id"] not in known]
    for words in ("avoid", "liked"):
        base[words] = base[words] + [a for a in own.get(words, []) if a not in base[words]]
    return base


# ---------------------------------------------------------------- ranking
def score(name, ratings):
    """(score from 1 to 5, how many ratings, in how many projects). Few ratings pull towards the middle, so one lucky 5 does not beat ten times 4.5."""
    mine = [r for r in ratings if r["chain"] == name]
    return (6 + sum(r["stars"] for r in mine)) / (2 + len(mine)), len(mine), len({r["project"] for r in mine})


def ranked(found, about=None):
    names = [n for n, c in found["chains"].items() if about in (None, c["about"])]
    return sorted(names, key=lambda n: (-score(n, found["ratings"])[0], n))


def difference(old, new):
    """What was changed from one chain to the next, in words an agent can use."""
    key = lambda s: s.get("id") or s.get("use") or s.get("effect") or "own"
    before, after, out = {key(s): s for s in old["steps"]}, {key(s): s for s in new["steps"]}, []
    out += [f"without {k}" for k in before if k not in after] + [f"with {k}" for k in after if k not in before]
    for k in before.keys() & after.keys():
        a, b = {"at": before[k].get("at"), **before[k].get("with", {})}, {"at": after[k].get("at"), **after[k].get("with", {})}
        out += [f"{k}.{s} {a.get(s, 'usual')} -> {b.get(s, 'usual')}" for s in sorted(a.keys() | b.keys()) if a.get(s) != b.get(s)]
    return ", ".join(out)


def standing(name, found):
    s, n, games = score(name, found["ratings"])
    text = f"{s:.1f}/5 from {n} rating{'s' if n > 1 else ''}" + (f" in {games} projects" if games > 1 else "") if n else "not rated yet"
    parent = found["chains"][name].get("from")
    if parent in found["chains"] and n and score(parent, found["ratings"])[1]:
        gain = s - score(parent, found["ratings"])[0]
        changed = difference(found["chains"][parent], found["chains"][name])
        text += f"; {'better' if gain > 0 else 'worse'} than {parent} by {abs(gain):.1f}: {changed}" if changed else ""
    return text


def drop_weak(data, found):
    """Takes the weak chains out of data and keeps one line about each, so nobody tries them again."""
    for about in ABOUT:
        for words in ("avoid", "liked"):
            for old in [a for a in data.get(words, []) if a["about"] == about][:-NOTES]:
                data[words].remove(old)
        order = ranked(found, about)
        for place, name in enumerate(order):
            s, n, _ = score(name, found["ratings"])
            if name in data["chains"] and n and (s < WEAK or place >= KEEP):
                notes = [r["note"] for r in found["ratings"] if r["chain"] == name and r.get("note")]
                steps = " + ".join(x.get("use") or x.get("effect") or "own move" for x in data["chains"][name]["steps"])
                data["avoid"].append({"about": about, "tried": steps, "score": round(s, 1), "why": "; ".join(notes) or "others were liked more"})
                del data["chains"][name]
                data.setdefault("dropped", []).append(name)
                found["chains"].pop(name, None)


# ---------------------------------------------------------------- looking up
def usual(piece):
    return ", ".join(f"{k} {'(needed)' if 'default' not in o else o['default']}" for k, o in piece.get("settings", {}).items())


def value(v, known):
    """A formula with its usual values, or None when it needs something only a page knows."""
    if not isinstance(v, str):
        return v
    plain = re.sub(r"[A-Za-z_][\w-]*(?:\.[a-z]+)?", lambda m: repr(known[m.group(0)]) if isinstance(known.get(m.group(0)), (int, float)) else m.group(0), v)
    return eval(plain) if re.fullmatch(r"[\d\s.+*/()-]+", plain) and "**" not in plain else None  # numbers and + - * / only


def length(p, found):
    """How long a piece lasts with its usual settings, in seconds."""
    known = {}
    for k, o in p.get("settings", {}).items():
        known[k] = value(o.get("default"), known)
    if "moves" in p:
        ends = [(value(m.get("at", 0), known), value(m["seconds"], known)) for m in p["moves"]]
        return None if any(None in e for e in ends) else max(a + b for a, b in ends)
    if "recipe" in p:
        over, life = value(p["recipe"].get("over", 0), known), value(p["recipe"].get("life", [.5, .8])[1], known)
        return None if over is None or life is None else over + life
    if "layers" in p:
        ends = []
        for layer in p["layers"]:
            piece = found["particles"].get(layer["piece"], {})
            given = {k: {"default": value(v, known)} for k, v in layer.get("with", {}).items() if not isinstance(v, list)}
            lasts = length({**piece, "settings": {**piece.get("settings", {}), **given}}, found) if piece else None
            if lasts:
                ends.append((value(layer.get("after", 0), known) or 0) + lasts)
        return max(ends, default=None)
    return p.get("seconds")


def line(kind, name, p, found):
    first, lasts = p.get("happens") or p.get("like") or p.get("for") or p.get("about"), length(p, found)
    return f"{name} [{first}{f', {lasts:.2f} s' if lasts else ''}] {p['does']}" + (f" ({usual(p)})" if p.get("settings") else "") + (f" | {standing(name, found)}" if kind == "chains" else "")


def index(args):
    found = everything()
    if not args.names:
        for kind, (what, _) in KINDS.items():
            print(f"{kind}: {what}. {', '.join(ranked(found) if kind == 'chains' else found[kind])}")
        print(f"More: index <kind>, show <name>, best <about>. about: {', '.join(ABOUT)}")
    for kind in args.names:
        if kind not in KINDS:
            stop(f"no kind {kind}. There are: {', '.join(KINDS)}")
        for name in ranked(found) if kind == "chains" else found[kind]:
            print(line(kind, name, found[kind][name], found))


def moment(word):
    word = SAME.get(word.lower(), word.lower())
    if word not in ABOUT:
        stop(f"about is one of: {', '.join(ABOUT)} (idle = light and motion that is always on: shine, rays, glow)")
    return word


def best(args):
    found = everything()
    args.about = moment(args.about)
    names = ranked(found, args.about)[:args.count]
    if not names:
        print(f"no chain about {args.about} yet. Combine pieces: index motion, index effects")
    for name in names:
        c = found["chains"][name]
        print(f"## {name}: {standing(name, found)}\n{c['does']}\nuse: s.chain(\"{name}\", {{ {', '.join(c['roles'])} }}, at)")
        print("roles: " + "; ".join(f"{k} = {v}" for k, v in c["roles"].items()) + "\nsteps: " + "; ".join(short(s) for s in c["steps"]) + "\n")
    good, bad = ([a for a in found[words] if a["about"] == args.about][-NOTES:] for words in ("liked", "avoid"))
    if good:
        print("Liked, and not in the library as a chain: " + "; ".join(f"{a['what']} ({a['why']})" for a in good))
    if bad:
        print("Tried and not liked: " + "; ".join(f"{a['tried']} ({a['score']}: {a['why']})" for a in bad))


def short(step):
    what = step.get("use") or step.get("effect") or ("own move " + json.dumps(step["move"]) if "move" in step else "own particles")
    if step.get("needs_art"):
        what += f" ({step.get('id') or step.get('effect')}: give it your own picture, there it was {step['needs_art']})"
    return f"{what} on {step['on']} at {step.get('at', 'the end before')}" + (f" {json.dumps(step['with'], ensure_ascii=False)}" if step.get("with") else "")


def show(args):
    found = everything()
    for name in args.names:
        hits = [(k, found[k][name]) for k in KINDS if name in found[k]]
        if not hits:
            print(f"no piece {name}. See: index")
        for kind, p in hits:
            lasts = length(p, found)
            print(f"## {name} ({kind}{f', lasts {lasts:.2f} s' if lasts else ''})\n{p['does']}")
            for k, o in p.get("settings", {}).items():
                print(f"- {k} = {o.get('default', 'needed')}" + (f", {o['min']} to {o['max']}" if "min" in o and "max" in o else "") + f": {o['what']}")
            for k in ("roles", "hit", "layers", "steps", "in_unity") + (("moves", "recipe", "gives", "way") if args.all else ()):
                if k in p:
                    print(f"{k}: " + ("; ".join(json.dumps(v, ensure_ascii=False) for v in p[k]) if isinstance(p[k], list) else json.dumps(p[k], ensure_ascii=False)))
            if p.get("wrong_when"):
                print("wrong when: " + "; ".join(p["wrong_when"]))
            print(standing(name, found) + "\n" if kind == "chains" else f"proof: {p['proof']}\n")


# ---------------------------------------------------------------- learning
def save(data):
    LEARNED.write_text(json.dumps(data, indent=1, ensure_ascii=False) + "\n", encoding="utf8", newline="\n")


def feeling(text):
    """Stars from plain words, or None when they judge nothing."""
    good, bad = re.search(GOOD, re.sub(BAD, " ", text, flags=re.I), re.I), re.search(BAD, text, re.I)
    if good and bad:
        return 3.0
    if bad:
        return 1.0 if re.search(WORST, text, re.I) else 2.0
    if good:
        return 5.0 if re.search(BEST, text, re.I) else 4.0
    return None


def heard(text, versions):
    """The same as answers(), from free words. versions: {id: name}. Only what is said clearly counts."""
    out, order, spoken = {}, list(versions), set()
    count = {"first": 0, "1st": 0, "second": 1, "2nd": 1, "third": 2, "3rd": 2, "last": len(order) - 1}
    parts = [p.strip(" ,.;") for p in re.split(r"[\n;.!?]+|,|\s/\s|\bbut\b|\balso\b|\band (?=(?:the )?(?:others?|rest)\b)", text, flags=re.I) if p.strip(" ,.;")]

    def named(part):
        ids = {v for v in order if re.search(rf"\b(?:version|option|design|number|the|pick|take|build|like|love|with|use|choose)\s+{v}\b", part, re.I) and not (v == "A" and re.search(r"\b(?:the|pick|take|build|like|love|with|use|choose) a\b", part) and not re.search(r"\ba\s*$|version a\b|option a\b|\ba (?:is|was|animation|version|one)\b", part))}
        ids |= {v for v in order if re.search(rf"(?<![\w'])({v})(?![\w'])" if v not in ("A", "I") else rf"(?<![\w'])({v})(?=\s*$|\s+(?:is|was|looks|please|with)\b)", part)}
        ids |= {v for v, name in versions.items() for word in re.findall(r"[a-z]{4,}", name.lower()) if word not in ("version", "with", "that", "from", "this") and re.search(rf"\b{word}s?\b", part, re.I)}
        ids |= {order[n] for word, n in count.items() if n < len(order) and re.search(rf"\bthe {word}\b|\b{word} (?:one|version)\b", part, re.I)}
        return ids
    for part in parts:
        spoken |= named(part)
    for part in parts:
        ids = named(part)
        if re.search(r"\b(?:others?|rest)\b", part, re.I) and not ids:
            ids = set(order) - spoken
        elif re.search(r"\b(?:all|both|none)\b", part, re.I) and not ids:
            ids = set(order)
        elif not ids and len(order) == 1:
            ids = set(order)
        stars, pick = feeling(part), bool(re.search(PICK, part, re.I)) and len(ids) == 1
        if pick and stars is not None and stars < 3:
            pick = False
        for v in ids:
            if stars is None and not pick:
                continue
            before = out.get(v)
            mine = 5.0 if pick and stars is None else stars
            out[v] = (min(before[0], mine) if before and not pick else mine, pick or bool(before and before[1]), f"{before[2]}; {part}" if before else part)
    if len(out) == 1:  # all they said is about it, also the part without its name: "I like C, but the stars …"
        out = {v: (stars, pick, " ".join(text.split())[:200]) for v, (stars, pick, _) in out.items()}
    return out


def answers(text, versions=None):
    """{version: (stars, pick, note)} from what the page's button gives, a person's own "A: 4/5, too slow", or their plain words."""
    out = {}
    for m in re.finditer(r"(?m)^\s*([A-Z]{1,2})\s*[:=]\s*(.+)$", text.replace(" | ", "\n")):
        rest, stars, pick = m.group(2), re.search(r"\b([1-5])(?:[.,](\d))?\s*(?:/\s*5|stars?|★)", m.group(2)), re.search(r"\bPICK\b", m.group(2), re.I)
        note = re.sub(r"\bPICK\b|\b[1-5](?:[.,]\d)?\s*(?:/\s*5|stars?|★)", "", rest, flags=re.I).strip(" ,.;-")
        felt = feeling(rest)
        if stars or pick or felt:
            out[m.group(1)] = (float(f"{stars.group(1)}.{stars.group(2) or 0}") if stars else 5.0 if pick else felt, bool(pick), note)
    if versions and not out:
        out = heard(text, versions)
    return out


def anywhere(path):
    """A path from where the agent is, or from the project's folder."""
    return path if path.exists() or path.is_absolute() else HERE.parents[1] / path


def remember(args):
    """What was liked or not, in words: for a page made by hand, or something seen in the game."""
    about, stars = moment(args.about), {"good": 4.0, "bad": 2.0}.get(args.was) or feeling(args.words)
    if stars is None:
        stop('their words don\'t say if they liked it. Add --was good or --was bad')
    if re.search(r"https?:|[\w.]+@[\w.]+|[A-Za-z]:[\\/]|Assets/", args.what + args.words):
        stop("no links, addresses or paths of a game: say it so that it helps in any game")
    data = learned()
    what, why = args.what.strip()[:300], args.words.strip()[:200]
    for words, key in (("liked", "what"), ("avoid", "tried")):  # a new answer replaces the old one
        data[words] = [a for a in data.get(words, []) if (a["about"], a[key]) != (about, what)]
    data["liked"].append({"about": about, "what": what, "why": why}) if stars >= 3 else data["avoid"].append({"about": about, "tried": what, "score": stars, "why": why})
    save(data)
    print(f"kept as {'liked' if stars >= 3 else 'not liked'} for {about}: {what}")


def learn(args):
    args.page = anywhere(args.page)
    if not args.page.exists():
        stop(f"{args.page} does not exist")
    if args.page.is_dir() or "window.PREVIEW_ART" not in args.page.read_text(encoding="utf8", errors="replace"):
        stop('this page was made by hand, so its motion can\'t be read. Keep what they said about each version in words:\n  lib.py remember <about> "<what it was, so that somebody else can build it>" "<their words>"')
    sys.path.insert(0, str(HERE.parent / "workflow/preview"))
    import film
    made, data = film.ask(args.page, "chains"), learned()
    given = answers(args.answer, {v: c.get("name", "") for v, c in made["versions"].items()})
    if not given:
        stop('nothing is rated in that answer: it is not clear which version they mean, or if they liked it. Ask them, or write what you understood: "A: liked, their words" / "B: not good, their words" / "C: PICK, their words"')
    for version, (stars, pick, note) in given.items():
        print(f"understood {version}: {'PICK, ' if pick else ''}{stars:g}/5 from \"{note}\"")
    print('Not what they meant? Run it again with lines such as "A: 2/5, their words".')
    if made["about"] not in ABOUT:
        stop(f"page.js must say what it is about, so others find it: about: \"...\", one of {', '.join(ABOUT)}")
    named = lambda version: f"{made['code']}-{version}-{data['project']}".lower()
    for version, (stars, pick, note) in given.items():
        if version not in made["versions"]:
            stop(f"the page has no version {version}")
        chain, name = {k: v for k, v in made["versions"][version].items() if k != "name"}, named(version)
        if not chain["steps"]:
            print(f"{version}: nothing moves in it, so there is no chain to keep")
            continue
        if chain.get("from"):
            chain["from"] = named(chain["from"])
        data["chains"][name] = {"about": made["about"], **chain}
        rating = {"id": f"{name}-r{made['round']}", "chain": name, "project": data["project"], "stars": min(5.0, stars + .5) if pick else stars, "pick": pick, **({"note": note} if note else {})}
        data["ratings"] = [r for r in data["ratings"] if r["id"] != rating["id"]] + [rating]
    save(data)
    found = everything()
    wrong = [p for p in problems(found) if p.startswith("chains/")]
    if wrong:
        print("\n".join("LOOK AT: " + w for w in wrong))
    drop_weak(data, found)
    save(data)
    print(f"{len(given)} rated. Best about {made['about']} now:")
    for name in ranked(everything(), made["about"])[:3]:
        print(f"  {name}: {standing(name, everything())}")


def add(args):
    if args.kind not in KINDS or args.kind == "chains":
        stop(f"kind is one of: {', '.join(k for k in KINDS if k != 'chains')}. Chains come from learn.")
    data, piece = learned(), read(args.file, None)
    if piece is None:
        stop(f"{args.file} does not exist")
    data["pieces"].setdefault(args.kind, {})[args.name] = piece
    found = everything()
    found[args.kind][args.name] = piece
    wrong = [p for p in problems(found) if p.startswith(f"{args.kind}/{args.name}:")]
    if wrong:
        sys.exit("\n".join("WRONG: " + w for w in wrong))
    save(data)
    print(f"{args.name} is in the library of this project")


def merge(args):
    """Only in Utility Tools: the project's file becomes part of what every project gets. The same file twice changes nothing."""
    if LEARNED.exists():
        stop("this is a project's copy, not Utility Tools itself")
    new, base = read(args.file, None), shipped()
    if new is None:
        stop(f"{args.file} does not exist")
    known, before = {r["id"] for r in base["ratings"]}, {k: set(base[k]) for k in KINDS}
    for kind, pieces in new["pieces"].items():
        base[kind].update(pieces)
    base["chains"].update({n: c for n, c in new["chains"].items() if n not in base["dropped"]})  # what was dropped once is not judged again
    base["ratings"] += [r for r in new["ratings"] if r["id"] not in known]
    for words in ("avoid", "liked"):
        base[words] += [a for a in new.get(words, []) if a not in base[words]]
    wrong = list(problems(base))
    if wrong:
        sys.exit("\n".join("WRONG: " + w for w in wrong))
    drop_weak(base, base)
    base["ratings"] = [r for r in base["ratings"] if r["chain"] in base["chains"]]
    write(base)
    for kind in KINDS:
        added, gone = set(base[kind]) - before[kind], before[kind] - set(base[kind])
        print(f"{kind}: {len(base[kind])}" + (f", new: {', '.join(sorted(added))}" if added else "") + (f", dropped: {', '.join(sorted(gone))}" if gone else ""))


def write(base):
    one = lambda v: json.dumps(v, ensure_ascii=False)

    def block(p):
        rows = []
        for k, v in p.items():
            if isinstance(v, dict) and v and k == "settings":
                rows.append(f'  "{k}": {{\n' + ",\n".join(f"   {one(a)}: {one(b)}" for a, b in v.items()) + "\n  }")
            elif isinstance(v, list) and v and isinstance(v[0], dict):
                rows.append(f'  "{k}": [\n' + ",\n".join("   " + one(x) for x in v) + "\n  ]")
            else:
                rows.append(f'  "{k}": {one(v)}')
        return "{\n" + ",\n".join(rows) + "\n }"
    for kind in KINDS:
        (HERE / f"{kind}.json").write_text("{\n" + ",\n".join(f" {one(n)}: {block(base[kind][n])}" for n in sorted(base[kind])) + "\n}\n", encoding="utf8", newline="\n")
    rows = lambda v: "[\n" + ",\n".join("  " + one(x) for x in v) + "\n ]" if v else "[]"
    (HERE / "ratings.json").write_text(f'{{\n "ratings": {rows(base["ratings"])},\n "avoid": {rows(base["avoid"])},\n "liked": {rows(base["liked"])},\n "dropped": {one(sorted(set(base["dropped"])))}\n}}\n', encoding="utf8", newline="\n")


# ---------------------------------------------------------------- checking
def formula_problem(text, known):
    """What is wrong with a formula, or None. Names can hold - and . , so they are replaced before Python reads it."""
    names = {}

    def swap(match):
        names[f"n{len(names)}"] = match.group(0)
        return f"n{len(names) - 1}"
    plain = re.sub(r"[A-Za-z_][\w-]*(?:\.[a-z]+)?", swap, re.sub(r"#[0-9a-fA-F]{6}\b", "1", text))
    try:
        tree = ast.parse(plain, mode="eval")
    except SyntaxError:
        return f'"{text}" is not a formula'
    called = {id(n.func) for n in ast.walk(tree) if isinstance(n, ast.Call)}
    for node in ast.walk(tree):
        if not isinstance(node, (ast.Expression, ast.BinOp, ast.UnaryOp, ast.Constant, ast.Name, ast.Call, ast.Load, ast.Add, ast.Sub, ast.Mult, ast.Div, ast.USub)):
            return f'"{text}" may hold only numbers, names, + - * / ( )'
        if isinstance(node, ast.Name):
            word = names[node.id]
            if id(node) in called and word not in FUNCTIONS:
                return f'"{text}": no function {word}'
            if id(node) not in called and word not in known and not (word.partition(".")[0] in known and "." in word):
                return f'"{text}": {word} is not known here'
    return None


def problems(found):
    for kind, (_, needed) in KINDS.items():
        for name, p in found[kind].items():
            where, text = f"{kind}/{name}", json.dumps(p, ensure_ascii=False)
            if not re.fullmatch(r"[a-z][a-z0-9-]{1,40}", name):
                yield f"{where}: names are small letters, numbers and -"
            missing = [k for k in needed if k not in p]
            if missing:
                yield f"{where}: missing {', '.join(missing)}"
                continue
            if sum(name in found[k] for k in KINDS) > 1:
                yield f"{where}: another kind has a piece of this name"
            if len(text) > (9000 if kind == "chains" else 4000):
                yield f"{where}: too long. One piece does one thing; combine small ones"
            if re.search(r"https?:|[\w.]+@[\w.]+|[A-Za-z]:[\\/]|Assets/", text):
                yield f"{where}: no links, addresses or paths of a game"
            if "wrong_when" in needed and not p["wrong_when"]:
                yield f"{where}: say at least once when it goes wrong"
            known = {"motion": {"w", "h", "W", "H"}, "particles": {"size"}, "effects": {"size"}, "ui": {"W", "H", "w", "h", "n"}, "chains": {"start", "w", "h", "W", "H", "size"}}[kind]
            for k, o in p.get("settings", {}).items():
                if not isinstance(o, dict) or "what" not in o:
                    yield f"{where}: setting {k} needs \"what\": what changes when it goes up or down"
                    continue
                for v in () if o.get("picture") else (o.get("default"), o.get("min"), o.get("max")):
                    problem = formula_problem(v, known) if isinstance(v, str) else None
                    if problem:
                        yield f"{where}: {problem}"
                known = known | {k}
            formulas = []
            if kind == "motion":
                if p["happens"] not in HAPPENS:
                    yield f"{where}: happens must be one of: {', '.join(HAPPENS)}"
                formulas.append(p["hit"])
                for move in p["moves"]:
                    formulas += [v for k, v in move.items() if k not in ("ease", "loop")]
                    unknown = set(move) - MOVES - {"at", "seconds", "ease", "over", "loop"}
                    if unknown:
                        yield f"{where}: unknown in a move: {', '.join(unknown)}"
                    if move.get("ease", "OutQuad") not in EASES:
                        yield f"{where}: no ease {move['ease']}"
                    if "seconds" not in move:
                        yield f"{where}: a move without seconds"
            if kind == "particles":
                if set(p["recipe"]) - RECIPE:
                    yield f"{where}: unknown in the recipe: {', '.join(set(p['recipe']) - RECIPE)}"
                formulas += [v for k, v in p["recipe"].items() if k not in ("picture", "shape", "colours")]
            if kind == "effects":
                for layer in p["layers"]:
                    piece = found["particles"].get(layer.get("piece"))
                    if not piece:
                        yield f"{where}: no particles {layer.get('piece')}"
                        continue
                    unknown = set(layer.get("with", {})) - set(piece["settings"]) - {"colours", "picture", "last"}
                    if unknown:
                        yield f"{where}: {layer['piece']} has no setting {', '.join(unknown)}"
                    formulas += [layer.get("after", 0), layer.get("across", 0), *layer.get("with", {}).values()]
            if kind == "chains":
                if p["about"] not in ABOUT:
                    yield f"{where}: about must be one of: {', '.join(ABOUT)}"
                known = known | set(p["roles"])
                for step in p["steps"]:
                    target = found["motion"].get(step.get("use")) or found["effects"].get(step.get("effect")) or found["particles"].get(step.get("effect"))
                    if not target and not step.keys() & {"move", "particles"}:
                        yield f"{where}: no motion or effect {step.get('use') or step.get('effect')}"
                        continue
                    if step.get("on") not in p["roles"]:
                        yield f"{where}: a step works on {step.get('on')}, which is no role"
                    unknown = set(step.get("with", {})) - set((target or {}).get("settings", {})) - {"delay", "picture", "last", "colours", "size", "follow"}
                    if target and unknown:
                        yield f"{where}: {step.get('use') or step.get('effect')} has no setting {', '.join(unknown)}"
                    for v in (step.get("at", "start"), *(v for k, v in step.get("with", {}).items() if k not in ("picture", "colours", "follow"))):
                        problem = formula_problem(v, known) if isinstance(v, str) else None
                        if problem:
                            yield f"{where}: {problem}"
                    known = known | {step.get("id") or step.get("use") or step.get("effect")}
            if kind == "ui":
                if "gives" not in p and p.get("way") not in ("row", "column", "grid"):
                    yield f"{where}: needs gives, or way: row, column or grid"
                formulas += list(p.get("gives", {}).values())
            flat = [x for v in formulas for x in (v if isinstance(v, list) else [v])]
            for problem in filter(None, (formula_problem(v, known) for v in flat if isinstance(v, str))):
                yield f"{where}: {problem}"


def check(args=None):
    found = everything()
    wrong = list(problems(found))
    if wrong:
        sys.exit("\n".join("WRONG: " + w for w in wrong))
    print(f"{sum(len(found[k]) for k in KINDS)} pieces and chains, all complete, {len(found['ratings'])} ratings")


def main():
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf8")
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    commands = parser.add_subparsers(dest="command")
    for name, f in (("index", index), ("best", best), ("show", show), ("learn", learn), ("remember", remember), ("add", add), ("check", check), ("merge", merge)):
        p = commands.add_parser(name)
        p.set_defaults(run=f)
        if name in ("index", "show"):
            p.add_argument("names", nargs="*" if name == "index" else "+")
        if name == "show":
            p.add_argument("--all", action="store_true")
        if name == "best":
            p.add_argument("about")
            p.add_argument("--count", type=int, default=3)
        if name == "learn":
            p.add_argument("page", type=Path)
            p.add_argument("answer")
        if name == "remember":
            p.add_argument("about")
            p.add_argument("what")
            p.add_argument("words")
            p.add_argument("--was", choices=("good", "bad"))
        if name == "add":
            p.add_argument("kind")
            p.add_argument("name")
        if name in ("add", "merge"):
            p.add_argument("file", type=Path)
    args = parser.parse_args()
    args.run(args) if args.command else parser.print_help()


if __name__ == "__main__":
    main()

"""
scene_diff.py - what a scene or prefab lost, gained and changed since a commit. Builders that make a screen again can drop objects unseen.

  python .claude/workflow/scripts/scene_diff.py <Assets/....unity | part of its name> [--since COMMIT] [--name WORD]

LOST comes first: objects that were there and are gone. Then what is new, and which objects changed, with their fields (--name: only
objects with WORD in their name). Ends with 1 when something was lost. For changes since you last looked, the AI Console has `changes <file>`.
"""
import collections
import pathlib
import re
import subprocess
import sys

ROOT = pathlib.Path(__file__).resolve().parents[3]


def git(*args):
    r = subprocess.run(["git", "-c", "core.quotepath=false", *args], cwd=ROOT, capture_output=True)
    if r.returncode:
        sys.exit(r.stderr.decode("utf-8", "replace").strip())
    return r.stdout.decode("utf-8", "replace").replace("\r\n", "\n")


def objects(text):
    """{id: (kind, lines)} of every object in a Unity text file."""
    out = {}
    for block in text.split("\n--- ")[1:]:
        head, _, body = block.partition("\n")
        found = re.match(r"!u!\d+ &(-?\d+)( stripped)?", head)
        if found and not found[2]:  # stripped ones only stand for an object inside a prefab
            lines = body.rstrip().split("\n")
            out[found[1]] = (lines[0].rstrip(":"), lines[1:])
    return out


def name_of(all_objects, key):
    kind, lines = all_objects[key]
    text = "\n".join(lines)
    owner = re.search(r"m_GameObject: \{fileID: (-?\d+)", text)
    if kind != "GameObject" and owner and owner[1] in all_objects:
        text = "\n".join(all_objects[owner[1]][1])
    found = re.search(r"^  m_Name: (.+)$", text, re.M)
    return found[1] if found else "?"


def grouped(all_objects, keys):
    """One line for each GameObject, with the parts of it that are meant."""
    parts = collections.OrderedDict()
    for key in keys:
        parts.setdefault(name_of(all_objects, key), []).append(all_objects[key][0])
    return [f"  {name}: {', '.join(f'{k} x{n}' if n > 1 else k for k, n in collections.Counter(kinds).items())}" for name, kinds in parts.items()]


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    args = sys.argv[1:]
    options = {o: args.pop(args.index(o) + 1) for o in ("--since", "--name") if o in args}
    wanted = [a for a in args if a not in ("--since", "--name")]
    if len(wanted) != 1:
        print(__doc__)
        return 0
    commit, word = options.get("--since", "HEAD"), options.get("--name", "").lower()
    files = [f for f in git("ls-tree", "-r", "--name-only", commit).splitlines() if f.endswith((".unity", ".prefab"))]
    exact = [f for f in files if f == wanted[0].replace("\\", "/")] or [f for f in files if pathlib.PurePosixPath(f).stem.lower() == wanted[0].lower()]
    found = exact or [f for f in files if wanted[0].lower() in f.lower()]
    if len(found) != 1:
        sys.exit("no such scene or prefab in " + commit if not found else "which one?\n  " + "\n  ".join(found[:20]))
    if not (ROOT / found[0]).exists():
        sys.exit(f"{found[0]} was deleted")

    before, now = objects(git("show", f"{commit}:{found[0]}")), objects((ROOT / found[0]).read_text(encoding="utf-8", errors="replace").replace("\r\n", "\n"))
    lost, new = [k for k in before if k not in now], [k for k in now if k not in before]
    print(f"{found[0]} since {commit}: {len(before)} objects before, {len(now)} now")
    print(f"LOST {len(lost)}" + ("" if lost else ": nothing"))
    print("\n".join(grouped(before, lost)), end="\n" if lost else "")
    print(f"NEW {len(new)}")
    print("\n".join(grouped(now, new)[:40]), end="\n" if new else "")
    changed = [k for k in before if k in now and before[k] != now[k] and word in name_of(now, k).lower()]
    print(f"CHANGED {len(changed)}")
    for key in changed[:60]:
        old, fresh = before[key][1], now[key][1]
        away, added = [x.strip() for x in old if x not in fresh], [x.strip() for x in fresh if x not in old]
        print(f"  {name_of(now, key)} | {now[key][0]}: {'; '.join(away)[:200]} => {'; '.join(added)[:200]}")
    if len(changed) > 60:
        print(f"  ... {len(changed) - 60} more: use --name")
    return int(bool(lost))


if __name__ == "__main__":
    sys.exit(main())

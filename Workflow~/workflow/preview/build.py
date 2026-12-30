"""Builds a preview folder into one page that opens in any browser, on any computer.

  python .claude/workflow/preview/build.py <folder> [--out FILE]
  python .claude/workflow/preview/build.py --library [--out FILE]     a page to see, change and combine every piece of the library

The folder holds:
  page.js     what the preview shows (README.md beside this script)
  art.json    the game's own pictures: {"panel": "Assets/UI/panel.png",
                                        "coin":  {"file": "Assets/UI/icons.png", "sprite": "coin_big"},   one sprite of a sheet
                                        "bg":    {"file": "Assets/UI/bg.png", "max": 1400},               shrinks a big one
                                        "@font": "Assets/Fonts/Game.ttf",
                                        "@logic": "Mockups/Shop/ShopLogic.cs"}                       plain C# that the page runs too (logic.md); a list for several
              Paths start at the project folder. The 9-slice border comes from the sprite's import settings.
  art/        stand-ins made for this preview; the key is the file name
Writes <folder>/preview.html. Needs pillow.
"""
import argparse
import base64
import io
import json
import os
import re
import sys
from pathlib import Path

from PIL import Image

HERE = Path(__file__).resolve().parent
NUMBER = r"(-?[\d.]+(?:e-?\d+)?)"


LIBRARY = Path(os.environ.get("GAME_FEEL_LIBRARY") or HERE.parents[1] / "library")


def stop(text):
    sys.exit("ERROR: " + text)


def project_root(folder):
    for parent in [folder, *folder.parents]:
        if (parent / "Assets").is_dir() and (parent / "ProjectSettings").is_dir():
            return parent
    return Path.cwd()


def numbers(names, text):
    return [float(v) for v in re.search(r",? *".join(rf"{n}: {NUMBER}" for n in names), text).groups()]


def sprite_info(path, sprite):
    """(rectangle in the picture or None, border as left, bottom, right, top) from the picture's .meta file."""
    meta = Path(str(path) + ".meta")
    text = meta.read_text(encoding="utf8") if meta.exists() else ""
    if not sprite:
        found = re.search(r"spriteBorder: \{(.+?)\}", text)
        return None, numbers("xyzw", found.group(1)) if found else [0, 0, 0, 0]
    names = []
    for block in re.split(r"\n    - serializedVersion", text.split("spriteSheet:")[-1])[1:]:
        name = re.search(r"\n      name: (.+)", block)
        if not name:
            continue
        names.append(name.group(1).strip().strip("'\""))
        if names[-1] == sprite:
            rect = [float(re.search(rf"\n        {n}: {NUMBER}", block).group(1)) for n in ("x", "y", "width", "height")]
            border = re.search(r"\n      border: \{(.+?)\}", block)
            return rect, numbers("xyzw", border.group(1)) if border else [0, 0, 0, 0]
    stop(f'{path} has no sprite "{sprite}". It has: {", ".join(names) or "none"}')


def entry(path, sprite=None, largest=None, file=None):
    if not path.exists():
        stop(f"{path} does not exist")
    rect, (left, bottom, right, top) = sprite_info(path, sprite)
    image = Image.open(path).convert("RGBA")
    if rect:
        x, y, w, h = rect
        image = image.crop((round(x), round(image.height - y - h), round(x + w), round(image.height - y)))
    item = {"w": image.width, "h": image.height}
    if largest and max(image.size) > largest:
        before = image.width
        image.thumbnail((largest, largest), Image.LANCZOS)
        item["r"] = image.width / before
    data = io.BytesIO()
    image.save(data, "WEBP", lossless=True)
    item["src"] = "data:image/webp;base64," + base64.b64encode(data.getvalue()).decode()
    meta = Path(str(path) + ".meta")
    per_unit = re.search(rf"spritePixelsToUnits: {NUMBER}", meta.read_text(encoding="utf8")) if meta.exists() else None
    if per_unit and float(per_unit.group(1)) not in (0, 100):
        item["u"] = 100 / float(per_unit.group(1))  # a canvas counts 100 picture pixels as one unit
    if left or bottom or right or top:
        item["b"] = [top, right, bottom, left]  # the browser's order
    if file:
        item["file"] = file + ("#" + sprite if sprite else "")
    return item


def library():
    """Every piece and chain, by kind and name, with what this project learned."""
    if not (LIBRARY / "lib.py").exists():
        return {}
    sys.path.insert(0, str(LIBRARY))
    import lib
    found = lib.everything()
    return {kind: found[kind] for kind in lib.KINDS}


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("folder", type=Path, nargs="?")
    parser.add_argument("--library", action="store_true")
    parser.add_argument("--out", type=Path)
    args = parser.parse_args()
    pieces = library()
    if args.library:
        if not pieces:
            stop(f"the library is not in {LIBRARY}. Install the agent workflow again (run workflow.setup).")
        write((args.out or Path("library.html")).resolve(), {}, "", "", pieces, HERE / "gallery.js")
        return
    if not args.folder:
        stop("which folder? The page.js is in it.")
    folder = args.folder.resolve()
    if not (folder / "page.js").exists():
        stop(f"{folder} has no page.js")
    root, art, font, font_file, logic = project_root(folder), {}, "", "", ""
    sys.path.insert(0, str(HERE))
    listed = folder / "art.json"
    for key, value in (json.loads(listed.read_text(encoding="utf-8-sig")) if listed.exists() else {}).items():
        value = value if isinstance(value, dict) else {"file": value}
        if key == "@logic":
            import csharp
            files = [root / f for f in ([value["file"]] if isinstance(value.get("file"), str) else value["file"])]
            for path in files:
                if not path.exists():
                    stop(f"the logic {path} does not exist")
            logic = csharp.to_javascript(files)
        elif key == "@font":
            path = root / value["file"]
            if not path.exists():
                stop(f"the font {path} does not exist")
            font_file = value["file"]
            font = "data:font/%s;base64,%s" % (path.suffix[1:].lower(), base64.b64encode(path.read_bytes()).decode())
        else:
            art[key] = entry(root / value["file"], value.get("sprite"), value.get("max"), value["file"])
    for path in sorted((folder / "art").glob("*.png")):
        if path.stem in art:
            stop(f'"{path.stem}" is in art.json and in art/. Give one of them another name.')
        art[path.stem] = entry(path)

    write(args.out or folder / "preview.html", art, font, font_file, pieces, folder / "page.js", logic)


def write(out, art, font, font_file, pieces, script, logic=""):
    safe = lambda text: text.replace("</script", "<\\/script")
    read = lambda name: (HERE / name).read_text(encoding="utf8")
    page = "\n".join([
        "<!doctype html>", '<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">',
        "<title>Preview</title>", "<style>", '@font-face{font-family:Game;src:url("%s")}' % font if font else "",
        read("preview.css"), "</style></head><body>",
        "<script>window.PREVIEW_ART = %s; window.PREVIEW_FONT = %s; window.PREVIEW_LIBRARY = %s; window.PREVIEW_LOGIC = %s;</script>" % (safe(json.dumps(art)), json.dumps(font_file) if font else "false", safe(json.dumps(pieces)), safe(json.dumps(logic))),
        "<script>", safe(read("preview.js")), "</script>", "<script>", safe(read("library.js")), "</script>", "<script>", safe(read("rules.js")), "</script>", "<script>", safe(read("csharp.js")), safe(read("logic.js")), "</script>",
        "<script>", "addEventListener('error', e => { const p = document.createElement('pre'); p.className = 'fail'; p.textContent = e.message + ' (page.js line ' + (e.lineno - PAGE_START) + ')'; document.body.append(p); });", "</script>",
        "<script>", "/*page*/", safe(script.read_text(encoding="utf-8-sig")), "</script></body></html>"])
    page = page.replace("PAGE_START", str(page[:page.index("/*page*/")].count("\n") + 1), 1)
    out.write_text(page, encoding="utf8", newline="\n")
    count = sum(map(len, pieces.values()))
    print(f"{out}  {out.stat().st_size / 1e6:.1f} MB, {len(art)} pictures, font: {'yes' if font else 'NO, the browser font is used'}, library: {f'{count} pieces' if count else 'none'}")


if __name__ == "__main__":
    main()

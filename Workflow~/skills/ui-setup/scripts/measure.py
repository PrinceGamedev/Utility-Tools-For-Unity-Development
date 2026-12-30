"""
measure.py — read positions, sizes and colours off a UI reference or a capture, instead of estimating.

  python .claude/skills/ui-setup/scripts/measure.py <command> ...

Positions are printed in pixels AND as canvas coordinates (origin at the image centre, y up):
canvas x = px - width/2, canvas y = height/2 - py. Regions are x0,y0,x1,y1 in pixels.

  match  REF SPRITE|FOLDER [...] [--region R] [--scales LO:HI]
         Where each sprite sits on REF. "rms" near 0 = exact. --scales tries sizes (e.g. 0.4:0.6) for art
         drawn smaller than its file. Reliable for detailed sprites (letters, icons); NOT for flat panels.
  text   IMG R [--min 235] [--cap 0.7]
         The box of the white letters in R, their height and centre. Font size = capital height / --cap, the
         font's own capital height divided by its size (measure it once per font).
  color  IMG R R,G,B [--tol 14]
         The box of everything within --tol of that colour (a border, a rim, a fill).
  colors IMG R [--top 8]
         The most common colours in R (outline, body, background).
  line   IMG Y0,Y1
         A text + badge line: left / right margins, how far its centre is from the image's, and the gaps
         between its parts. Run it on captures with 1, 2 and 3 digit values.
  same   REF CAPTURE NAME:R [NAME:R ...]
         For each named region: how much the capture differs, and the shift at which it differs least.
         "in place" = shift 0,0. "2 right, 1 down" = the capture's part sits that much too far. Up to 6 px.
  pair   REF CAPTURE R OUT.png [--scale 3] [--shift DY]
         The same region of both, stacked (reference on top), enlarged — for looking at corners and edges.
         --shift moves the capture's region down by DY pixels (when your layout sits higher / lower).

If a printed box touches the region's edge, the region clipped it: widen the region and measure again.
"""
import pathlib
import sys

import numpy as np
from PIL import Image


def load(path):
    return np.asarray(Image.open(path).convert("RGB")).astype(int)


def region(text, shape):
    if text is None:
        return 0, 0, shape[1], shape[0]
    x0, y0, x1, y1 = (int(v) for v in text.split(","))
    return x0, y0, x1, y1


def option(name, default=None):
    if name in sys.argv:
        return sys.argv[sys.argv.index(name) + 1]
    return default


def report(label, img, xs, ys, x0, y0, reg):
    h, w = img.shape[:2]
    if len(xs) == 0:
        print(f"{label}: nothing found")
        return
    bx0, bx1, by0, by1 = xs.min() + x0, xs.max() + x0 + 1, ys.min() + y0, ys.max() + y0 + 1
    clipped = bx0 <= reg[0] or by0 <= reg[1] or bx1 >= reg[2] or by1 >= reg[3]
    print(f"{label}: x {bx0}..{bx1}  y {by0}..{by1}  size {bx1 - bx0}x{by1 - by0}  "
          f"centre on canvas ({(bx0 + bx1) / 2 - w / 2:.1f}, {h / 2 - (by0 + by1) / 2:.1f})"
          + ("   <-- TOUCHES THE REGION'S EDGE: widen the region" if clipped else ""))


def cmd_match(args):
    import cv2
    ref = cv2.imread(args[0], cv2.IMREAD_UNCHANGED)[..., :3].astype(np.float32)
    h, w = ref.shape[:2]
    x0, y0, x1, y1 = region(option("--region"), ref.shape)
    lo, hi = (float(v) for v in option("--scales", "1:1").split(":"))
    scales = [1.0] if lo == hi else list(np.arange(lo, hi + 1e-6, 0.005))
    area = ref[y0:y1, x0:x1]
    paths = [f for a in args[1:] for f in (sorted(map(str, pathlib.Path(a).rglob("*.png"))) if pathlib.Path(a).is_dir() else [a])]
    for path in paths:
        sprite = cv2.imread(path, cv2.IMREAD_UNCHANGED)
        best = None
        for s in scales:
            t = sprite if s == 1.0 else cv2.resize(sprite, None, fx=s, fy=s, interpolation=cv2.INTER_AREA)
            if t.shape[0] > area.shape[0] or t.shape[1] > area.shape[1]:
                continue
            mask = (t[..., 3] > 250).astype(np.float32) if t.shape[2] == 4 else np.ones(t.shape[:2], np.float32)
            if mask.sum() < 30:
                continue
            r = cv2.matchTemplate(area, t[..., :3].astype(np.float32), cv2.TM_SQDIFF, mask=np.dstack([mask] * 3))
            v, _, loc, _ = cv2.minMaxLoc(r / max(1.0, mask.sum() * 3))
            if best is None or v < best[0]:
                best = (v, s, loc[0] + x0, loc[1] + y0, t.shape[1], t.shape[0])
        if best is None:
            print(f"{path}: larger than the region, or see-through everywhere")
            continue
        v, s, x, y, tw, th = best
        print(f"{path.replace(chr(92), '/').split('/')[-1]:28} rms {v ** 0.5:6.1f}  scale {s:.3f}  x {x}..{x + tw}  y {y}..{y + th}  "
              f"size {tw}x{th}  centre on canvas ({x + tw / 2 - w / 2:.1f}, {h / 2 - (y + th / 2):.1f})")


def cmd_text(args):
    img = load(args[0])
    reg = region(args[1], img.shape)
    x0, y0, x1, y1 = reg
    m = img[y0:y1, x0:x1].min(2) > int(option("--min", "235"))
    ys, xs = np.where(m)
    report("white letters", img, xs, ys, x0, y0, reg)
    if len(ys):
        height, cap = ys.max() - ys.min() + 1, option("--cap")
        size = f"font size about {height / float(cap):.0f}" if cap else "give --cap to get the font size"
        print(f"  height {height} px -> {size}, if that is a capital's height")


def cmd_color(args):
    img = load(args[0])
    reg = region(args[1], img.shape)
    x0, y0, x1, y1 = reg
    rgb = np.array([int(v) for v in args[2].split(",")])
    m = np.abs(img[y0:y1, x0:x1] - rgb).max(2) <= int(option("--tol", "14"))
    ys, xs = np.where(m)
    report(f"colour {tuple(int(v) for v in rgb)}", img, xs, ys, x0, y0, reg)


def cmd_colors(args):
    from collections import Counter
    img = load(args[0])
    x0, y0, x1, y1 = region(args[1], img.shape)
    q = 6
    counts = Counter(map(tuple, (img[y0:y1, x0:x1].reshape(-1, 3) // q * q + q // 2)))
    total = sum(counts.values())
    for rgb, n in counts.most_common(int(option("--top", "8"))):
        print(f"  {tuple(int(v) for v in rgb)}  {100 * n / total:5.1f} %")


def cmd_line(args):
    img = load(args[0])
    y0, y1 = (int(v) for v in args[1].split(","))
    a = img[y0:y1]
    bg = np.median(a[:, :30].reshape(-1, 3), axis=0)
    cols = np.where((np.abs(a - bg).max(2) > 40).any(0))[0]
    if len(cols) == 0:
        print("nothing but background in those rows")
        return
    w = img.shape[1]
    left, right = cols.min(), w - cols.max() - 1
    print(f"margins: left {left}  right {right}  -> centre is {((cols.min() + cols.max() + 1) / 2 - w / 2):+.1f} px from the image's centre")
    gaps, prev = [], cols[0]
    for x in cols[1:]:
        if x - prev > 6:
            gaps.append((prev + 1, x - prev - 1))
        prev = x
    print("gaps of background wider than 6 px inside the line (x, width):", [(int(x), int(n)) for x, n in gaps] if gaps else "none")


def cmd_same(args):
    ref, cap = load(args[0]), load(args[1])
    if ref.shape != cap.shape:
        sys.exit(f"different sizes: {ref.shape[1]}x{ref.shape[0]} and {cap.shape[1]}x{cap.shape[0]}. Take the capture at the design's size.")
    reach, h, w = 6, ref.shape[0], ref.shape[1]
    for arg in args[2:]:
        name, _, box = arg.rpartition(":")
        x0, y0, x1, y1 = region(box, ref.shape)
        part = ref[y0:y1, x0:x1]
        tried = []
        for dy in range(-reach, reach + 1):
            for dx in range(-reach, reach + 1):
                if x0 + dx >= 0 and y0 + dy >= 0 and x1 + dx <= w and y1 + dy <= h:
                    tried.append((np.abs(part - cap[y0 + dy:y1 + dy, x0 + dx:x1 + dx]).mean(), abs(dx) + abs(dy), dx, dy))
        now = next(t[0] for t in tried if t[1] == 0)
        best, _, dx, dy = min(tried)
        words = [f"{abs(dx)} {'right' if dx > 0 else 'left'}"] * (dx != 0) + [f"{abs(dy)} {'down' if dy > 0 else 'up'}"] * (dy != 0)
        print(f"{name or box}: differs {now:.2f} of 255, " + (f"sits {', '.join(words)} (there {best:.2f})" if words else "in place"))


def cmd_pair(args):
    ref, cap = Image.open(args[0]).convert("RGB"), Image.open(args[1]).convert("RGB")
    x0, y0, x1, y1 = (int(v) for v in args[2].split(","))
    scale, shift = int(option("--scale", "3")), int(option("--shift", "0"))
    a, b = ref.crop((x0, y0, x1, y1)), cap.crop((x0, y0 + shift, x1, y1 + shift))
    out = Image.new("RGB", (a.width, a.height * 2 + 4), (0, 255, 255))
    out.paste(a, (0, 0))
    out.paste(b, (0, a.height + 4))
    out.resize((out.width * scale, out.height * scale), Image.LANCZOS).save(args[3])
    print(f"wrote {args[3]} (reference on top, capture below, x{scale})")


COMMANDS = {"match": cmd_match, "text": cmd_text, "color": cmd_color, "colors": cmd_colors, "line": cmd_line, "same": cmd_same, "pair": cmd_pair}

if __name__ == "__main__":
    if len(sys.argv) < 2 or sys.argv[1] not in COMMANDS:
        print(__doc__)
        sys.exit(0)
    flags = {"--region", "--scales", "--min", "--cap", "--tol", "--top", "--scale", "--shift"}
    rest, skip = [], False
    for arg in sys.argv[2:]:
        if skip:
            skip = False
        elif arg in flags:
            skip = True
        else:
            rest.append(arg)
    COMMANDS[sys.argv[1]](rest)

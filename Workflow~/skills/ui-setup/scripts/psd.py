"""
psd.py - every layer of an artist's PSD, hidden ones too: where it sits, how large it is, and for texts the font size and colour.

  python .claude/skills/ui-setup/scripts/psd.py FILE.psd [FILE.psd ...] [--find WORD]

One line for each layer, the lowest first. x and y are its top left corner in pixels, y down. (off) = hidden, often another state.
Groups are shown as "[name" where they begin and "]" where they end; a layer in a hidden group is (off) too.
TEXT gives the size in pixels as it is drawn. FX names the layer effects (shadow, stroke, glow, ...). Needs only Python.
"""
import re
import struct
import sys

EFFECTS = {b"DrSh": "drop-shadow", b"IrSh": "inner-shadow", b"OrGl": "outer-glow", b"IrGl": "inner-glow", b"ebbl": "bevel", b"SoFi": "colour", b"GrFl": "gradient", b"FrFX": "stroke"}


class Reader:
    def __init__(self, data):
        self.data, self.at = data, 0

    def take(self, n):
        self.at += n
        return self.data[self.at - n:self.at]

    def number(self, form):
        return struct.unpack(">" + form, self.take(struct.calcsize(">" + form)))[0]


def blocks(data):
    """The tagged blocks after a layer's name: {key: content}."""
    out, r = {}, Reader(data)
    while r.at + 12 <= len(data) and r.take(4) in (b"8BIM", b"8B64"):
        key, size = r.take(4), r.number("I")
        out[key] = r.take(size)
        while r.at < len(data) and data[r.at:r.at + 1] == b"\0":  # some writers fill up to 4
            r.at += 1
    return out


def text_of(block):
    """Size and colour of a text layer, from its engine data."""
    a, b = struct.unpack(">2d", block[2:18])
    scale = (a * a + b * b) ** 0.5
    sizes = [float(x) for x in re.findall(rb"/FontSize ([\d.]+)", block)]
    fill = re.search(rb"/FillColor\s*<<.*?/Values \[\s*([\d. ]+)\]", block, re.S)
    colour = [round(float(x) * 255) for x in fill[1].split()[1:4]] if fill else None
    return "TEXT" + (f" size {sizes[0] * scale:.1f}" if sizes else "") + (f" colour {','.join(map(str, colour))}" if colour and len(colour) == 3 else "")


def switched_on(block, key):
    """Photoshop writes every effect a layer ever had, most of them switched off."""
    return b"masterFXSwitchbool\0" not in block and re.search(re.escape(key) + rb"Objc.{0,120}?enabbool\x01", block, re.S) is not None


def layers(data):
    """(shown, depth, name, x, y, w, h, opacity, extra) of every layer, the lowest first."""
    r = Reader(data)
    if r.take(4) != b"8BPS":
        raise ValueError("not a PSD file")
    if r.number("H") != 1:
        raise ValueError("a PSB (large document) can't be read: ask for a PSD")
    r.at = 26
    for _ in range(2):  # colour table, resources
        r.take(r.number("I"))
    if r.number("I") == 0 or r.number("I") == 0:
        return []
    raw = []
    for _ in range(abs(r.number("h"))):
        top, left, bottom, right = (r.number("i") for _ in range(4))
        r.take(6 * r.number("H"))  # channels
        r.take(8)                  # signature, blend mode
        opacity = r.number("B")
        r.take(1)
        flags = r.number("B")
        r.take(1)
        end = r.number("I") + r.at
        for _ in range(2):         # mask, blending ranges
            r.take(r.number("I"))
        size = r.number("B")
        name = r.take(size).decode("latin-1")
        r.take(-(size + 1) % 4)
        found = blocks(data[r.at:end])
        r.at = end
        if b"luni" in found:
            count = struct.unpack(">I", found[b"luni"][:4])[0]
            name = found[b"luni"][4:4 + 2 * count].decode("utf-16-be").rstrip("\0")
        section = struct.unpack(">I", found[b"lsct"][:4])[0] if b"lsct" in found else 0
        extra = []
        if b"TySh" in found:
            extra.append(text_of(found[b"TySh"]))
        effects = [word for key, word in EFFECTS.items() if switched_on(found.get(b"lfx2", b""), key)]
        if effects:
            extra.append("FX " + ",".join(effects))
        raw.append((not flags & 2, section, name, left, top, right - left, bottom - top, round(opacity / 2.55), " ".join(extra)))

    # Listed from the top: a group's own line (1, 2) comes before its layers, its end (3) after them.
    out, groups = [], []
    for shown, section, name, *rest in reversed(raw):
        if section == 3:
            open_, title = groups.pop() if groups else (True, "")
            out.append((open_, len(groups), "[" + title, None, None, None, None, None, ""))
            continue
        visible = shown and all(g[0] for g in groups)
        if section in (1, 2):
            out.append((visible, len(groups), "]", None, None, None, None, None, ""))
            groups.append((visible, name))
            continue
        out.append((visible, len(groups), name, *rest))
    return out[::-1]


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    args = sys.argv[1:]
    word = args.pop(args.index("--find") + 1).lower() if "--find" in args else ""
    files = [a for a in args if a != "--find"]
    if not files:
        print(__doc__)
        return
    for path in files:
        print("==", path)
        try:
            rows = layers(open(path, "rb").read())
        except struct.error:
            print("   damaged: the file ends too early")
            continue
        except ValueError as e:
            print(f"   {e}")
            continue
        for shown, depth, name, x, y, w, h, opacity, extra in rows:
            if word and word not in name.lower():
                continue
            place = "" if x is None else f"  x {x} y {y} w {w} h {h}" + (f" opacity {opacity}%" if opacity < 100 else "")
            print("  " * (depth + 1) + ("" if shown else "(off) ") + name + place + (f"  {extra}" if extra else ""))


if __name__ == "__main__":
    main()

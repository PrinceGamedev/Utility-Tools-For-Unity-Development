"""Tests for the written rules the preview check measures (Workflow~/workflow/preview/rules.js). Run: python Tests~/test_rules.py
The first ones are corrections a person really had to give although the rule was written down."""
import os
import re
import shutil
import subprocess
import sys
import unittest
from concurrent.futures import ThreadPoolExecutor

from PIL import Image, ImageDraw, ImageFilter

import test_preview

PAGE = """Preview.start({ title: "t", code: "T", size: [1080, 1920], background: "#203050", shapes: [], CONFIG
  versions: [{ id: "A" }], build(s, { version, state, moment }) { BODY } });"""
MOMENTS = 'moments: [{ id: "claim" }, { id: "level" }],'


class RuleTests(test_preview.PreviewTests):
    # only this file's own tests
    for name in [n for n in dir(test_preview.PreviewTests) if n.startswith("test_")]:
        locals()[name] = None
    del name

    def rules(self, body, config="", where="p"):
        """The names of the rules that are broken."""
        folder = self.root / "Previews" / where
        folder.mkdir(exist_ok=True)
        (folder / "page.js").write_text(PAGE.replace("CONFIG", config).replace("BODY", body), encoding="utf8")
        self.tool("build.py", folder)
        r = subprocess.run([sys.executable, test_preview.TOOLS / "film.py", "check", folder / "preview.html"], capture_output=True, text=True, encoding="utf8", timeout=60, env={**os.environ, "PYTHONIOENCODING": "utf8", "PYTHONDONTWRITEBYTECODE": "1"})
        self.last = r.stdout + r.stderr
        self.assertIn("RULES BROKEN", self.last)
        found = set(re.findall(r"\[(\w+)\]   \[", self.last)) | ({"same"} if "each kind of moment" in self.last else set())
        self.assertEqual(int(bool(found) or "WRONG: 0" not in self.last), r.returncode, self.last)
        return found, self.last

    def every(self, cases):
        """cases: [(rules expected, body, config)], several at once."""
        with ThreadPoolExecutor(4) as pool:
            for (wanted, body, _), (found, text) in zip(cases, pool.map(lambda c: self.rules(c[1][1], c[1][2], f"p{c[0]}"), enumerate(cases))):
                with self.subTest(body[:90]):
                    self.assertEqual(wanted, found, text)

    def star(self, outlined):
        size, points = 200, [(100, 8), (127, 72), (194, 76), (142, 119), (160, 188), (100, 150), (40, 188), (58, 119), (6, 76), (73, 72)]
        image = Image.new("RGBA", (size, size), (0, 0, 0, 0))
        draw = ImageDraw.Draw(image)
        if outlined:
            draw.polygon(points, fill="#7a3b00")
            points = [((x - 100) * .74 + 100, (y - 104) * .74 + 104) for x, y in points]
        draw.polygon(points, fill="#ffd84a")
        return image

    def test_the_four_corrections_that_were_rules_already(self):
        burst = 's.particles("b", { picture: "glow", count: 9 }, 0, [540, 900]);'
        self.every([
            ({"shine"}, 'const t = s.box("title", { x: 540, y: 300, w: 600, h: 120 }); s.move(s.box("title_shine", { in: t, x: 300, y: 60, w: 40, h: 120 }), { x: [-300, 300] }, 0, .5);', ""),
            (set(), 'const t = s.box("title", { x: 540, y: 300, w: 600, h: 120 }); s.move(s.box("title_shine", { in: t, x: 300, y: 60, w: 40, h: 120 }), { x: [-300, 300] }, 0, .5);', 'asked: { shine: "Add shine" },'),
            ({"same"}, burst, MOMENTS),
            (set(), burst, 'moments: [{ id: "hit" }, { id: "many", same: "hit" }],'),
        ])
        for name, outlined, wanted in (("dust", True, {"outline"}), ("bits", False, set()), ("star", False, {"starburst"})):
            image = self.star(outlined)
            folder = self.root / "Previews" / name / "art"
            folder.mkdir(parents=True)
            image.save(folder / f"{name}.png")
            found, text = self.rules(f's.particles("b", {{ picture: "{name}", count: 9 }}, 0, [540, 900]);', "", name)
            self.assertEqual(wanted, found, text)

    def test_light_and_particles(self):
        for name, blur in (("glow_cut", 0), ("glow_soft", 14)):
            folder = self.root / "Previews" / name / "art"
            folder.mkdir(parents=True)
            image = Image.new("RGBA", (120, 120), (255, 230, 150, 0))
            ImageDraw.Draw(image).ellipse((0, 0, 119, 119) if not blur else (38, 38, 82, 82), fill=(255, 230, 150, 200))
            image.filter(ImageFilter.GaussianBlur(blur)).save(folder / f"{name}.png")
            found, text = self.rules(f's.picture("{name}", {{ x: 540, y: 900, w: 400 }});', "", name)
            self.assertEqual({"edge"} if not blur else set(), found, text)
        folder = self.root / "Previews/parked/art"
        folder.mkdir(parents=True)
        shutil.copy(self.root / "Previews/glow_soft/art/glow_soft.png", folder / "glow.png")
        chest = 'const c = s.box("chest", { x: 540, y: 900, w: 200, h: 200 }); s.move(c, { lift: [0, 160] }, 0, .5, "Linear");'
        self.assertEqual({"parked"}, self.rules('s.picture("glow", { x: 540, y: 900, w: 500 });' + chest, "", "parked")[0], self.last)
        light = 's.particles("l", { picture: "glow", count: 5, light: true }, 0, [540, 900]);'
        self.every([
            ({"ring"}, 'const r = s.box("wave", { x: 540, y: 900, w: 100, h: 100, round: 50, line: [6, "#ffffff"], colour: "#00000000" }); s.move(r, { scale: [.5, 3], alpha: [1, 0] }, 0, .4);', ""),
            ({"burns"}, 's.box("card", { x: 540, y: 900, w: 600, h: 600, colour: "#fff4dc" });' + light, ""),
            (set(), 's.box("card", { x: 540, y: 900, w: 600, h: 600, colour: "#234a8f" });' + light, ""),
            ({"soft"}, 's.particles("l", { picture: "glow", count: 5, fadeOut: 0 }, 0, [540, 900]);', ""),
            (set(), 's.particles("l", { picture: "chip", count: 5, fadeIn: 0, grow: [1, 1, .2] }, 0, [540, 900]);', ""),
            ({"cover"}, 's.text("prize", "500", { x: 540, y: 900, size: 90 }); s.particles("l", { picture: "glow", count: 20, size: [200, 260], speed: [0, 20], life: [.8, 1] }, 0, [540, 900]);', ""),
            (set(), 's.text("prize", "500", { x: 540, y: 900, size: 90 }); s.particles("l", { picture: "glow", count: 6, size: [20, 26], speed: [300, 400] }, 0, [540, 900]);', ""),
        ])

    def test_motion(self):
        self.every([
            ({"whole"}, 'const g = s.box("page", { x: 540, y: 960, w: 1080, h: 1920, colour: "#456" }); s.move(g, { scale: [.8, 1] }, 0, .3);', ""),
            (set(), 'const g = s.box("panel", { x: 540, y: 960, w: 800, h: 900, colour: "#456" }); s.move(g, { scale: [.8, 1] }, 0, .3, "OutBack");', ""),
            ({"bounce"}, 's.move(s.box("b", { x: 540, y: 900, w: 90, h: 90 }), { y: [-300, 0] }, 0, .6, "OutBounce");', ""),
            ({"moving"}, 's.loop(s.box("b", { x: 540, y: 900, w: 90, h: 90 }), { turn: [0, 4] }, 0, .6);', ""),
            (set(), 's.loop(s.box("b", { x: 540, y: 900, w: 90, h: 90 }), { turn: [0, 4] }, 0, .6);', 'asked: { moving: "it should look alive" },'),
            ({"face"}, 's.move(s.box("face", { x: 540, y: 900, w: 90, h: 90 }), { scaleY: [1, .8] }, 0, .2);', ""),
            ({"long"}, 's.move(s.box("b", { x: 540, y: 900, w: 90, h: 90 }), { alpha: [0, 1] }, 1.4, .3);', ""),
        ])

    def test_centring(self):
        button = 'const b = s.box("claim", { x: 540, y: 900, w: 460, h: 150 });'
        self.every([
            (set(), button + 's.text("label", "Claim", { in: b, x: 230, y: 75, size: 64, w: 410 });', ""),
            ({"centre"}, button + 's.text("label", "Claim", { in: b, x: 230, y: 62, size: 64, w: 410 });', ""),
            ({"centre"}, button + 's.box("icon", { in: b, x: 100, y: 75, w: 70, h: 70 }); s.text("label", "Claim", { in: b, x: 260, y: 73, size: 64 });', ""),
            (set(), button + 's.row("both", { in: b, x: 230, y: 73, gap: 16 }, [{ picture: "none", h: 70, w: 70 }, { text: "Claim", size: 64 }]);'.replace('{ picture: "none", h: 70, w: 70 }, ', ""), ""),
            ({"centre"}, 's.box("panel", { x: 548, y: 900, w: 700, h: 500 });', ""),
            (set(), 's.box("corner", { x: 160, y: 200, w: 100, h: 100 });', ""),
            ({"gaps"}, 'const p = s.box("panel", { x: 540, y: 900, w: 900, h: 400 }); [130, 290, 460].forEach((x, i) => s.box("day" + i, { in: p, x: x + 155, y: 200, w: 120, h: 120 }));', ""),
        ])

    def test_every_screen_is_looked_at_on_a_tablet(self):
        folder = self.root / "Previews/shapes"
        folder.mkdir()
        (folder / "page.js").write_text(PAGE.replace("shapes: [],", "").replace("CONFIG", "").replace("BODY", 's.text("low", "Hello", { x: 540, y: 1850, size: 60 });'), encoding="utf8")
        self.tool("build.py", folder)
        text = self.tool("film.py", "check", folder / "preview.html", ok=False)
        self.assertIn('text "low" is partly off the screen   [A / normal / open / tablet]', text)
        self.assertIn("checked 3 combinations", text)

    def test_a_page_made_by_hand_is_not_called_good(self):
        page = self.root / "Previews/hand.html"
        page.write_text("<script>const titleShine = 1; star('x')</script>", encoding="utf8")
        text = self.tool("film.py", "check", page, ok=False)
        self.assertIn("NOT PROVED", text)
        self.assertIn("Move it onto the kit", text)
        self.assertIn("shine: shine", text)


if __name__ == "__main__":
    unittest.main()

"""Tests for the browser previews (Workflow~/workflow/preview). Run: python Tests~/test_preview.py
Needs pillow and a browser, like the tools themselves."""
import json
import os
import math
import pathlib
import shutil
import subprocess
import sys
import tempfile
import unittest
from concurrent.futures import ThreadPoolExecutor

from PIL import Image

KIT = pathlib.Path(__file__).resolve().parents[1] / "Workflow~"
TOOLS = KIT / "workflow/preview"
PAGE = """Preview.start({ title: "t", code: "T", size: [400, 800], shapes: [], background: "#203050",
  versions: [{ id: "A", name: "a" }, { id: "B", name: "b" }],
  build(s, { version }) { BODY } });"""


class PreviewTests(unittest.TestCase):
    def setUp(self):
        self.temp = pathlib.Path(tempfile.mkdtemp())
        self.root = self.temp / "game with space"
        (self.root / "ProjectSettings").mkdir(parents=True)
        (self.root / "Assets").mkdir()
        self.folder = self.root / "Previews/Win"
        self.folder.mkdir(parents=True)
        self.page = self.folder / "preview.html"
        self.library = self.temp / "library"  # never the one on this computer

    def tearDown(self):
        shutil.rmtree(self.temp, ignore_errors=True)

    def tool(self, name, *args, ok=True):
        r = subprocess.run([sys.executable, TOOLS / name, *map(str, args)], capture_output=True, text=True, encoding="utf8", timeout=60,
                           env={**os.environ, "PYTHONIOENCODING": "utf8", "PYTHONDONTWRITEBYTECODE": "1", "GAME_FEEL_LIBRARY": str(self.library)})
        self.assertEqual(ok, r.returncode == 0, r.stdout + r.stderr)
        return r.stdout + r.stderr

    def build(self, body, page=PAGE):
        (self.folder / "page.js").write_text(page.replace("BODY", body), encoding="utf8")
        return self.tool("build.py", self.folder)

    def numbers(self, version="A"):
        return json.loads(self.tool("film.py", "numbers", self.page, "--version", version))

    def test_every_starter_is_without_mistakes(self):
        def one(skill):
            folder = self.root / "Previews" / skill
            folder.mkdir()
            (folder / "page.js").write_text((KIT / "skills" / skill / "starter.js").read_text(encoding="utf8"), encoding="utf8")
            self.tool("build.py", folder)
            return self.tool("film.py", "check", folder / "preview.html")
        with ThreadPoolExecutor() as pool:
            for text in pool.map(one, ("mockup", "animation-lab", "particle-lab")):
                self.assertIn("WRONG: 0", text)

    def test_pictures_come_with_their_border_and_a_sheet_is_cut(self):
        Image.new("RGBA", (60, 40), "red").save(self.root / "Assets/panel.png")
        (self.root / "Assets/panel.png.meta").write_text("  spriteBorder: {x: 10, y: 5, z: 12, w: 8}\n", encoding="utf8")
        sheet = Image.new("RGBA", (100, 100), "blue")
        sheet.paste("lime", (10, 60, 40, 80))  # 30 x 20, its foot 20 above the sheet's foot
        sheet.save(self.root / "Assets/icons.png")
        (self.root / "Assets/icons.png.meta").write_text(
            "  spriteSheet:\n    serializedVersion: 2\n    sprites:\n    - serializedVersion: 2\n      name: coin\n      rect:\n        serializedVersion: 2\n        x: 10\n        y: 20\n        width: 30\n"
            "        height: 20\n      border: {x: 0, y: 0, z: 0, w: 0}\n", encoding="utf8")
        (self.folder / "art.json").write_text(json.dumps({"panel": "Assets/panel.png", "coin": {"file": "Assets/icons.png", "sprite": "coin"}}), encoding="utf8")
        self.build('s.picture("panel", { x: 200, y: 200, w: 300 }); s.picture("coin", { x: 200, y: 600, w: 60 });')
        made = self.numbers()["parts"]
        self.assertEqual((300, 40), (made[0]["w"], made[0]["h"]), "a 9-sliced picture keeps its own height")
        self.assertEqual((60, 40, "Assets/icons.png#coin"), (made[1]["w"], made[1]["h"], made[1]["file"]))
        out = self.folder / "still.png"
        self.tool("film.py", "still", self.page, out, "--version", "A")
        shot = Image.open(out)
        self.assertEqual((400, 800), shot.size)
        self.assertEqual([(255, 0, 0), (0, 255, 0), (32, 48, 80)], [shot.getpixel(p) for p in ((200, 200), (200, 600), (5, 5))])
        (self.folder / "art.json").write_text(json.dumps({"coin": {"file": "Assets/icons.png", "sprite": "gem"}}), encoding="utf8")
        self.assertIn('no sprite "gem". It has: coin', self.tool("build.py", self.folder, ok=False))

    def test_check_finds_what_is_wrong(self):
        self.build("""
          const a = s.box("jumper", { x: 100, y: 100, w: 50, h: 50 }); s.move(a, { x: [0, 100] }, 0, .3); s.move(a, { x: [0, 50] }, .5, .3);
          const ok = s.box("smooth", { x: 100, y: 200, w: 50, h: 50 }); s.move(ok, { x: [0, 100] }, 0, .3); s.move(ok, { x: 50 }, .2, .3);
          s.button(s.box("hidden", { x: 200, y: 400, w: 120, h: 120 }), "x"); s.box("cover", { x: 200, y: 400, w: 200, h: 200 });
          s.button(s.box("outside", { x: 390, y: 600, w: 120, h: 120 }), "x"); s.button(s.box("tiny", { x: 60, y: 600, w: 40, h: 40 }), "x");
          s.button(s.box("under", { x: 60, y: 480, w: 110, h: 110 }), "x"); s.text("above", "WWWWWW", { x: 60, y: 480, size: 40, w: 110 });
          const card = s.box("card", { x: 200, y: 250, w: 150, h: 60 }); s.text("wide", "far too wide", { in: card, x: 75, y: 30, size: 40 });
          s.text("half", "half hidden", { x: 250, y: 160, size: 40 }); s.box("lid", { x: 200, y: 160, w: 100, h: 60 }); s.text("gone", "over the edge", { x: 390, y: 40, size: 30 });
          s.text("long", "a very long text that can not fit", { x: 200, y: 700, size: 60, w: 200 }); s.picture("nothing", { x: 200, y: 750 });
          s.particles("many", { count: 400 }, 0, [200, 200]);""")
        text = self.tool("film.py", "check", self.page, ok=False)
        for part in ('"jumper" jumps at 0.5 s', '"hidden" is covered by "cover"', '"outside" is partly off', '"tiny" is 40 x 40', 'text "long" is drawn at', '"nothing" is not in art.json', "400 particles alive", "PARTICLES alive at once, at most: A 400, B 400", '"under" is covered by "above"',
                     'text "wide" sticks out of "card"', 'text "half" is partly covered by "lid"', 'text "gone" is partly off the screen'):
            self.assertIn(part, text)
        self.assertNotIn('"smooth"', text)

    def test_a_mistake_in_the_page_is_told_and_not_hidden(self):
        self.build('s.move(s.box("a", { x: 1, y: 1, w: 9, h: 9 }), { wobble: 3 }, 0, 1);')
        self.assertIn('can\'t move "wobble"', self.tool("film.py", "check", self.page, ok=False))
        self.build("", page="Preview.start({ title: 'x', \n build(s) { s.box( } });")
        self.assertRegex(self.tool("film.py", "check", self.page, ok=False), r"SyntaxError.*page\.js line 2")
        self.build("")
        self.assertIn("no version Z. There are: A, B", self.tool("film.py", "sheet", self.page, self.folder / "x.png", "--versions", "A,Z", ok=False))
        self.build("", page="Preview.start({ title: 'x', versions: [], build(s) { } });")
        self.assertIn("versions is empty", self.tool("film.py", "check", self.page, ok=False))
        self.build("")
        self.assertIn('no version "Z". There are: A, B', self.tool("film.py", "still", self.page, self.folder / "x.png", "--version", "Z", ok=False))

    def test_numbers_are_what_was_written(self):
        self.build("""const g = s.group("g", { x: 200, y: 400 }), b = s.box("b", { in: g, x: 0, y: -50, w: 100, h: 60, colour: "#ff0000" });
          s.move(b, { scale: [0, 1] }, .1, .3, "OutBack", 2); s.particles("p", { count: 5, picture: "spark" }, .2, b);""")
        made = self.numbers()
        self.assertEqual([{"part": "b", "property": "scale", "from": 0, "to": 1, "at": .1, "seconds": .3, "ease": "OutBack", "overshoot": 2}], made["moves"])
        self.assertEqual(("g", 0, -50), tuple(made["parts"][1][k] for k in ("in", "x", "y")))
        self.assertEqual((5, [{"at": .2, "part": "b", "above": "b", "seed": 1000}], True, "spark"), tuple(made["effects"][0][k] for k in ("count", "starts", "follows", "picture")))
        self.assertEqual("T-A", made["prefix"])
        self.tool("film.py", "numbers", self.page, "--version", "A", "--out", self.folder / "picked.json")
        saved = json.loads((self.folder / "picked.json").read_text(encoding="utf8"))
        self.assertEqual("particle_spark.png", saved["effects"][0]["file"])
        self.assertEqual((128, 128), Image.open(self.folder / "particle_spark.png").size)

    def test_everything_drawn_is_in_the_numbers_and_scenery_is_not(self):
        self.build("""s.box("sky", { x: 1, y: 1, w: 9, h: 9, extra: true }); s.box("b", { x: 50, y: 50, w: 100, h: 60, line: [3, "#ffffff"], scale: 2, fill: .5, pivot: [.5, 1] });
          s.text("t", "7", { x: 50, y: 50, align: "left", before: "+", count: 7 }); s.row("r", { x: 200, y: 300 }, [{ text: "ab", size: 40 }, { text: "abcd", size: 40 }]);""")
        made = self.numbers()
        self.assertEqual("#203050", made["background"])
        parts = {p["name"]: p for p in made["parts"]}
        self.assertNotIn("sky", parts)
        self.assertEqual(({"units": 3, "colour": "#ffffff"}, 2, .5, [.5, 1]), tuple(parts["b"][k] for k in ("line", "scale", "fill", "pivot")))
        self.assertEqual(("left", "+", 7), tuple(parts["t"][k] for k in ("align", "before", "count")))
        left, right = parts["r 1"], parts["r 2"]
        self.assertAlmostEqual(-(left["x"] - left["w"] / 2), right["x"] + right["w"] / 2, delta=1, msg="a row is centred as one")

    def test_numbers_are_easy_for_unity(self):
        Image.new("RGBA", (30, 30), "red").save(self.root / "Assets/a.png")
        (self.folder / "art").mkdir()
        Image.new("RGBA", (30, 30), "blue").save(self.folder / "art/b.png")
        (self.folder / "art.json").write_text('{"a": "Assets/a.png"}', encoding="utf-8-sig")
        self.build("""s.box("dark", { x: s.w / 2, y: s.h / 2, w: s.w, h: s.h, colour: "rgba(0,0,0,.5)" }); const a = s.picture("a", { x: 50, y: 50 }); s.set(a, { picture: "b" }, .3);
          s.text("free", "Hello", { x: 100, y: 90, size: 40, align: "left", outline: [4, "red"], colour: "gold" }); s.button(a, "opens the shop");""")
        made = self.numbers()
        dark, a, free = made["parts"]
        self.assertEqual(("#00000080", True), (dark["colour"], dark["whole_screen"]))
        self.assertEqual(("Assets/a.png", {"does": "opens the shop"}), (a["file"], a["button"]))
        self.assertEqual([{"part": "a", "at": .3, "picture": "b", "file": "art/b.png"}], made["changes"])
        self.assertEqual(("#ffd700", {"units": 4, "colour": "#ff0000"}), (free["colour"], free["outline"]))
        self.assertGreater(free["w"], 50)
        self.assertAlmostEqual(100, free["x"] - free["w"] / 2, delta=.6, msg="its left edge is where it was put")

    def test_all_states_and_moments_are_exported_at_once(self):
        self.build('s.particles("p", { count: 2 }, 0, [9, 9]);', page=PAGE.replace("versions:", 'states: [{ id: "ready" }, { id: "full" }], moments: [{ id: "open" }, { id: "claim" }], versions:'))
        out = self.temp / "picked here"
        self.tool("film.py", "numbers", self.page, "--version", "B", "--all", out)
        self.assertEqual(["particle_dot.png", "picked_full_claim.json", "picked_full_open.json", "picked_ready_claim.json", "picked_ready_open.json"], sorted(p.name for p in out.iterdir()))
        self.assertEqual("T-B-full", json.loads((out / "picked_full_claim.json").read_text(encoding="utf8"))["prefix"])

    def test_moves_are_times_the_parts_own_look(self):
        self.build("""const b = s.box("b", { x: 200, y: 200, w: 200, h: 200, colour: "#ff0000", scale: .5, turn: 45 }); s.move(b, { scale: [0, 1], turn: [90, 0] }, 0, .2);""")
        out = self.folder / "s.png"
        self.tool("film.py", "still", self.page, out, "--version", "A")
        red = Image.open(out).split()[0].point(lambda v: 255 if v > 150 else 0).getbbox()
        self.assertAlmostEqual(100 * math.sqrt(2), red[2] - red[0], delta=3, msg="half its size, turned by 45 degrees")

    def test_what_is_not_seen_covers_nothing_and_what_appears_at_once_is_told(self):
        self.build("""s.button(s.box("play", { x: 200, y: 400, w: 120, h: 120 }), "x"); s.move(s.box("whiteFlash", { x: 200, y: 400, w: 400, h: 800 }), { alpha: [1, 0] }, 0, .2);
          const g = s.group("popup", { x: 200, y: 400, alpha: 0 }); s.button(s.box("ok", { in: g, x: 0, y: 0, w: 200, h: 200 }), "x");""")
        self.assertIn("WRONG: 0", self.tool("film.py", "check", self.page))
        self.build("""const p = s.box("pop", { x: 200, y: 400, w: 90, h: 90 }); s.move(p, { alpha: [1, 0] }, 0, .2); s.move(p, { alpha: [1, 1] }, .6, .1);
          const card = s.box("card", { x: 200, y: 100, w: 300, h: 100 }); s.box("lid", { x: 200, y: 100, w: 320, h: 120, colour: "#000" }); s.text("label", "hidden", { in: card, x: 150, y: 50, size: 40 });""")
        text = self.tool("film.py", "check", self.page, ok=False)
        self.assertIn('"pop" jumps at 0.6 s: alpha is 0', text)
        self.assertIn('text "label" is covered by "lid"', text)

    def test_the_same_effect_many_times_is_exported_once(self):
        self.build("""for (let i = 0; i < 8; i++) { s.particles("hit" + i, { picture: "dot", count: 3 }, i * .03, [20 * i, 5]); } s.particles("other", { picture: "dot", count: 4 }, 0, [0, 0]);""")
        effects = self.numbers()["effects"]
        self.assertEqual([("hit0", 8), ("other", 1)], [(e["name"], len(e["starts"])) for e in effects])
        self.assertEqual({"at": .21, "x": 140, "y": 5, "seed": 1679}, effects[0]["starts"][7])

    def test_odd_recipes_are_refused_with_a_reason(self):
        def one(case):
            recipe, reason = case
            page = self.temp / (str(abs(hash(recipe))) + ".html")
            folder = self.temp / str(abs(hash(recipe)))
            folder.mkdir()
            (folder / "page.js").write_text(PAGE.replace("BODY", f's.particles("p", {recipe}, 0, [9, 9]);'), encoding="utf8")
            self.tool("build.py", folder, "--out", page)
            self.assertIn(reason, self.tool("film.py", "check", page, ok=False))
        with ThreadPoolExecutor(4) as pool:
            list(pool.map(one, (("{ life: [.5] }", "life must be [least, most]"), ("{ grow: [1] }", "grow must be"), ('{ colours: ["rgb(255,0,0)"] }', "colours must be"), ("{ count: 0 }", "count must be"),
                                ('{ shape: "ring", radius: 9, angle: 3 }', "always fly outwards"), ("{ colour: 1 }", 'no such field "colour"'))))
        self.build('s.particles("p", {}, 0, [9, 9]); s.particles("p", { count: 3 }, 0, [9, 9]);')
        self.assertIn('two effects are called "p"', self.tool("film.py", "check", self.page, ok=False))

    def small_library(self):
        """A few pieces, each written for one rule of library.js."""
        number = lambda usual, low=None, high=None: {"what": "x", **({} if usual is None else {"default": usual}), **({} if low is None else {"min": low, "max": high})}
        kinds = {k: {} for k in ("motion", "particles", "effects", "ui", "chains")}
        for kind, name, piece in (
            ("motion", "grow", {"happens": "appears", "settings": {"from": number(.5, 0, 1), "seconds": number(.4, .1, 1)}, "hit": "seconds / 2", "moves": [{"scale": ["from", 1], "at": 0, "seconds": "seconds", "ease": "Linear"}]}),
            ("motion", "down", {"happens": "appears", "settings": {"height": number("h * 2 + H * 0.1")}, "hit": .3, "pivot": [.5, 1], "moves": [{"y": ["0 - height", 0], "at": 0, "seconds": .3}]}),
            ("motion", "count", {"happens": "counts", "only": "text", "settings": {"to": number(None)}, "hit": 0, "moves": [{"count": [0, "to"], "at": 0, "seconds": .2}]}),
            ("motion", "stays-big", {"happens": "moves", "settings": {}, "hit": 0, "moves": [{"scale": [1, 2], "at": 0, "seconds": .2}]}),
            ("particles", "bits", {"like": "x", "settings": {"amount": number(4, 1, 9)}, "recipe": {"picture": "chip", "count": "amount", "speed": ["size", "size * 2"], "size": ["size * 0.1", "size * 0.2"]}}),
            ("effects", "both-sides", {"like": "x", "settings": {"body": number("#808080")}, "layers": [{"piece": "bits", "across": "0 - size / 2", "with": {"colours": ["light(body, 0.5)"]}}, {"piece": "bits", "across": "size / 2", "after": .1, "with": {"amount": 6, "colours": ["body"]}}]}),
            ("chains", "arrive", {"about": "lands", "roles": {"thing": "what", "number": "optional: x"}, "steps": [{"use": "down", "on": "thing", "at": "start"}, {"effect": "both-sides", "on": "thing", "from": "foot", "at": "down.hit"}, {"use": "count", "on": "number", "at": "down.hit + 0.1", "with": {"to": 7}}]}),
            ("ui", "ring", {"for": "text", "in_unity": "x", "settings": {"size": number(None), "behind": number("#204080")}, "gives": {"size": "size", "outline": ["size * 0.1", "dark(behind, 0.5)"]}}),
            ("ui", "corner", {"for": "x", "in_unity": "x", "settings": {"out": number(.25)}, "place": True, "gives": {"x": "W - w * (0.5 - out)", "y": "h * (0.5 - out)"}}),
            ("ui", "column", {"for": "x", "in_unity": "x", "settings": {"side": number(20), "gap": number(30), "least": number(5)}, "way": "column"})):
            kinds[kind][name] = {"does": "x", "wrong_when": ["x"], "proof": "x", **piece}
        self.library.mkdir()
        shutil.copy(KIT / "library/lib.py", self.library)
        for kind, pieces in kinds.items():
            (self.library / f"{kind}.json").write_text(json.dumps(pieces), encoding="utf8")

    def test_library_pieces_become_plain_moves_and_answer_at_their_hit(self):
        self.small_library()
        self.build("""const b = s.box("b", { x: 200, y: 400, w: 100, h: 50 }), t = s.use("grow", b, 1, { from: .2 }); s.use("grow", [s.box("c", { x: 50, y: 50, w: 9, h: 9 }), s.box("d", { x: 90, y: 50, w: 9, h: 9 })], t.hit, { delay: .1 });
          s.chain("arrive", { thing: s.box("e", { x: 200, y: 600, w: 100, h: 50 }), number: s.text("n", "0", { x: 9, y: 9, size: 9 }) }, 2);""")
        made = self.numbers()
        moves = {(m["part"], m["property"]): m for m in made["moves"]}
        self.assertEqual((.2, 1, .4), tuple(moves["b", "scale"][k] for k in ("from", "at", "seconds")))
        self.assertEqual([1.2, 1.3], [moves[p, "scale"]["at"] for p in "cd"], "they start at the hit, one after the other")
        self.assertEqual((-180, 2), (moves["e", "y"]["from"], moves["e", "y"]["at"]), "h * 2 + H * 0.1")
        self.assertEqual((7, 2.4), (moves["n", "count"]["to"], moves["n", "count"]["at"]))
        self.assertEqual([.5, 1], next(p for p in made["parts"] if p["name"] == "e")["pivot"])
        self.assertEqual({"motion/grow", "motion/down", "motion/count", "chains/arrive", "effects/both-sides", "particles/bits"}, set(made["library"]))
        left, right = made["effects"]
        self.assertEqual([(4, "#c0c0c0", 2.3, 150, 625), (6, "#808080", 2.4, 250, 625)], [(e["count"], e["colours"][0], e["starts"][0]["at"], e["starts"][0]["x"], e["starts"][0]["y"]) for e in (left, right)])
        self.assertEqual([100, 200], left["speed"], "as large as the thing")
        self.build('s.effect("both-sides", 0, [200, 400], { size: 50, picture: "dot", last: 2 });')
        self.assertEqual([("dot", [1, 1.6])] * 2, [(e["picture"], e["life"]) for e in self.numbers()["effects"]], "any piece takes another picture and life")
        self.assertIn("checked 1 combinations", self.tool("film.py", "check", self.page, "--version", "A"))

    def test_library_looks_places_and_arrangements(self):
        self.small_library()
        self.build("""const p = s.box("p", { x: 200, y: 400, w: 300, h: 400 }); s.text("t", "7", { x: 200, y: 50, ...s.look("ring", { size: 40 }) }); s.box("x", s.place("corner", p, { w: 40, h: 40 }));
          s.arrange("column", p, [{ h: 100 }, { h: 100 }]).forEach((o, i) => s.box("r" + i, o));""")
        parts = {p["name"]: p for p in self.numbers()["parts"]}
        self.assertEqual({"units": 4, "colour": "#102040"}, parts["t"]["outline"])
        self.assertEqual(("p", 290, 10), tuple(parts["x"][k] for k in ("in", "x", "y")))
        self.assertEqual([(150, 135, 260), (150, 265, 260)], [tuple(parts[r][k] for k in ("x", "y", "w")) for r in ("r0", "r1")])

    def test_wrong_use_of_the_library_is_told(self):
        self.small_library()
        box = 's.box("b", { x: 200, y: 400, w: 100, h: 50 })'
        for body, reason in ((f's.use("grew", {box}, 0);', 'the library has no motion "grew". There are: grow, down, count'), (f's.use("grow", {box}, 0, {{ speed: 2 }});', 'has no setting "speed". It has: from, seconds'),
                             (f's.use("count", {box}, 0);', "works only on a text"), ('s.chain("arrive", {}, 0);', 'needs the role "thing"'), (f's.use("grow", {box}, 0, {{ from: 3 }});', "outside its tested range (from 0 to 1)"),
                             ('s.arrange("column", s.box("p", { x: 200, y: 400, w: 300, h: 100 }), [{ h: 90 }, { h: 90 }]);', "the items don't fit from top to foot, 125 too much")):
            self.build(body)
            result = subprocess.run([sys.executable, TOOLS / "film.py", "check", self.page], capture_output=True, text=True, encoding="utf8", env={**os.environ, "PYTHONIOENCODING": "utf8"})
            self.assertIn(reason, result.stdout + result.stderr)
        shutil.rmtree(self.library)
        self.build(f's.use("grow", {box}, 0);')
        self.assertIn("the library is not in this project", self.tool("film.py", "check", self.page, ok=False))

    def test_the_library_page_checks_every_piece(self):
        self.small_library()
        page = self.temp / "library.html"
        self.assertIn("library: 10 pieces", self.tool("build.py", "--library", "--out", page))
        text = self.tool("film.py", "check", page, ok=False)
        self.assertIn("stays-big does not bring scale back to rest", text)
        self.assertIn("WRONG: 1\n", text)
        shutil.rmtree(self.library)
        self.assertIn("the library is not in", self.tool("build.py", "--library", "--out", page, ok=False))

    def test_a_version_becomes_a_chain_that_does_the_same_again(self):
        self.small_library()
        self.build("""const boxes = [0, 1, 2, 3].map(i => s.box("box" + i, { x: 80 + i * 80, y: 300, w: 60, h: 40 }));
          boxes.forEach((b, i) => { const t = s.use("grow", b, .2 + i * .05, { from: .3 }); s.move(b, { y: [0, 80] }, t.hit + .1, .2, "InQuad"); s.particles("p" + i, { count: 3, speed: [60, 120], size: [6, 12] }, t.hit, b.centre(9)); });""")
        chain = json.loads(self.tool("film.py", "chains", self.page))["versions"]["A"]
        self.assertEqual({"boxs": "several, one after the other (box)"}, chain["roles"])
        self.assertEqual([("start", None), ("grow.hit", .05), ("grow.hit + 0.1", .05)], [(c["at"], c.get("delay")) for c in chain["steps"]])
        self.assertEqual(({"from": .3, "delay": .05}, ["size * 1", "size * 2"], {"y": [0, "h * 2"]}), (chain["steps"][0]["with"], chain["steps"][1]["particles"]["speed"], chain["steps"][2]["move"]))
        before = self.numbers()
        kept = json.loads((self.library / "chains.json").read_text(encoding="utf8"))
        (self.library / "chains.json").write_text(json.dumps({**kept, "again": {"about": "lands", **chain}}), encoding="utf8")
        self.build("""const boxs = [0, 1, 2, 3].map(i => s.box("box" + i, { x: 80 + i * 80, y: 300, w: 60, h: 40 })); s.chain("again", { boxs }, .2);""")
        after = self.numbers()
        key = lambda n: sorted((m["part"], m["property"], m["from"], m["to"], m["at"], m["seconds"], m["ease"]) for m in n["moves"])
        self.assertEqual(key(before), key(after))
        starts = lambda n: [[(b["at"], round(b["x"], 1), round(b["y"], 1)) for b in e["starts"]] for e in n["effects"]]
        self.assertEqual(starts(before), starts(after))

    def test_a_particle_is_where_the_formula_says(self):
        """The same cases and formula as ParticleRecipeBuilderTests.AParticleIsWhereThePreviewDrewIt, so page and Unity agree."""
        cases, t = ((0, 0, 0), (90, 0, 0), (-45, 0, 0), (0, 900, 0), (60, 0, 3), (30, 900, 3)), .5
        body = "const [angle, gravity, drag] = %s[version]; s.particles('p', { angle, gravity, drag, count: 1, life: [1, 1], speed: [500, 500], size: [40, 40], grow: [1, 1, 1], spread: 0, fadeIn: 0, fadeOut: 0 }, 0, [400, 400]);" % json.dumps(cases)
        versions = json.dumps([{"id": str(i)} for i in range(len(cases))])
        self.build(body, page=PAGE.replace('[{ id: "A", name: "a" }, { id: "B", name: "b" }]', versions).replace("#203050", "#000000").replace("[400, 800]", "[800, 800]"))
        out = self.folder / "s.png"
        for i, (a, g, k) in enumerate(cases):
            self.tool("film.py", "still", self.page, out, "--version", i, "--t", t)
            left, top, right, bottom = Image.open(out).convert("L").point(lambda v: 255 if v > 120 else 0).getbbox()
            slow = (1 - math.exp(-k * t)) / k if k else t
            fall = (t - slow) / k if k else t * t / 2
            x, y = 400 + math.sin(math.radians(a)) * 500 * slow, 400 - math.cos(math.radians(a)) * 500 * slow + g * fall
            self.assertAlmostEqual(x, (left + right) / 2, delta=1.5, msg=f"case {i}")
            self.assertAlmostEqual(y, (top + bottom) / 2, delta=1.5, msg=f"case {i}")

    def test_parts_are_where_they_should_be_at_a_time(self):
        self.build("""const b = s.box("b", { x: 100, y: 100, w: 40, h: 40, colour: "#ff0000" }); s.move(b, { x: [0, 200] }, 0, 1, "Linear"); s.move(b, { y: [0, 400] }, 1, 1, "Linear");
          const g = s.group("g", { x: 300, y: 700 }); s.box("child", { in: g, x: 50, y: 0, w: 20, h: 20, colour: "#00ff00" }); s.move(g, { turn: [0, 90] }, 0, 1, "Linear");""")
        out = self.folder / "s.png"
        for t, red, green in ((.5, (200, 100), None), (1.5, (300, 300), (300, 750))):
            self.tool("film.py", "still", self.page, out, "--version", "A", "--t", t)
            shot = Image.open(out)
            self.assertEqual((255, 0, 0), shot.getpixel(red))
            if green:
                self.assertEqual((0, 255, 0), shot.getpixel(green))

    def test_screen_shapes_follow_the_canvas_scaler(self):
        for match, expected in ((0, [400, 400]), (1, [800, 800])):
            self.build("", page=PAGE.replace("size: [400, 800], shapes: []", 'size: [400, 800], match: %d, shapes: [{ id: "wide", of: [800, 800] }]' % match))
            self.assertEqual(expected, json.loads(self.tool("film.py", "info", self.page))["shapes"]["wide"])

    def test_one_time_puts_the_states_beside_each_other_and_the_longest_sets_the_length(self):
        self.build('s.move(s.box("b", { x: 100, y: 100, w: 40, h: 40 }), { x: 9 }, 0, version === "B" ? 2 : 1);', page=PAGE.replace("versions:", 'states: [{ id: "one" }, { id: "two" }, { id: "three" }], longest: 1.5, versions:'))
        out = self.folder / "s.png"
        self.tool("film.py", "sheet", self.page, out, "--versions", "A,B", "--states", "one,two,three", "--t", "end", "--width", 100)
        self.assertEqual((306, 404), Image.open(out).size)
        self.assertIn("it takes 2 s, longer than 1.5 s", self.tool("film.py", "check", self.page, ok=False))

    def test_a_long_sheet_runs_on_in_blocks(self):
        self.build('s.move(s.box("b", { x: 100, y: 100, w: 40, h: 40 }), { x: 9 }, 0, 1);')
        out = self.folder / "s.png"
        self.tool("film.py", "sheet", self.page, out, "--versions", "A,B", "--frames", 6, "--columns", 4, "--width", 100)
        self.assertEqual((408, 2 * 2 * 202), Image.open(out).size)
        self.assertEqual(["s.png"], [p.name for p in self.folder.glob("*.png")])


if __name__ == "__main__":
    unittest.main()

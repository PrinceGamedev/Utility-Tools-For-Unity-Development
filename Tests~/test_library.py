"""Tests for Workflow~/library/lib.py: ranking, learning and merging. Run: python Tests~/test_library.py"""
import json
import pathlib
import shutil
import subprocess
import sys
import tempfile
import unittest

KIT = pathlib.Path(__file__).resolve().parents[1] / "Workflow~"


class LibraryTests(unittest.TestCase):
    def setUp(self):
        self.root = pathlib.Path(tempfile.mkdtemp())
        self.project, self.package = self.root / "game/.claude/library", self.root / "package/library"
        for folder in (self.project, self.package):
            shutil.copytree(KIT / "library", folder, ignore=shutil.ignore_patterns("__pycache__"))
        shutil.copytree(KIT / "workflow/preview", self.project.parent / "workflow/preview", ignore=shutil.ignore_patterns("__pycache__"))

    def tearDown(self):
        shutil.rmtree(self.root, ignore_errors=True)

    def lib(self, *args, ok=True, at=None):
        r = subprocess.run([sys.executable, "-B", str((at or self.project) / "lib.py"), *map(str, args)], capture_output=True, text=True, encoding="utf8", timeout=60)
        self.assertEqual(ok, r.returncode == 0, r.stdout + r.stderr)
        return r.stdout + r.stderr

    def data(self, **more):
        """What a project learned: a chain b that improves a, and a weak one."""
        step = lambda squash: [{"use": "drop-in", "on": "box", "at": "start"}, {"use": "land", "on": "box", "at": "drop-in.hit", "with": {"squash": squash}}]
        chain = lambda squash, **x: {"about": "lands", "does": "It falls.", "roles": {"box": "what falls"}, "steps": step(squash), "seconds": .7, **x}
        rate = lambda name, stars, note="", r=1: {"id": f"{name}-r{r}", "chain": name, "project": "p1", "stars": stars, "pick": False, "note": note}
        return {"project": "p1", "pieces": {}, "avoid": [], "chains": {"win-a-p1": chain(.3), "win-b-p1": chain(.12, **{"from": "win-a-p1"}), "win-c-p1": chain(.33)},
                "ratings": [rate("win-a-p1", 3, "like jelly"), rate("win-b-p1", 5), rate("win-c-p1", 1, "far too soft"), rate("win-c-p1", 1, "", 2)], **more}

    def test_the_library_that_ships_is_complete(self):
        self.assertIn("all complete", self.lib("check"))
        self.assertFalse((KIT / "library/learned.json").exists(), "what a project learned must not ship")

    def test_best_shows_the_highest_first_and_what_the_change_did(self):
        (self.project / "learned.json").write_text(json.dumps(self.data()), encoding="utf8")
        text = self.lib("best", "lands")
        self.assertLess(text.index("win-b-p1"), text.index("win-a-p1"))
        self.assertIn("3.7/5 from 1 rating; better than win-a-p1 by 0.7: land.squash 0.3 -> 0.12", text)
        self.assertIn("not rated yet", text, "the package's own chain is there too")

    def test_one_lucky_rating_does_not_beat_many_good_ones(self):
        many = [{"id": f"m{i}", "chain": "win-a-p1", "project": f"p{i % 3}", "stars": 4.5} for i in range(8)]
        (self.project / "learned.json").write_text(json.dumps(self.data(ratings=[{"id": "one", "chain": "win-b-p1", "project": "p1", "stars": 5}, *many])), encoding="utf8")
        text = self.lib("best", "lands")
        self.assertIn("## win-a-p1: 4.2/5 from 8 ratings in 3 projects", text)
        self.assertLess(text.index("## win-a-p1"), text.index("## win-b-p1"))

    def test_a_projects_file_becomes_everybodys_and_twice_is_once(self):
        file = self.root / "learned.json"
        file.write_text(json.dumps(self.data(pieces={"motion": {"nudge": {"happens": "calls", "does": "A small push.", "settings": {}, "moves": [{"x": [0, "w * 0.1"], "seconds": .1}, {"x": 0, "at": .1, "seconds": .1}], "hit": .1, "wrong_when": ["too often"], "proof": "x"}}})), encoding="utf8")
        text = self.lib("merge", file, at=self.package)
        self.assertIn("new: nudge", text)
        self.assertIn("new: win-a-p1, win-b-p1", text)
        self.assertIn("nudge", self.lib("index", "motion", at=self.package))
        best = self.lib("best", "lands", at=self.package)
        self.assertIn("Tried and not liked: drop-in + land (2.0: far too soft)", best)
        self.assertNotIn("## win-c-p1", best)
        before = {f.name: f.read_text(encoding="utf8") for f in self.package.glob("*.json")}
        self.lib("merge", file, at=self.package)
        self.assertEqual(before, {f.name: f.read_text(encoding="utf8") for f in self.package.glob("*.json")})
        self.assertFalse((self.package / "learned.json").exists())

    def test_only_the_best_few_stay(self):
        base = self.data()
        chains = {f"win-x{i}-p1": base["chains"]["win-a-p1"] for i in range(9)}
        ratings = [{"id": f"x{i}", "chain": f"win-x{i}-p1", "project": "p1", "stars": 3 + i / 5} for i in range(9)]
        file = self.root / "learned.json"
        file.write_text(json.dumps(self.data(chains=chains, ratings=ratings)), encoding="utf8")
        self.lib("merge", file, at=self.package)
        kept = [n for n in json.loads((self.package / "chains.json").read_text(encoding="utf8")) if n.startswith("win-x")]
        self.assertEqual([f"win-x{i}-p1" for i in range(3, 9)], sorted(kept))

    def test_wrong_data_is_refused_whole(self):
        before = (self.package / "motion.json").read_text(encoding="utf8")
        good = {"happens": "calls", "does": "x", "settings": {}, "moves": [{"x": 0, "seconds": .1}], "hit": 0, "wrong_when": ["x"], "proof": "x"}
        for change, says in (({"happens": "explodes"}, "happens must be one of"), ({"moves": [{"x": "1 + strenght", "seconds": 1}]}, "strenght is not known here"), ({"moves": [{"x": "__import__('os')", "seconds": 1}]}, "no function __import__"),
                             ({"moves": [{"x": "9 ** 9", "seconds": 1}]}, "may hold only numbers"), ({"does": "See Assets/Art/x.png"}, "no links, addresses or paths"), ({"wrong_when": []}, "say at least once")):
            file = self.root / "learned.json"
            file.write_text(json.dumps(self.data(pieces={"motion": {"bad": {**good, **change}}})), encoding="utf8")
            self.assertIn(says, self.lib("merge", file, ok=False, at=self.package))
            (self.root / "piece.json").write_text(json.dumps({**good, **change}), encoding="utf8")
            self.assertIn(says, self.lib("add", "motion", "bad", self.root / "piece.json", ok=False))
        self.assertEqual(before, (self.package / "motion.json").read_text(encoding="utf8"))
        self.assertFalse((self.project / "learned.json").exists())

    def test_learning_from_a_page_and_an_answer(self):
        page = self.root / "game/Previews/Drop"
        page.mkdir(parents=True)
        (page / "page.js").write_text('''Preview.start({ title: "t", code: "DROP", about: "lands", round: 2, size: [400, 800], versions: [{ id: "A", story: "Hard." }, { id: "D", story: "Softer.", from: "A" }, { id: "E", story: "Still." }],
          build(s, { version }) { const b = s.box("crate", { x: 200, y: 400, w: 100, h: 100 }); if (version === "E") return; const d = s.use("drop-in", b, 0); s.use("land", b, d.hit, { squash: version === "A" ? .3 : .1 }); s.effect("heavy-land", d.hit, b, { from: "foot" }); } });''', encoding="utf8")
        subprocess.run([sys.executable, "-B", str(self.project.parent / "workflow/preview/build.py"), str(page)], check=True, capture_output=True)
        text = self.lib("learn", page / "preview.html", "DROP round 2\nA: 2/5, too soft\nD: PICK, 5/5\nE: 1/5")
        self.assertIn("E: nothing moves in it", text)
        made = json.loads((self.project / "learned.json").read_text(encoding="utf8"))
        name = f"drop-d-{made['project']}"
        self.assertEqual(("lands", "Softer.", f"drop-a-{made['project']}"), tuple(made["chains"][name][k] for k in ("about", "does", "from")))
        self.assertEqual(["start", "drop-in.hit", "drop-in.hit"], [s["at"] for s in made["chains"][name]["steps"]])
        self.assertEqual("foot", made["chains"][name]["steps"][2]["from"])
        self.assertIn("better than drop-a", self.lib("best", "lands"))
        self.lib("learn", page / "preview.html", "D: 4/5")
        again = json.loads((self.project / "learned.json").read_text(encoding="utf8"))
        self.assertEqual([4.0], [r["stars"] for r in again["ratings"] if r["chain"] == name], "a corrected answer replaces the first")
        self.assertIn("nothing is rated", self.lib("learn", page / "preview.html", "looks nice", ok=False), "nobody can tell which one")
        text = self.lib("learn", page / "preview.html", "I really like the d animation but the dust")
        self.assertIn('understood D: 4/5 from "I really like the d animation but the dust"', text)
        # From another folder, with the path as seen from the project: this failed in a real job, and nothing was learned.
        r = subprocess.run([sys.executable, "-B", str(self.project / "lib.py"), "learn", "Previews/Drop/preview.html", "A is too slow"], cwd=self.root, capture_output=True, text=True, encoding="utf8", timeout=60)
        self.assertEqual(0, r.returncode, r.stdout + r.stderr)

    def test_plain_words_are_understood_or_refused(self):
        sys.path.insert(0, str(KIT / "library"))
        sys.dont_write_bytecode = True
        import lib
        three = {"A": "The road grows", "B": "Confetti", "C": "Petals"}
        for text, wanted in {
                "I really like the c animation but the star particle and read commnet": {"C": (4, False)}, "build A": {"A": (5, True)}, "I dont like B. C looks great": {"B": (2, False), "C": (4, False)},
                "go with the second one, others are not good": {"B": (5, True), "A": (2, False), "C": (2, False)}, "A is good but B is too slow": {"A": (4, False), "B": (2, False)},
                "i like petals the most it wont match with screen / also others are not good": {"C": (3, False), "A": (2, False), "B": (2, False)}, "C: not good, stars": {"C": (2, False)}, "A: PICK, 5/5": {"A": (5, True)},
                "looks nice": {}, "Yes, build it": {}, "I like a lot of it": {}, "make a button bigger": {}, "looks like fog": {}}.items():
            with self.subTest(text):
                self.assertEqual(wanted, {v: (stars, pick) for v, (stars, pick, _) in lib.answers(text, three).items()})

    def test_words_about_something_without_a_page(self):
        self.lib("remember", "shine", "rays behind a chest, blue on blue", "it blends with the bg, rays are worst")
        self.lib("remember", "idle", "white rays over gold", "Crazzy same for energy")
        text = self.lib("best", "idle")
        self.assertIn("rays behind a chest, blue on blue (1.0: it blends", text)
        self.assertIn("white rays over gold (Crazzy same for energy)", text)
        self.lib("remember", "idle", "white rays over gold", "no, remove it")
        self.assertNotIn("Crazzy same", self.lib("best", "idle"), "the last answer counts")
        self.assertIn("don't say if they liked it", self.lib("remember", "idle", "x", "read", ok=False))
        self.assertIn("no links", self.lib("remember", "idle", "see Assets/Art/x.png", "great", ok=False))
        hand = self.root / "hand.html"
        hand.write_text("<script>1</script>", encoding="utf8")
        self.assertIn("lib.py remember", self.lib("learn", hand, "A: 5/5", ok=False))
        self.lib("merge", self.project / "learned.json", at=self.package)
        self.assertIn("blue on blue", self.lib("best", "rays", at=self.package))

    def test_light_that_is_always_on_has_its_place(self):
        for word in ("idle", "shine", "rays", "glow"):
            self.assertIn("## light-behind-item", self.lib("best", word))


if __name__ == "__main__":
    unittest.main()

"""Tests for Workflow~/workflow/scripts/tasks.py: the board of a job. Run: python Tests~/test_tasks.py"""
import json
import os
import pathlib
import re
import shutil
import subprocess
import sys
import tempfile
import time
import unittest
from concurrent.futures import ThreadPoolExecutor

KIT = pathlib.Path(__file__).resolve().parents[1] / "Workflow~"


class TaskTests(unittest.TestCase):
    def setUp(self):
        self.root = pathlib.Path(tempfile.mkdtemp()).resolve()
        self.workflow = self.root / ".claude/workflow"
        for part in ("scripts", "teams"):
            shutil.copytree(KIT / "workflow" / part, self.workflow / part, ignore=shutil.ignore_patterns("__pycache__"))

    def tearDown(self):
        shutil.rmtree(self.root, ignore_errors=True)

    def run_it(self, script, *args, code=0):
        r = subprocess.run([sys.executable, str(self.workflow / "scripts" / script), *map(str, args)], capture_output=True, text=True, encoding="utf-8", env={**os.environ, "CLAUDE_CODE_SESSION_ID": "s1"}, timeout=40)
        self.assertEqual(code, r.returncode, r.stdout + r.stderr)
        return r.stdout + r.stderr

    def t(self, *args, code=0):
        return self.run_it("tasks.py", *args, code=code)

    def fill(self, name, files=(), more=""):
        """Writes every section of a page, as a lead or a Senior would."""
        path = self.workflow / "jobs/weekly" / f"{name}.md"
        text = re.sub(r"(?m)^(## .+)\n.*$", r"\1\nSomething clear.", path.read_text(encoding="utf-8"))
        if files:
            text = re.sub(r"## Files\n.*", "## Files\n" + "\n".join(f"- `{f}`" for f in files), text)
        path.write_text(text + more, encoding="utf-8")

    def job(self):
        """A weekly leaderboard: data, then events, then its screen, then its motion."""
        self.t("new", "weekly", "A weekly leaderboard")
        for area, needs in (("data", ""), ("events", "data"), ("ui", "events"), ("motion", "ui")):
            self.t("task", "weekly", area, f"The {area} of it", *(["--needs", needs] if needs else []))

    def card(self, task, *files, needs=""):
        out = self.t("card", "weekly", task, "A piece", *(["--needs", needs] if needs else []))
        name = out.split(":")[0]
        self.fill(name, files or (f"Assets/{name}.cs",))
        return name

    def ready(self, area="data"):
        self.job()
        self.fill("job")
        self.fill(area)
        self.t("start", "weekly", area)

    def test_nothing_starts_before_the_plan_was_discussed(self):
        self.job()
        self.assertIn("First discuss the plan with the person", self.t("start", "weekly", "data", code=1))
        self.fill("job")
        self.assertIn("data.md is not clear yet. Missing: What, Not included, Gets and gives, Done when", self.t("start", "weekly", "data", code=1))
        self.fill("data")
        out = self.t("start", "weekly", "data")
        self.assertIn("start the agent team-data-sr, model opus", out)
        self.assertIn(".claude/workflow/jobs/weekly/data.md", out)
        self.assertIn(".claude/workflow/teams/seniors.md", out)
        self.assertIn("events can't start: waits for data", (self.fill("events"), self.t("start", "weekly", "events", code=1))[1])

    def test_a_whole_job(self):
        self.ready()
        one, two = self.card("data", "Assets/Save.cs"), self.card("data", "Assets/Prize.cs", needs="data.1")
        self.assertEqual(("data.1", "data.2"), (one, two))
        self.assertIn("team-data-jr, model sonnet", self.t("start", "weekly", one))
        self.assertIn("waits for data.1", self.t("start", "weekly", two, code=1))
        self.assertIn("not all cards of data are ok: data.1, data.2", self.t("done", "weekly", "data", "It all works, the test shows 4 of 4", code=1))
        self.assertIn("review by the Senior", self.t("done", "weekly", one, "Points are saved, 5 of 5 tests"))
        self.assertIn("Can start now: data.2", self.t("ok", "weekly", one))
        self.t("start", "weekly", two)
        self.t("done", "weekly", two, "The prize is paid once, 3 of 3 tests")
        self.t("ok", "weekly", two)
        self.assertIn("review by the lead", self.t("done", "weekly", "data", "It all works, the test shows 8 of 8"))
        self.assertIn("Can start now: events", self.t("ok", "weekly", "data"))
        board = self.t("show", "weekly")
        self.assertLess(board.index("data.2"), board.index("events  The"), "cards stand below their part")
        for line in ("[x] data ", "[x] data.1", "[ ] events  The events of it: can start", "[ ] ui  The ui of it: waits, waits for events", "areas done: 1 of 4 · cards done: 2 of 2"):
            self.assertIn(line, board)
        self.assertIn("not done yet: events, ui, motion", self.t("close", "weekly", "great", code=1))
        for area in ("events", "ui", "motion"):
            self.fill(area)
            self.t("start", "weekly", area)
            self.t("done", "weekly", area, "It works, seen in the game")
            out = self.t("ok", "weekly", area)
        self.assertIn("Every part of the job is ok", out)
        self.t("close", "weekly", "looks great")
        self.assertIn("no open job", self.t("show"))
        ratings = [json.loads(x) for x in (self.workflow / "team-log.jsonl").read_text(encoding="utf-8").splitlines()]
        self.assertEqual(["team-data-jr", "team-data-jr", "team-data-sr", "team-events-sr", "team-ui-sr", "team-motion-sr"], [r["agent"] for r in ratings], "everybody is rated without anybody filling it in")
        self.assertIn("| team-data-jr v1 (sonnet) | 2 | 5.0 |", self.run_it("team_log.py", "report"))

    def test_the_steps_up(self):
        self.ready()
        card = self.card("data")
        self.assertIn("model sonnet", self.t("start", "weekly", card))
        self.assertIn("say what was tried", self.t("stuck", "weekly", card, "did not work", code=1))
        self.assertIn("moves up to Junior on Opus", self.t("stuck", "weekly", card, "Saved it in OnDisable: lost when the app is killed"))
        self.assertIn("its card is still the same", self.t("start", "weekly", card, code=1))
        time.sleep(1.1)
        self.fill(card, ("Assets/Save.cs",))
        self.assertIn('adds "## What was tried"', self.t("start", "weekly", card, code=1))
        self.fill(card, ("Assets/Save.cs",), "\n## What was tried\nOnDisable: not called when killed. Save at once.\n")
        self.assertIn("team-data-jr, model opus", self.t("start", "weekly", card))
        self.t("done", "weekly", card, "It is saved now, 5 of 5 tests")
        self.assertIn("for a new Junior (Junior on Opus)", self.t("back", "weekly", card, "Save.cs 40: it saves twice, must be once"))
        self.assertIn('under "## Fix" first', self.t("start", "weekly", card, code=1), "a new one knows only the card")
        time.sleep(1.1)
        page = self.workflow / f"jobs/weekly/{card}.md"
        page.write_text(page.read_text(encoding="utf-8") + "\n## Fix\nSave.cs 40 saves twice: remove the second call.\n", encoding="utf-8")
        self.assertIn("start a NEW agent team-data-jr, model opus", self.t("start", "weekly", card))
        self.t("done", "weekly", card, "It saves once now, 5 of 5 tests")
        self.assertIn("moves up to the Senior", self.t("back", "weekly", card, "Save.cs 40: it still saves twice"))
        out = self.t("start", "weekly", card)
        self.assertIn("the Senior does it itself", out)
        self.assertIn("OnDisable", out)
        self.assertIn("review by the lead", self.t("done", "weekly", card, "One place saves now, 6 of 6 tests"))
        self.t("ok", "weekly", card)
        self.assertIn("nothing was written down for next time", self.t("done", "weekly", "data", "It all works, 9 of 9 tests", code=1))
        time.sleep(1.1)
        self.run_it("areas.py", "learn", "data/saves", "Write to disk in the frame of the change", "--why", "OnDisable is not called when the app is killed", "--from", "bug")
        self.t("done", "weekly", "data", "It all works, 9 of 9 tests")
        ratings = [json.loads(x) for x in (self.workflow / "team-log.jsonl").read_text(encoding="utf-8").splitlines()]
        self.assertEqual([("team-data-jr", "sonnet", True), ("team-data-jr", "opus", False), ("team-data-jr", "opus", True), ("team-data-sr", "opus", False)], [(r["agent"], r["model"], r["moved_up"]) for r in ratings])

    def test_the_senior_can_start_a_junior_on_opus(self):
        self.ready()
        card = self.card("data")
        self.assertIn("say in a few words why", self.t("start", "weekly", card, "--opus", "hard", code=1))
        self.assertIn("start a NEW agent team-data-jr, model opus", self.t("start", "weekly", card, "--opus", "the save format can't change later"))
        self.assertIn("(Junior on Opus, chosen: the save format can't change later)", self.t("show", "weekly"))
        self.assertIn("moves up to the Senior", self.t("stuck", "weekly", card, "Two ways tried, both lose the old saves"), "Opus is not tried twice")
        self.fill("events")
        self.assertIn("for a Junior's card", self.t("start", "weekly", card, "--opus", "one more time please", code=1))

    def test_after_the_senior_it_reaches_the_lead_and_the_person(self):
        self.ready()
        self.assertIn("moves up to the lead", self.t("stuck", "weekly", "data", "The plugin can't save in the background, two ways tried"))
        self.assertIn("is with the lead now", self.t("start", "weekly", "data"))
        self.assertIn("moves up to the person", self.t("stuck", "weekly", "data", "Another plugin costs money, both ways fail"))

    def test_two_cards_never_share_a_file(self):
        self.ready()
        a, b, c = self.card("data", "Assets/Save.cs"), self.card("data", "assets/save.cs", "Assets/B.cs"), self.card("data", "Assets/C.cs")
        self.t("start", "weekly", a)
        self.assertIn("data.1 works on the same file: assets/save.cs", self.t("start", "weekly", b, code=1))
        self.t("start", "weekly", c)
        self.t("done", "weekly", a, "It works now, 1 of 1 tests")
        self.t("ok", "weekly", a)
        self.t("start", "weekly", b)

    def test_an_unclear_card_does_not_start(self):
        self.ready()
        name = self.t("card", "weekly", "data", "Save it").split(":")[0]
        out = self.t("start", "weekly", name, code=1)
        for part in ("What", "How", "Files", "Look at", "Rules", "You decide", "Not yours to decide", "Done when"):
            self.assertIn(part, out)

    def test_a_card_stays_small(self):
        self.ready()
        big = self.card("data", *[f"Assets/{i}.cs" for i in range(5)])
        self.assertIn("too big for one card: 5 files, at most 4", self.t("start", "weekly", big, code=1))
        long = self.card("data", "Assets/L.cs")
        page = self.workflow / f"jobs/weekly/{long}.md"
        page.write_text(page.read_text(encoding="utf-8") + "x" * 9000, encoding="utf-8")
        self.assertIn("letters, at most 9000", self.t("start", "weekly", long, code=1))
        for _ in range(6):
            self.t("card", "weekly", "data", "One more")
        self.assertIn("Ask the lead for a second part of data", self.t("card", "weekly", "data", "One more", code=1))

    def test_what_each_card_took(self):
        self.ready()
        card = self.card("data")
        self.assertIn("no records", self.t("cost", "weekly"))
        folder = self.root / "config/projects" / re.sub(r"[^A-Za-z0-9]", "-", str(self.root)) / "s1-the-rest/subagents"
        folder.mkdir(parents=True)
        for name, kind, page, steps in (("a", "team-data-jr", f"{card}.md", 30), ("b", "team-data-sr", "data.md", 4), ("c", "Explore", "nothing.md", 3)):
            lines = [{"type": "system", "message": {"model": "claude-opus-5-6"}}, {"type": "user", "timestamp": "2026-01-31T09:00:00Z", "message": {"content": f"Your card is .claude/workflow/jobs/weekly/{page}."}}]
            lines += [{"type": "assistant", "timestamp": "2026-01-31T09:01:00Z", "message": {"id": f"m{i}", "model": "claude-sonnet-5-6", "usage": {"input_tokens": 1000, "cache_read_input_tokens": 1000 * i, "output_tokens": 100}, "content": []}} for i in range(steps)]
            (folder / f"agent-{name}.jsonl").write_text("\n".join(map(json.dumps, lines)), encoding="utf-8")
            (folder / f"agent-{name}.meta.json").write_text(json.dumps({"agentType": kind}), encoding="utf-8")
        os.environ["CLAUDE_CONFIG_DIR"] = str(self.root / "config")
        try:
            out = self.t("cost", "weekly")
        finally:
            del os.environ["CLAUDE_CONFIG_DIR"]
        self.assertRegex(out, r"data\.1 +sonnet +30 +30k +30k +3k   too big, or not clear\?")
        self.assertRegex(out, r"(?m)^data +sonnet +4 +4k +4k +0k$")
        self.assertEqual(4, len(out.strip().splitlines()), "agents of other work are left out")

    def test_seniors_work_on_the_board_at_the_same_time(self):
        self.t("new", "weekly", "x")
        for area in ("data", "ui"):
            self.t("task", "weekly", area, area)
        with ThreadPoolExecutor(6) as pool:
            names = list(pool.map(lambda i: self.t("card", "weekly", ("data", "ui")[i % 2], f"piece {i}").split(":")[0], range(12)))
        self.assertEqual(12, len(set(names)))
        self.assertEqual(14, len(json.loads((self.workflow / "jobs/weekly/board.json").read_text(encoding="utf-8"))["tasks"]))

    def test_wrong_names_are_told(self):
        self.t("new", "weekly", "x")
        self.assertIn("there already", self.t("new", "weekly", "y", code=1))
        self.assertIn("no job other", self.t("show", "other", code=1))
        self.assertIn("no area rocket", self.t("task", "weekly", "rocket", "x", code=1))
        self.assertIn("no data in weekly", self.t("card", "weekly", "data", "x", code=1))


if __name__ == "__main__":
    unittest.main()

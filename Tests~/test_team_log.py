"""Tests for Workflow~/workflow/scripts/team_log.py. Run: python Tests~/test_team_log.py"""
import json
import pathlib
import shutil
import subprocess
import sys
import tempfile
import unittest

SCRIPT = pathlib.Path(__file__).resolve().parents[1] / "Workflow~/workflow/scripts/team_log.py"


class TeamLogTests(unittest.TestCase):
    def setUp(self):
        self.root = pathlib.Path(tempfile.mkdtemp())
        self.workflow = self.root / ".claude/workflow"
        (self.workflow / "scripts").mkdir(parents=True)
        (self.root / ".claude/agents").mkdir()
        (self.root / ".claude/agents/dev.md").write_text("old instructions", encoding="utf-8")
        self.script = shutil.copy(SCRIPT, self.workflow / "scripts")
        shutil.copy(SCRIPT.with_name("areas.py"), self.workflow / "scripts")
        shutil.copytree(SCRIPT.parents[1] / "teams", self.workflow / "teams")

    def tearDown(self):
        shutil.rmtree(self.root)

    def run_log(self, *args, ok=True):
        r = subprocess.run([sys.executable, self.script, *args], capture_output=True, text=True, encoding="utf-8")
        self.assertEqual(ok, r.returncode == 0, r.stdout + r.stderr)
        return r.stdout + r.stderr

    def job(self, *extra, agent="dev", by="lead", area="code", ok=True):
        return self.run_log("add", "--agent", agent, "--model", "sonnet", "--by", by, "--area", area, "--task", "t", *extra, ok=ok)

    def test_score_comes_from_the_facts(self):
        self.assertIn("dev: 5/5", self.job())
        self.assertIn("dev: 3/5", self.job("--sent-back", "4"))
        self.assertIn("dev: 3/5", self.job("--big", "guessed:rule:made up a price"))
        self.assertIn("dev: 1/5", self.job("--sent-back", "2", "--moved-up", "--big", "loop:ignored:x"))

    def test_nobody_rates_themselves(self):
        self.assertIn("nobody rates their own work", self.job(by="dev", ok=False))
        self.assertFalse((self.workflow / "team-log.jsonl").exists())

    def test_a_bad_brief_costs_the_lead_not_the_agent(self):
        out = self.job("--sent-back", "1", "--big", "guessed:brief:no font size given")
        self.assertIn("dev: 5/5", out)
        self.assertRegex(out, r"lead:\s+IMPROVE NOW: guessed \(brief\): no font size given")
        self.run_log("improve", "--agent", "lead", "--by", "person", "--note", "always give the font size")
        self.assertNotIn("IMPROVE NOW", self.run_log("report"))

    def test_a_good_agent_is_reused(self):
        for _ in range(4):
            self.assertIn("too early to judge", self.job())
        self.assertIn("GOOD", self.job())

    def test_replaced_only_when_improving_did_not_help(self):
        big = ("--big", "broke-other:rule:x")
        for _ in range(3):
            self.assertIn("IMPROVE NOW", self.job(*big))
        self.run_log("improve", "--agent", "dev", "--by", "lead", "--note", "n")
        self.assertNotIn("REPLACE", self.job())
        self.assertIn("REPLACE", self.job(*big))

    def improve(self, agent="dev"):
        self.run_log("improve", "--agent", agent, "--by", "lead", "--note", "n")

    def verdict(self, agent="dev"):
        out = self.run_log("report")
        return next(line for line in out.splitlines() if line.startswith(f"- **{agent}**"))

    def test_improving_after_every_mistake_does_not_hide_replace(self):
        for _ in range(3):
            self.job("--big", "broke-other:rule:x")
            self.improve()
        self.assertIn("REPLACE", self.verdict())

    def test_a_new_version_does_not_inherit_the_old_ones_improvement(self):
        self.improve()
        self.run_log("replace", "--agent", "dev", "--by", "lead", "--note", "n")
        for _ in range(3):
            self.job("--big", "broke-other:rule:x")
        self.assertIn("IMPROVE NOW", self.verdict())

    def test_work_too_hard_for_the_model_is_not_a_reason_to_replace(self):
        self.improve()
        for _ in range(4):
            self.job("--big", "wrong-direction:model:x")
        self.assertIn("IMPROVE NOW: wrong-direction (model)", self.verdict())

    def test_a_bad_brief_excuses_all_the_rework_it_caused(self):
        self.assertIn("dev: 5/5", self.job("--sent-back", "2", "--moved-up", "--big", "guessed:brief:x"))

    def test_the_leads_own_bad_brief_costs_the_lead(self):
        self.assertIn("lead: 3/5", self.job("--big", "bad-brief:brief:x", agent="lead", by="person"))

    def test_the_lead_can_be_reported_alone(self):
        self.job("--big", "guessed:brief:no size")
        out = self.run_log("report", "--agent", "lead")
        self.assertIn("- **lead**: IMPROVE NOW", out)

    def test_always_sent_back_is_not_good(self):
        for _ in range(5):
            out = self.job("--sent-back", "1")
        self.assertIn("ok: average 4.0, 0% right first time", out)

    def test_the_report_shows_who_is_best_in_an_area(self):
        self.job(area="ui")
        self.job("--sent-back", "2", area="code")
        out = self.run_log("report")
        self.assertIn("| ui: dev v1 | 1 | 5.0 |", out)
        self.assertIn("| code: dev v1 | 1 | 3.0 |", out)

    def test_replacing_keeps_the_old_one_and_starts_fresh(self):
        learned = self.workflow / "teams/game/gameplay/learned.md"
        learned.parent.mkdir(parents=True, exist_ok=True)
        learned.write_text("- **what the area learned**", encoding="utf-8")
        self.job("--big", "loop:ignored:x")
        self.run_log("replace", "--agent", "dev", "--by", "lead", "--note", "loops")
        self.assertEqual("old instructions", (self.workflow / "retired/dev-v1.md").read_text(encoding="utf-8"))
        self.assertTrue(learned.exists(), "what an area learned belongs to the area, not to the agent")
        self.assertIn("too early to judge (1 of", self.job())
        self.assertIn("dev v2", self.run_log("report"))

    def test_a_merged_log_is_still_read(self):
        self.job()
        log = self.workflow / "team-log.jsonl"
        log.write_text("<<<<<<< HEAD\n" + log.read_text(encoding="utf-8") + ">>>>>>> x\n", encoding="utf-8")
        out = self.run_log("report")
        self.assertIn("2 damaged lines", out)
        self.assertIn("| dev v1 (sonnet) | 1 |", out)

    def test_bad_input_writes_nothing(self):
        self.job("--big", "nonsense", ok=False)
        self.assertFalse((self.workflow / "team-log.jsonl").exists())

    def test_log_lines_are_plain_json(self):
        self.job("--seconds", "90", "--tokens", "1000")
        row = json.loads((self.workflow / "team-log.jsonl").read_text(encoding="utf-8"))
        self.assertEqual((90, 1000, 1), (row["seconds"], row["tokens"], row["version"]))


if __name__ == "__main__":
    unittest.main()

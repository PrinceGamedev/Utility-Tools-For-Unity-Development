"""Tests for Workflow~/workflow/scripts/job_time.py and finish.py with made-up records. Run: python Tests~/test_job.py"""
import json
import os
import pathlib
import re
import shutil
import subprocess
import sys
import tempfile
import unittest

SCRIPTS = pathlib.Path(__file__).resolve().parents[1] / "Workflow~/workflow/scripts"
sys.dont_write_bytecode = True
sys.path.insert(0, str(SCRIPTS))
import finish  # noqa: E402


def at(minute):
    return f"2026-01-31T{9 + minute // 60:02}:{minute % 60:02}:00Z"


class Records:
    """One made-up session: what was said and done, by the minute."""

    def __init__(self):
        self.lines, self.n = [], 0

    def person(self, minute, text):
        self.lines.append({"type": "user", "timestamp": at(minute), "message": {"content": text}})
        return self

    def call(self, start, end, name, twice=False, answer="ok", bad=False, **given):
        self.n += 1
        ask = {"type": "assistant", "timestamp": at(start), "message": {"id": f"m{self.n}", "usage": {"input_tokens": 10, "output_tokens": 100},
               "content": [{"type": "tool_use", "id": f"t{self.n}", "name": name, "input": given}]}}
        answer = {"type": "user", "timestamp": at(end), "message": {"content": [{"type": "tool_result", "tool_use_id": f"t{self.n}", "content": answer, "is_error": bad}]}}
        self.lines += [ask, ask, answer, answer] if twice else [ask, answer]
        return self

    def says(self, minute):
        self.n += 1
        self.lines.append({"type": "assistant", "timestamp": at(minute), "message": {"id": f"m{self.n}", "usage": {"input_tokens": 10, "output_tokens": 100}, "content": [{"type": "text", "text": "done"}]}})
        return self

    def write(self, path):
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text("\n".join(json.dumps(x) for x in self.lines), encoding="utf-8")


class JobTests(unittest.TestCase):
    def setUp(self):
        self.root = pathlib.Path(tempfile.mkdtemp()).resolve()
        shutil.copytree(SCRIPTS, self.root / "game/.claude/workflow/scripts", ignore=shutil.ignore_patterns("__pycache__"))
        self.game = self.root / "game"
        self.records = self.root / "config/projects" / re.sub(r"[^A-Za-z0-9]", "-", str(self.game))

    def tearDown(self):
        shutil.rmtree(self.root)

    def run_script(self, script, *args, code=0, **env):
        env = {**{k: v for k, v in os.environ.items() if not k.startswith("CLAUDE")}, "CLAUDE_CONFIG_DIR": str(self.root / "config"), "CLAUDE_CODE_SESSION_ID": "aaaa1111", **env}
        r = subprocess.run([sys.executable, str(self.game / ".claude/workflow/scripts" / script), *args], capture_output=True, text=True, encoding="utf-8", env=env)
        self.assertEqual(code, r.returncode, r.stdout + r.stderr)
        return r.stdout + r.stderr

    def agent(self, records, kind="team-ui-builder", what="Build the shop"):
        folder = self.records / "aaaa1111/subagents"
        records.write(folder / f"agent-{kind}.jsonl")
        (folder / f"agent-{kind}.meta.json").write_text(json.dumps({"agentType": kind, "description": what, "model": "sonnet"}))

    def value(self, out, key):
        return int(re.search(rf"^{key}\s+([\d,]+)", out, re.M)[1].replace(",", ""))

    # ---------- job_time ----------

    def test_every_minute_has_one_cause_and_repeated_records_count_once(self):
        (Records().person(0, "build it").call(2, 12, "Bash", twice=True, command="python .claude/workflow/scripts/unity.py send ui-1 s refresh")
         .call(13, 14, "Read", file_path="a.png").says(15).person(45, "thanks").says(46)).write(self.records / "aaaa1111.jsonl")
        out = self.run_script("job_time.py", "this")
        self.assertEqual(46, self.value(out, "clock_min"))
        self.assertEqual(30, self.value(out, "person_min"))
        self.assertEqual(10, self.value(out, "unity_min"))
        self.assertEqual(1, self.value(out, "tools_min"))
        self.assertEqual(5, self.value(out, "model_min"))
        self.assertEqual(2, self.value(out, "calls"))
        self.assertEqual(16, self.value(out, "work_min"))
        self.assertEqual(1, self.value(out, "one_wait_calls"))

    def test_agents_are_work_even_when_the_person_writes_next(self):
        Records().person(0, "go").call(1, 2, "Agent", subagent_type="team-ui-builder").says(3).person(33, "how is it?").says(34).write(self.records / "aaaa1111.jsonl")
        self.agent(Records().person(2, "brief").call(4, 24, "Bash", command="x report.txt FINISHED; sleep 5").says(30))
        out = self.run_script("job_time.py", "this")
        self.assertEqual(0, self.value(out, "person_min"))
        self.assertEqual(30, self.value(out, "agents_min"))
        self.assertEqual(20, self.value(out, "did_test"))
        self.assertEqual(4 + 28, self.value(out, "all_workers_min"))

    def test_a_long_background_run_is_counted(self):
        Records().person(0, "go").call(1, 1, "Bash", command="run it").says(1).person(31, "<task-notification> done").says(32).write(self.records / "aaaa1111.jsonl")
        self.assertEqual(30, self.value(self.run_script("job_time.py", "this"), "did_background"))

    def test_only_the_named_window_counts_and_the_job_is_kept(self):
        Records().person(0, "a").says(10).person(60, "b").says(75).write(self.records / "aaaa1111.jsonl")
        out = self.run_script("job_time.py", "job", "aaaa", "Shop", "3", "2026-01-31T10:00..2026-01-31T11:00")
        self.assertEqual(15, self.value(out, "work_min"))
        self.assertIn("work_min_per_screen", out)
        self.assertEqual("Shop", json.loads((self.game / "Logs/JobTimes.json").read_text())[0]["name"])
        self.assertIn("Shop", self.run_script("job_time.py", "again"))
        phases = self.run_script("job_time.py", "phases", "aaaa", "first=2026-01-31T09:00..2026-01-31T09:30", "second=2026-01-31T10:00..2026-01-31T11:00")
        self.assertRegex(phases, r"first .* 10 +10 +0 ")
        self.assertRegex(phases, r"second .* 15 +15 +0 ")

    # ---------- finish ----------

    def test_a_clean_job_is_finished(self):
        Records().person(0, "fix it").call(1, 2, "Bash", command="grep DOTween.Sequence a.cs").says(3).write(self.records / "aaaa1111.jsonl")
        self.assertIn("FINISHED: nothing left open", self.run_script("finish.py"))

    def test_an_unrated_agent_keeps_the_job_open_until_it_is_rated(self):
        Records().person(0, "go").says(1).write(self.records / "aaaa1111.jsonl")
        self.agent(Records().person(1, "brief").says(2))
        out = self.run_script("finish.py", code=1)
        self.assertIn("nobody rated team-ui-builder: Build the shop", out)
        command = re.search(r"team_log\.py (add .*)", out)[1].replace("<ui|motion|code|art|testing|review>", "ui").replace("<how often>", "1")
        self.run_script("team_log.py", *[x.strip('"') for x in re.findall(r'"[^"]*"|\S+', command)])
        self.assertIn("FINISHED: nothing left open", self.run_script("finish.py"))

    def test_a_rating_from_before_the_session_does_not_count(self):
        Records().person(0, "go").says(1).write(self.records / "aaaa1111.jsonl")
        self.agent(Records().person(1, "brief").says(2))
        (self.game / ".claude/workflow/team-log.jsonl").write_text('{"t": "2025-01-01T00:00:00Z", "type": "job", "agent": "team-ui-builder"}\n')
        self.assertIn("nobody rated", self.run_script("finish.py", code=1))

    def test_motion_needs_a_look_into_the_library(self):
        r = Records().person(0, "go").call(1, 2, "Write", file_path="A.cs", content="x.DOScale(1f, .2f)")
        r.write(self.records / "aaaa1111.jsonl")
        self.assertIn("without a look into the library", self.run_script("finish.py", code=1))
        r.call(3, 4, "Bash", command="python .claude/library/lib.py best popup-opens").write(self.records / "aaaa1111.jsonl")
        self.assertIn("FINISHED: nothing", self.run_script("finish.py"))

    def test_a_lookup_that_failed_is_none(self):
        r = Records().person(0, "go").call(1, 2, "Write", file_path="A.cs", content="x.DOScale(1f, .2f)")
        r.call(3, 4, "Bash", command="for m in button; do python .claude/library/lib.py best $m | head; done", answer="python: can't open file 'D:\\\\x\\\\Mockup\\\\.claude\\\\library\\\\lib.py'").write(self.records / "aaaa1111.jsonl")
        self.assertIn("without a look into the library", self.run_script("finish.py", code=1))
        self.assertRegex(self.run_script("job_time.py", "this"), r"library +0\b")

    def test_a_page_is_checked_after_its_last_change(self):
        r = Records().person(0, "go").call(1, 2, "Write", file_path="Docs/Shop/Mockup/motion.js", content="x")
        r.write(self.records / "aaaa1111.jsonl")
        self.assertIn("not checked against the written rules", self.run_script("finish.py", code=1))
        r.call(3, 4, "Bash", command="python .claude/workflow/preview/film.py check Previews/Win/preview.html").write(self.records / "aaaa1111.jsonl")
        self.assertIn("FINISHED: nothing", self.run_script("finish.py"))
        r.call(5, 6, "Edit", file_path="Previews/Win/page.js", old_string="a", new_string="b").write(self.records / "aaaa1111.jsonl")
        self.assertIn("not checked against", self.run_script("finish.py", code=1))

    # ---------- repeats ----------

    def mark(self, folder, *texts, **more):
        folder = self.game / folder
        folder.mkdir(parents=True)
        rows = [{"id": i, "text": t, "saved": "2026-01-31 23:30:00", "done": True, **more} for i, t in enumerate(texts, 1)]
        (folder / "comments.json").write_text(json.dumps({"next": 9, "items": rows[:1], "old": rows[1:]}), encoding="utf-8")

    def test_what_repeated_is_told_with_what_ends_it(self):
        rules = self.game / ".claude/workflow/ui"
        rules.mkdir()
        (rules / "layout.md").write_text("- **A line of parts is centred as one piece.**", encoding="utf-8")
        self.mark("Docs/Shop", "Text Is not centerd", "it is not ceneterd in vertcally")
        self.mark("Docs/Other", "rays are worst", "glow is too strong")
        r = Records().person(0, "Lets work on the shop").call(1, 2, "Read", file_path="Docs/Shop/comments.json").person(3, "read").person(5, "read commnets").person(6, "<command-name>x</command-name>")
        r.person(8, "make a new button").says(9).write(self.records / "aaaa1111.jsonl")
        Records().person(0, "the text is not aligned").write(self.records / "bbbb2222.jsonl")
        out = self.run_script("repeats.py")
        self.assertRegex(out, r"centring and alignment: 2 times in this job, 3 times in 14 days.*\(layout.md\), so it was not followed")
        self.assertIn("run ui.check", out)
        self.assertRegex(out, r"asking you to read or to look: 2 times")
        self.assertNotIn("shine, rays", out, "marks on a page this job did not touch")
        self.assertNotIn("new button", out)
        self.assertIn("REPEATED", self.run_script("finish.py"))

    def test_commands_that_repeat(self):
        r = Records().person(0, "go")
        for i in range(4):
            r.call(2 * i + 1, 2 * i + 2, "Bash", command="cd /d/x; python tools/shot.py take", bad=i < 3).call(20 + i, 20 + i, "Bash", command='unity.py send a b "run perflab.build"')
        r.write(self.records / "aaaa1111.jsonl")
        out = self.run_script("repeats.py")
        self.assertIn("`shot.py take` failed 3 times", out)
        self.assertIn("`run perflab.build` 4 times", out)

    def test_nothing_repeated(self):
        Records().person(0, "build a shop").says(3).write(self.records / "aaaa1111.jsonl")
        self.assertIn("nothing repeated", self.run_script("repeats.py"))

    def test_what_was_left_in_unity_is_named(self):
        Records().person(0, "go").call(1, 2, "Bash", command="unity.py send ui-4821 s1 play").says(3).write(self.records / "aaaa1111.jsonl")
        console = self.game / "Logs/AIConsole"
        (console / "queue").mkdir(parents=True)
        (console / "status.txt").write_text("state=ok mode=play lease=ui-4821 lease_until=x")
        (console / "queue/ui-4821_1.txt").write_text("refresh")
        (console / "queue/other-1111_1.txt").write_text("refresh")
        (console / "keys.json").write_text('{"keys": [{"agent": "ui-4821"}, {"agent": "other-1111"}]}')
        out = self.run_script("finish.py", code=1)
        for part in ("still reserved by ui-4821", "the game still runs", "ui-4821_1.txt", "ui-4821 still holds keys", "NOT FINISHED: 4 open"):
            self.assertIn(part, out)
        self.assertNotIn("other-1111", out)

    def test_an_unknown_session_is_never_called_finished(self):
        self.assertIn("NOT CHECKED", self.run_script("finish.py", code=2, CLAUDE_CODE_SESSION_ID="zzzz"))

    def test_only_this_sessions_old_shells_are_leftovers(self):
        rows = [(10, 1, 900, "claude.exe", "claude"), (11, 10, 700, "bash.exe", "cat >> /dev/null"), (12, 10, 1, "bash.exe", "young"),
                (13, 10, 700, "node.exe", "an MCP server"), (14, 99, 700, "bash.exe", "another session"), (15, 10, 700, "bash", "this script's own shell"), (16, 15, 700, "python", "finish.py")]
        self.assertEqual([11], [r[0] for r in finish.leftover(rows, 10, 16)])

    def test_the_real_process_list_can_be_read(self):
        rows = finish.processes()
        self.assertIn(os.getpid(), [r[0] for r in rows])

    def test_times_of_ps(self):
        self.assertEqual([0, 5, 65, 1500], [finish.elapsed(x) for x in ("00:42", "05:01", "01:05:00", "1-01:00:00")])


if __name__ == "__main__":
    unittest.main()

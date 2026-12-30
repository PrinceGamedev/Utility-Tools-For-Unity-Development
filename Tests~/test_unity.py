"""Tests for Workflow~/workflow/scripts/unity.py with a pretend Unity. Run: python Tests~/test_unity.py"""
import json
import os
import pathlib
import shutil
import subprocess
import sys
import tempfile
import threading
import time
import unittest

SCRIPT = pathlib.Path(__file__).resolve().parents[1] / "Workflow~/workflow/scripts/unity.py"


class PretendUnity(threading.Thread):
    """Answers requests like the AI Console. `run x` commands do what `runs` says."""

    def __init__(self, root):
        super().__init__(daemon=True)
        self.folder = root / "Logs/AIConsole"
        for sub in ("queue", "results"):
            (self.folder / sub).mkdir(parents=True)
        self.status("state=ok mode=edit")
        self.runs, self.log, self.playing, self.refuse_play, self.deaf, self.over = {}, [], False, 0, False, False

    def status(self, line):
        (self.folder / "status.txt").write_text(line + "\n", encoding="utf-8")

    def run(self):
        while not self.over:
            for request in sorted((self.folder / "queue").glob("*.txt")) if not self.deaf else []:
                lines = request.read_text(encoding="utf-8").splitlines()
                answers = [f"#{i} {c} -> {self.do(c)}" for i, c in enumerate(lines[1:], 1)]
                request.unlink()
                (self.folder / "results" / request.name).write_text("\n".join(["state=done", *answers, "status: state=ok"]), encoding="utf-8")
                with (self.folder / "history.jsonl").open("a") as f:
                    f.write("{}\n")
            time.sleep(0.02)

    def do(self, command):
        self.log.append(command)
        if command == "play" and self.refuse_play:
            self.refuse_play -= 1
            return "failed: a script changed while the game started, so Unity stopped it — `play` again"
        if command in ("play", "stop"):
            self.playing = command == "play"
        if command in self.runs:
            return self.runs[command]() or "done: ok"
        return "done: ok"


class UnityTests(unittest.TestCase):
    def setUp(self):
        self.root = pathlib.Path(tempfile.mkdtemp())
        self.workflow = self.root / ".claude/workflow"
        (self.workflow / "scripts").mkdir(parents=True)
        (self.workflow / "game-tests").mkdir()
        self.script = shutil.copy(SCRIPT, self.workflow / "scripts")
        self.unity = PretendUnity(self.root)
        self.unity.start()

    def tearDown(self):
        self.unity.over = True
        self.unity.join()
        shutil.rmtree(self.root)

    def call(self, *args, code=0):
        r = subprocess.run([sys.executable, self.script, *args], capture_output=True, text=True, encoding="utf-8", timeout=40)
        self.assertEqual(code, r.returncode, r.stdout + r.stderr)
        return r.stdout + r.stderr

    def register(self, name, says="ok    all\nFINISHED: all passed", delay=0.1, **more):
        """A game test that writes its report a moment after it was started, as the game does."""
        report = self.root / f"Logs/Tests/{name}.txt"
        report.parent.mkdir(parents=True, exist_ok=True)

        def start():
            assert self.unity.playing, name + " was started outside the game"
            threading.Timer(delay, lambda: report.write_text(says, encoding="utf-8")).start()

        self.unity.runs[f"run {name}.test"] = start
        (self.workflow / f"game-tests/{name}.json").write_text(json.dumps({"run": f"run {name}.test", "report": f"Logs/Tests/{name}.txt", **more}), encoding="utf-8")
        return report

    # ---------- send ----------

    def test_send_prints_the_answer_once_it_is_there(self):
        self.assertIn("#2 run a -> done: ok", self.call("send", "ui-1", "s1", "refresh", "run a"))
        self.assertEqual(["refresh", "run a"], self.unity.log)

    def test_a_failed_command_ends_with_1(self):
        self.unity.runs["run a"] = lambda: "failed: no such thing"
        self.assertIn("no such thing", self.call("send", "ui-1", "s1", "run a", code=1))

    def test_a_place_in_line_is_not_an_answer(self):
        self.unity.deaf = True

        def later():
            time.sleep(0.5)
            for q in (self.unity.folder / "queue").glob("*.txt"):
                (self.unity.folder / "results" / q.name).write_text("state=waiting place=1 of=1\n")
            time.sleep(0.8)
            self.unity.deaf = False

        threading.Thread(target=later).start()
        self.assertIn("state=done", self.call("send", "ui-1", "s1", "refresh"))

    def test_a_dialog_ends_the_wait_and_takes_the_request_back(self):
        self.unity.deaf = True
        self.unity.status('state=blocked for=9s dialog="Save?" buttons="Yes|No"')
        out = self.call("send", "ui-1", "s1", "refresh", code=2)
        self.assertIn("Buttons: Yes | No", out)
        self.assertIn("They must click it in Unity", out, "answers are off in this project")
        self.assertEqual([], list((self.unity.folder / "queue").iterdir()))

    def test_a_dialog_that_comes_back_offers_to_remember_and_its_answer_is_one_command(self):
        self.unity.deaf = True
        self.assertIn("no dialog is open", self.call("answer", "Development", code=1))
        self.unity.status('state=blocked for=44s seen=8 dialog="Build Checklist" text="Which panel?" buttons="Development|Release" answer="tell the user; to press a button they chose, write its label to x/dialog.txt; it keeps coming back"')
        out = self.call("send", "ui-1", "s1", "run perflab.build", code=2)
        for part in ('"Build Checklist": Which panel?', "It came 8 times", "Never choose for them", "--remember"):
            self.assertIn(part, out)
        taken = []

        def watchdog():
            file = self.unity.folder / "dialog.txt"
            while not file.exists():
                time.sleep(.02)
            taken.append(file.read_text(encoding="utf-8"))
            file.unlink()
            (self.unity.folder / "dialog-result.txt").write_text('pressed "Development" in dialog="Build Checklist"\n')
        thread = threading.Thread(target=watchdog, daemon=True)
        thread.start()
        self.assertIn("pressed", self.call("answer", "Development", "--remember"))
        thread.join(5)
        self.assertEqual(["Development\nremember\n"], taken)

    def test_silence_ends_the_wait(self):
        self.unity.deaf = True
        out = self.call("send", "ui-1", "s1", "refresh", "--quiet", "0.02", code=2)
        self.assertIn("nothing happened", out)

    def test_work_for_others_is_not_silence_but_the_limit_counts(self):
        self.unity.deaf = True
        stop = threading.Event()

        def others():
            while not stop.wait(0.2):
                with (self.unity.folder / "history.jsonl").open("a") as f:
                    f.write("{}\n")

        threading.Thread(target=others, daemon=True).start()
        out = self.call("send", "ui-1", "s1", "refresh", "--quiet", "0.02", "--limit", "0.05", code=2)
        stop.set()
        self.assertIn("minutes are over", out)

    def test_the_project_can_use_another_folder(self):
        (self.root / "ProjectSettings").mkdir()
        (self.root / "ProjectSettings/UtilityToolsConsole.asset").write_text("  aiFolder: Logs/Elsewhere\n")
        self.assertIn("Elsewhere", self.call("send", "ui-1", "s1", "refresh", code=1))

    # ---------- until ----------

    def test_until_ignores_what_was_written_before(self):
        report = self.root / "r.txt"
        report.write_text("FINISHED old")
        os.utime(report, (time.time() - 60,) * 2)
        threading.Timer(0.7, lambda: report.write_text("step 1\nFINISHED new")).start()
        out = self.call("until", "r.txt", "FINISHED")
        self.assertIn("FINISHED new", out)

    # ---------- the shared test run ----------

    def test_every_test_gets_its_own_game_and_the_save_is_always_restored(self):
        (self.workflow / "game-tests/_start.json").write_text('{"before": ["run save.backup"], "after": ["run save.restore"]}')
        self.register("shop")
        self.register("mail", says="ok a\nFAIL  the letter opens\nFINISHED: 1 failed")
        out = self.call("tests", "ui-1", "s1", code=1)
        self.assertIn("mail: FAILED", out)
        self.assertIn("FAIL  the letter opens", out)
        self.assertIn("shop: passed", out)
        self.assertIn("1 of 2 passed", out)
        one = lambda n: ["refresh", "run save.backup", "play", f"run {n}.test", "stop", "run save.restore", "lease release"]
        self.assertEqual(one("mail") + one("shop"), [c for c in self.unity.log if not c.startswith(("lease take", "lease renew"))])
        self.assertEqual(2, sum(c.startswith("lease take 15 game tests: ") for c in self.unity.log))

    def test_tests_can_share_a_game(self):
        self.register("a")
        self.register("b", fresh=False)
        self.assertIn("2 of 2 passed", self.call("tests", "ui-1", "s1"))
        self.assertEqual(1, self.unity.log.count("play"))
        self.assertEqual(1, self.unity.log.count("stop"))

    def test_what_one_test_needs_is_done_after_the_save_is_kept_and_before_its_game(self):
        (self.workflow / "game-tests/_start.json").write_text('{"before": ["run save.backup"], "after": ["run save.restore"]}')
        self.register("a")
        self.register("b", before=["run b.prepare"], fresh=False)  # it needs its own start, whatever it says
        self.assertIn("2 of 2 passed", self.call("tests", "ui-1", "s1"))
        log = self.unity.log
        self.assertEqual(1, log.count("run b.prepare"))
        i = log.index("run b.prepare")
        self.assertEqual(["run save.backup", "run b.prepare", "play"], log[i - 1:i + 2])

    def test_only_the_named_ones(self):
        self.register("a")
        self.register("b")
        self.assertIn("1 of 1 passed", self.call("tests", "ui-1", "s1", "b"))
        self.assertNotIn("run a.test", self.unity.log)
        self.assertIn("not registered: c", self.call("tests", "ui-1", "s1", "c", code=1))

    def test_a_script_saved_during_the_start_costs_one_more_try(self):
        self.register("a")
        self.unity.refuse_play = 1
        self.assertIn("1 of 1 passed", self.call("tests", "ui-1", "s1"))
        self.assertEqual(1, self.unity.log.count("refresh"))

    def test_no_test_runs_outside_the_game(self):
        self.register("a")
        self.unity.refuse_play = 9
        out = self.call("tests", "ui-1", "s1", code=1)
        self.assertIn("a: DID NOT START", out)
        self.assertNotIn("run a.test", self.unity.log)
        self.assertIn("lease release", self.unity.log)

    def test_a_test_that_can_not_start_does_not_stop_the_others(self):
        self.register("a")
        self.register("b")
        self.unity.runs["run a.test"] = lambda: "failed: no command with this id"
        out = self.call("tests", "ui-1", "s1", code=1)
        self.assertIn("a: DID NOT START", out)
        self.assertIn("1 of 2 passed", out)

    def test_a_test_that_hangs_is_named_and_the_game_is_closed(self):
        self.register("a", delay=99)
        self.register("b")
        out = self.call("tests", "ui-1", "s1", "--quiet", "0.03", code=1)
        self.assertIn("a: DID NOT FINISH", out)
        self.assertIn("b: passed", out)
        self.assertFalse(self.unity.playing)


if __name__ == "__main__":
    unittest.main()

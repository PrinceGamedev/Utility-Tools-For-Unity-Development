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
        if command == "play" and self.playing:
            return "done: already in Play Mode"
        if command in ("play", "stop"):
            self.playing = command == "play"
            self.status("state=ok mode=" + ("play" if self.playing else "edit"))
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

    # ---------- the lead's watcher ----------

    ASKS = 'state=blocked for={}s seen=8 dialog="Build Checklist" text="Which panel?" buttons="Development|Release" answer="press: write its label to x/dialog.txt"'

    def start(self, *args):
        p = subprocess.Popen([sys.executable, self.script, *args], stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, encoding="utf-8")
        self.addCleanup(lambda: (p.poll() is None and p.kill(), p.wait(), p.stdout.close()))
        return p

    def said(self, p, code=0):
        out = p.communicate(timeout=20)[0]
        self.assertEqual(code, p.returncode, out)
        return out

    def lead_says(self, word):
        file = self.unity.folder / "dialog-lead.txt"
        for _ in range(100):
            if file.exists() and word in file.read_text(encoding="utf-8"):
                return
            time.sleep(0.05)
        self.fail(f"never {word}")

    def test_the_lead_is_told_and_everybody_else_just_waits(self):
        lead = self.start("dialogs")
        self.lead_says("watching")
        self.unity.deaf = True
        self.unity.status(self.ASKS.format(3))
        agents = [self.start("send", f"ui-{n}", "s1", f"run {n}", "--quiet", "0.05") for n in "ab"]
        out = self.said(lead)
        for part in ('"Build Checklist": Which panel?', "Development | Release", "It came 8 times", "dialogs --next"):
            self.assertIn(part, out)
        after = self.start("dialogs", "--next")
        time.sleep(4.5)  # longer than --quiet: a person needs time
        self.assertEqual([None, None, None], [p.poll() for p in (*agents, after)], "nobody gives up, and it is not asked twice")
        self.unity.status("state=ok")
        self.unity.deaf = False
        for waiting in agents:
            self.assertIn("done: ok", self.said(waiting))
        self.lead_says("watching")
        self.unity.status(self.ASKS.format(1))
        self.assertIn("Which panel?", self.said(after), "the same dialog came again: a new question")

    def test_a_dialog_right_after_the_answer_is_a_new_question(self):
        self.unity.status(self.ASKS.format(30))
        self.said(self.start("dialogs"))
        after = self.start("dialogs", "--next")
        time.sleep(2)
        self.assertIsNone(after.poll())
        self.unity.status(self.ASKS.format(1))
        self.assertIn("Which panel?", self.said(after))

    def test_an_old_question_holds_nobody(self):
        self.unity.deaf = True
        self.unity.status(self.ASKS.format(5))
        file = self.unity.folder / "dialog-lead.txt"
        file.write_text("0\nasked\nBuild Checklist: Which panel?\n", encoding="utf-8")
        os.utime(file, (time.time() - 4000,) * 2)
        self.assertIn("the lead asks, not you", self.call("send", "ui-1", "s1", "run a", code=2))

    def test_the_watcher_ends_with_the_job_and_there_is_only_one(self):
        lead = self.start("dialogs")
        self.lead_says("watching")
        self.assertIn("already", self.call("dialogs"))
        (self.unity.folder / "dialog-lead.txt").write_text("0\nend\n\n", encoding="utf-8")
        self.assertIn("the job is closed", self.said(lead))

    def test_what_came_often_can_be_asked_before(self):
        (self.unity.folder / "dialogs-seen.txt").write_text("6\tWarning|The input system\n3\tCompiling Scripts|Running\n1\tSave?|Once\n8\tBuild Checklist|Which panel?\n", encoding="utf-8")
        settings = self.root / "ProjectSettings/UtilityToolsConsole.asset"
        settings.parent.mkdir()
        settings.write_text("  aiFolder: Logs/AIConsole\n  dialogRules:\n  - title: Build Checklist\n    button: Development\n", encoding="utf-8")
        out = self.call("dialogs", "--often").strip().splitlines()
        self.assertEqual(2, len(out), out)
        self.assertIn("remembered", out[0])
        self.assertTrue(out[1].startswith('6 times  "Warning"') and "remembered" not in out[1])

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

    # ---------- what the game opens by itself ----------

    def begin(self, **more):
        (self.workflow / "game-tests/_start.json").write_text(json.dumps({"before": ["run save.backup"], "after": ["run save.restore"], **more}))

    def covered(self, *covers):
        """The start screen with these things over it. Their close commands take them away, one by one."""
        over = list(covers)
        for cover in covers:
            self.unity.runs[f"run close.{cover}"] = lambda c=cover: over.remove(c)
        answer = self.unity.do
        self.unity.do = lambda c: (self.unity.log.append(c), f"failed: covered by UI/{over[0]}_Screen/Body" if over else "done: can be tapped")[1] if c.startswith("reach ") else answer(c)
        return over

    def test_an_unknown_popup_ends_the_run_at_once_and_is_named(self):
        self.begin(ready="Play")
        self.register("a")
        self.register("b")
        self.covered("Gift")
        out = self.call("tests", "ui-1", "s1", code=1)
        self.assertIn("a: BLOCKED, nothing was tested. Over the start screen lies: UI/Gift_Screen/Body", out)
        self.assertIn("1 not run", out)
        self.assertIn('"covers"', out)
        self.assertNotIn("run a.test", self.unity.log)
        self.assertEqual(["stop", "run save.restore", "lease release"], self.unity.log[-3:])

    def test_a_start_screen_that_never_comes_is_not_called_a_popup(self):
        self.begin(ready="Play")
        self.register("a")
        self.unity.runs["reach Play | 3 |  | "] = lambda: "failed: no active object named Play in the running game"
        out = self.call("tests", "ui-1", "s1", code=1)
        self.assertIn("The start screen never came: no active object named Play", out)
        self.assertNotIn('"covers"', out)

    def test_known_popups_are_taken_away_one_after_another(self):
        self.begin(ready="Play", quiet=1, covers={"Gift": "run close.Gift", "Offer": "run close.Offer", "Loading": "wait"})
        self.register("a")
        self.covered("Gift", "Offer")
        self.assertIn("1 of 1 passed", self.call("tests", "ui-1", "s1"))
        self.assertIn("reach Play | 1 | Gift, Offer | Loading", self.unity.log)

    def test_a_popup_its_command_does_not_close_is_not_tried_for_ever(self):
        self.begin(ready="Play", covers={"Gift": "run nothing"})
        self.register("a")
        self.covered("Gift")
        self.assertIn("does not take away", self.call("tests", "ui-1", "s1", code=1))

    def test_a_test_can_deal_with_the_start_itself(self):
        self.begin(ready="Play")
        self.register("a", ready=False)
        self.covered("Gift")
        self.assertIn("1 of 1 passed", self.call("tests", "ui-1", "s1"))

    def test_a_test_that_starts_the_game_itself(self):
        self.begin(ready="Play")
        report = self.root / "Logs/Tests/a.txt"
        report.parent.mkdir(parents=True)

        def start():
            assert not self.unity.playing, "it wants to start the game itself"
            threading.Timer(4, lambda: report.write_text("## PASS a")).start()  # longer out of the game than others may be
        self.unity.runs["run a.check"] = start
        (self.workflow / "game-tests/a.json").write_text(json.dumps({"run": "run a.check", "report": "Logs/Tests/a.txt", "done": "## (PASS|FAIL) a", "game": "own"}))
        self.register("b", ready=False, fresh=False)
        self.assertIn("2 of 2 passed", self.call("tests", "ui-1", "s1"))
        self.assertEqual(1, self.unity.log.count("run save.backup"), "only for b")
        self.assertEqual(1, self.unity.log.count("play"))

    def test_a_check_of_its_own_that_refuses_is_a_fault(self):
        self.unity.runs["run a.check"] = lambda: "failed: an open scene has unsaved changes"
        (self.workflow / "game-tests/a.json").write_text('{"run": "run a.check", "report": "a.txt", "game": "own"}')
        self.assertIn("unsaved changes", self.call("tests", "ui-1", "s1", code=1))

    # ---------- runs that meet each other ----------

    def plan(self, agent="ui-1"):
        return self.unity.folder / f"testruns/{agent}.json"

    def test_an_agent_has_one_run_at_a_time(self):
        self.register("a", delay=3)
        first = subprocess.Popen([sys.executable, self.script, "tests", "ui-1", "s1"], stdout=subprocess.PIPE, text=True, encoding="utf-8")
        while "run a.test" not in self.unity.log:
            time.sleep(.05)
        before = list(self.unity.log)
        self.assertIn("still going", self.call("tests", "ui-1", "s1", code=1))
        self.assertEqual(before, self.unity.log[:len(before)])
        self.assertIn("1 of 1 passed", first.communicate(timeout=30)[0])
        self.assertEqual(1, self.unity.log.count("stop"))

    def test_a_game_somebody_else_started_is_left_alone(self):
        self.begin()
        self.register("a")
        self.unity.playing = True
        self.assertIn("DID NOT START", self.call("tests", "ui-1", "s1", code=1))
        self.assertNotIn("stop", self.unity.log)
        self.assertNotIn("run save.restore", self.unity.log)

    def test_the_report_of_another_test_is_no_result_once_the_game_is_closed(self):
        report = self.register("a", delay=99)

        def other():
            while "run a.test" not in self.unity.log:
                time.sleep(.05)
            self.unity.do("stop")
            report.write_text("FINISHED: all passed")
        threading.Thread(target=other).start()
        out = self.call("tests", "ui-1", "s1", code=1)
        self.assertIn("its game was closed before it was through", out)

    def killed(self, answer):
        self.plan().parent.mkdir(exist_ok=True)
        self.plan("old-1").write_text(json.dumps({"agent": "old-1", "beat": time.time() - 100, "over": False, "request": "old-1_5.txt", "after": ["run save.restore"], "tests": []}))
        if answer:
            (self.unity.folder / "results/old-1_5.txt").write_text(answer)

    def test_what_a_killed_run_left_is_put_back_first_and_only_once(self):
        self.begin()
        self.register("a")
        self.killed("state=done\n#1 run save.backup -> done: ok\n#2 play -> done: ok")
        out = self.call("tests", "ui-1", "s1")
        self.assertIn("old-1's test run was killed", out)
        self.assertLess(self.unity.log.index("run save.restore"), self.unity.log.index("run save.backup"))
        self.assertNotIn("killed", self.call("tests", "ui-1", "s1"))

    def test_a_killed_run_that_still_waited_is_taken_out_of_the_line(self):
        self.begin()
        self.register("a")
        self.killed("")
        self.unity.deaf = True
        left = self.unity.folder / "queue/old-1_5.txt"
        left.write_text("session x\nrun save.backup\nplay")
        threading.Timer(1.5, lambda: setattr(self.unity, "deaf", False)).start()
        self.call("tests", "ui-1", "s1")
        self.assertEqual(1, self.unity.log.count("run save.restore"), "its own, not one for a save that was never changed")

    # ---------- no needless repeats ----------

    def test_a_test_that_passed_waits_until_something_it_touches_changes(self):
        part = self.root / "Assets/Shop/Shop.cs"
        part.parent.mkdir(parents=True)
        part.write_text("1")
        self.register("shop", touches=["Assets/Shop"])
        self.register("mail")
        self.assertIn("2 of 2 passed", self.call("tests", "ui-1", "s1"))
        out = self.call("tests", "ui-2", "s2")
        self.assertIn("shop: passed before", out)
        self.assertIn("1 of 1 passed", out, "mail says nothing about what it touches")
        self.assertIn("2 of 2 passed", self.call("tests", "ui-1", "s1", "--again"))
        part.write_text("2, changed")
        self.assertIn("2 of 2 passed", self.call("tests", "ui-1", "s1"))

    def test_a_test_that_failed_is_always_played_again(self):
        self.register("shop", says="FAIL x\nFINISHED", touches=["Assets/Shop"])
        self.call("tests", "ui-1", "s1", code=1)
        self.assertIn("shop: FAILED", self.call("tests", "ui-1", "s1", code=1))

    def test_the_plan_tells_the_panel_everything(self):
        self.register("a")
        self.register("b", says="FAIL it broke\nFINISHED")
        self.call("tests", "ui-1", "s1", code=1)
        data = json.loads(self.plan().read_text(encoding="utf-8"))
        self.assertTrue(data["over"])
        self.assertEqual([("a", "passed"), ("b", "failed")], [(t["name"], t["state"]) for t in data["tests"]])
        self.assertEqual("FAIL it broke", data["tests"][1]["note"])
        self.assertEqual("", data["request"])


if __name__ == "__main__":
    unittest.main()

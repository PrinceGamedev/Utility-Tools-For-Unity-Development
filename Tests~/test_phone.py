"""Tests for Workflow~/skills/phone-check/scripts/phone.py with a pretend phone. Run: python Tests~/test_phone.py"""
import contextlib
import importlib.util
import io
import json
import pathlib
import shutil
import sys
import tempfile
import textwrap
import threading
import time
import unittest

SCRIPT = pathlib.Path(__file__).resolve().parents[1] / "Workflow~/skills/phone-check/scripts/phone.py"
APP = "com.test.game"

# Answers like an Android 14 phone whose game draws a frame every 16.67 ms since the phone started.
FAKE_ADB = textwrap.dedent('''
    import json, os, pathlib, sys, time
    here = pathlib.Path(__file__).parent
    plan = json.loads((here / "plan.json").read_text())   # the seconds in which the game draws, and what is in front when it does not
    began = here / "began"
    a = " ".join(sys.argv[1:]).replace("-s TEST ", "")
    out = sys.stdout.write
    GAME, AD = "com.test.game/com.unity3d.player.UnityPlayerActivity", "com.test.game/com.google.android.gms.ads.AdActivity"
    LAYER, AD_LAYER = "SurfaceView[%s](BLAST)#271" % GAME, "SurfaceView[%s](BLAST)#300" % AD
    step = int(1e9 / plan.get("hz", 60))
    zero = float(began.read_text()) if began.exists() else time.monotonic()
    t = time.monotonic() - zero
    draws = lambda s: any(x <= s < y for x, y in plan["draws"])
    if a == "devices": out("List of devices attached\\nTEST\\tdevice\\n\\n")
    elif "getprop" in a: out({"ro.product.model": "P1", "ro.product.manufacturer": "Maker", "ro.build.version.release": "14"}.get(sys.argv[-1], "") + "\\n")
    elif "meminfo com" in a: out("           TOTAL PSS:   512000            TOTAL RSS:   600000\\n")
    elif "/proc/meminfo" in a: out("MemTotal:        3907880 kB\\n")
    elif "dumpsys package" in a: out("    versionName=1.2\\n    flags=[ DEBUGGABLE HAS_CODE ]\\n")
    elif "wm size" in a: out("Physical size: 1080x2340\\n")
    elif "battery" in a: out("  temperature: 312\\n")
    elif "pidof" in a: out("1234\\n" if t < plan.get("dies", 999) else "")
    elif "--list" in a:
        out("RequestedLayerState{Background for %s parentId=1}\\nRequestedLayerState{%s#270 parentId=2}\\nRequestedLayerState{StatusBar#8}\\n" % (LAYER, GAME))
        out("RequestedLayerState{%s parentId=270 relativeParentId=4 z=-2}\\n" % LAYER)
        if plan.get("front") == "ad" and not draws(t): out("RequestedLayerState{%s parentId=9 z=-2}\\n" % AD_LAYER)
    elif "--latency" in a:
        out("%d\\n" % step)
        now = time.monotonic_ns() // step; shown = []
        if AD_LAYER in a: shown = list(range(now - 126, now, 2))
        elif LAYER in a: shown = [i for i in range(now - 1200, now) if draws(i * step / 1e9 - zero)][-126:]
        for i in shown: out("%d\\t%d\\t%d\\n" % (i * step - 9, i * step, i * step + 5))
        out("0\\t9223372036854775807\\t0\\n")
        out("\\ndate %.9f\\n" % (time.monotonic() + 500000))
    elif "mCurrentFocus" in a:
        front = GAME if draws(t) else {"ad": AD, "shade": "NotificationShade", "game": GAME}[plan.get("front", "game")]
        out("  mCurrentFocus=Window{1 u0 %s}\\n" % front)
    elif a == "get-state": out("device\\n")
    elif a.startswith("logcat"):
        out("%17.6f  1234  901 I Unity   : [Check] rocket\\n" % (time.monotonic() + 500001)); sys.stdout.flush(); time.sleep(30)
''')


def load():
    spec = importlib.util.spec_from_file_location("phone", SCRIPT)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


class PhoneTests(unittest.TestCase):
    def setUp(self):
        self.root = pathlib.Path(tempfile.mkdtemp())
        self.phone = load()

    def tearDown(self):
        shutil.rmtree(self.root, ignore_errors=True)

    def run_it(self, *args, fails=None):
        out, argv = io.StringIO(), sys.argv
        sys.argv = ["phone.py", *map(str, args)]
        try:
            with contextlib.redirect_stdout(out):
                if fails:
                    with self.assertRaises(SystemExit) as stopped:
                        self.phone.main()
                    self.assertIn(fails, str(stopped.exception))
                else:
                    self.phone.main()
        finally:
            sys.argv = argv
        return out.getvalue()

    def recording(self, name, gaps_ms, log=(), **facts):
        folder = self.root / name
        folder.mkdir()
        t, times = 1000 * 10 ** 9, [1000 * 10 ** 9]
        for gap in gaps_ms:
            t += int(gap * 1e6)
            times.append(t)
        (folder / "frames.txt").write_text("\n".join(map(str, times)), encoding="utf8")
        (folder / "log.txt").write_text("\n".join(log), encoding="utf8")
        (folder / "info.json").write_text(json.dumps({"phone": "Maker P1", "refresh": 16666666, "frames": len(times), **facts}), encoding="utf8")
        return folder

    def test_a_steady_game_is_smooth(self):
        text = self.run_it("report", self.recording("a", [16.67] * 6000, ["  1001.000000  1  2 I Unity   : hello"]))
        self.assertIn("Phone check: SMOOTH", text)
        self.assertIn("60.0 of 60", text)
        self.assertIn("Late frames: 0 of 6000", text)
        self.assertIn("Errors in the log: 0", text)

    def test_hitches_are_found_with_their_time(self):
        text = self.run_it("report", self.recording("a", [16.67] * 600 + [120] + [16.67] * 600))
        self.assertIn("120 ms at 10.0 s", text)
        self.assertIn("1 of 100 ms or more", text)

    def test_a_freeze_is_never_smooth(self):
        text = self.run_it("report", self.recording("a", ([16.67] * 700 + [2500]) * 6))
        self.assertIn("STOOD STILL 6 TIME(S), up to 2.5 s", text)
        self.assertIn("worst 2500 ms", text)

    def test_repeated_hitches_are_not_smooth(self):
        self.assertIn("NOT SMOOTH", self.run_it("report", self.recording("a", ([16.67] * 180 + [110]) * 200)))
        self.assertIn("with hitches", self.run_it("report", self.recording("b", ([16.67] * 180 + [70]) * 200)))

    def test_another_app_in_front_and_missed_frames_are_left_out(self):
        gaps = [16.67] * 3000 + [4000] + [16.67] * 3000
        folder = self.recording("a", gaps)
        after = int((folder / "frames.txt").read_text().split()[3000])
        for key, says in (("away_after", "Left out: 4 s with another app"), ("lost_after", "a hitch in them is not seen")):
            text = self.run_it("report", self.recording(key, gaps, **{key: [after]}))
            self.assertIn("Phone check: SMOOTH", text)
            self.assertIn(says, text)

    def test_a_game_held_at_30_is_named_as_that(self):
        text = self.run_it("report", self.recording("a", [33.3] * 2000))
        self.assertIn("NOT SMOOTH", text)
        self.assertIn("runs at about 30, not 60", text)
        self.assertIn("SMOOTH", self.run_it("report", self.root / "a", "--target", 30).splitlines()[0])

    def test_marked_effects_show_first_and_later_uses(self):
        gaps = [16.67] * 120 + [90] + [16.67] * 600 + [16.67] * 300
        log = ["  1002.000000  1  2 I Unity   : [Check] rocket", "  1010.000000  1  2 I Unity   : [Check] rocket", "  1011.000000  1  2 I Other   : nothing"]
        text = self.run_it("report", self.recording("a", gaps, log))
        self.assertRegex(text, r"\| rocket \| 2 \| [\d.]+ \| 0\.5 \| 90 ms \| 17 ms \|")
        self.assertIn("90 ms at 2.0 s, during rocket", text)

    def test_an_effect_that_freezes_shows_it(self):
        text = self.run_it("report", self.recording("a", [16.67] * 120 + [1800] + [16.67] * 300, ["  1002.010000  1  2 I Unity   : [Check] bomb"]))
        self.assertRegex(text, r"\| bomb \| 1 \| [\d.]+ \| 1\.0 \| 1800 ms \| - \|")

    def test_marks_without_frames_are_named(self):
        text = self.run_it("report", self.recording("a", [16.67] * 300, ["  9000.000000  1  2 I Unity   : [Check] bomb"]))
        self.assertIn("No frames were seen for some starts of: bomb", text)

    def test_the_two_clocks_are_matched(self):
        text = self.run_it("report", self.recording("a", [16.67] * 120 + [90] + [16.67] * 300, ["  501002.000000  1  2 I Unity   : [Check] bomb"], clock=500000))
        self.assertIn("90 ms at 2.0 s, during bomb", text)

    def test_errors_are_the_games_own_and_counted_once(self):
        log = ["  1001.000000  7  2 E Unity   : NullReferenceException: x", "  1001.000000  7  2 E Unity   :   at Game.Play () [0x00000]", "  1001.000000  7  2 E Unity   : Game.Save:Write()", "  1003.000000  7  2 E Unity   : NullReferenceException: x",
               "  1003.500000  99  2 E AndroidRuntime: FATAL EXCEPTION: main"]
        text = self.run_it("report", self.recording("a", [16.67] * 300, log, pids=["7"]))
        self.assertIn("Errors in the log: 1", text)
        self.assertIn("2× NullReferenceException: x (first at 1 s)", text)

    def test_what_makes_it_doubtful_is_said(self):
        text = self.run_it("report", self.recording("a", [16.67] * 300, lost_after=[1, 2], closed=1, unplugged=True))
        for part in ("no log lines", "2 time(s) the phone answered too slowly", "closed 1 time(s)", "was disconnected", "Less than a minute"):
            self.assertIn(part, text)

    def test_two_recordings_are_compared(self):
        before, after = self.recording("a", [25] * 600), self.recording("b", [16.67] * 600)
        text = self.run_it("report", after, "--against", before)
        self.assertIn("60.0 of 60   (before: 40.0)", text)
        self.assertNotIn("proves nothing", text)
        self.assertIn("different phones", self.run_it("report", after, "--against", self.recording("c", [25] * 600, phone="Other")))

    def test_a_faster_screen_does_not_change_the_goal(self):
        self.assertIn("60.0 of 60", self.run_it("report", self.recording("a", [16.67] * 600, refresh=8333333)))

    def played(self, seconds, **plan):
        """The facts and the report of a recording from the pretend phone."""
        (self.root / "adb.py").write_text(FAKE_ADB, encoding="utf8")
        (self.root / "plan.json").write_text(json.dumps(plan), encoding="utf8")
        (self.root / "began").write_text(str(time.monotonic()), encoding="utf8")
        self.phone.ADB = [sys.executable, str(self.root / "adb.py")]
        folder = self.root / "new recording"
        text = self.run_it("record", folder, "--app", APP, "--seconds", seconds)
        self.assertIn("play now", text)
        return json.loads((folder / "info.json").read_text(encoding="utf8")), self.run_it("report", folder)

    def test_records_from_a_phone(self):
        facts, report = self.played(5, draws=[[-60, 99]])
        self.assertEqual((500, 31.2, 3.7, 0), (facts["memory_end_mb"], facts["heat_end"], facts["memory_gb"], len(facts["lost_after"])))
        self.assertAlmostEqual(500000, facts["clock"], delta=.05)
        self.assertEqual([["1234"], False, 0, []], [facts["pids"], facts["unplugged"], facts["closed"], facts["away_after"]])
        self.assertLess(facts["still_at_end"], 1)
        self.assertIn("60.0 of 60", report)
        self.assertIn("| rocket | 1 |", report)
        self.phone.ADB = [sys.executable, str(self.root / "adb.py")]
        self.run_it("record", self.root / "new recording", "--app", APP, fails="already holds a recording")

    def test_stop_ends_a_recording_early(self):
        timer = threading.Timer(4, lambda: (self.root / "new recording/stop").write_text(""))
        timer.start()
        began = time.time()
        self.played(60, draws=[[-60, 99]])
        self.assertLess(time.time() - began, 20)

    def test_a_game_that_hangs_for_good_is_not_smooth(self):
        facts, report = self.played(9, draws=[[-60, 4]])
        self.assertGreater(facts["still_at_end"], 3)
        self.assertIn("STOOD STILL 1 TIME(S)", report.splitlines()[0])

    def test_an_ad_is_not_measured_as_the_game(self):
        facts, report = self.played(11, draws=[[-60, 3], [7, 99]], front="ad")
        self.assertEqual(1, len(facts["away_after"]))
        self.assertIn("60.0 of 60", report)
        self.assertRegex(report, r"Left out: [345] s with another app or an ad in front")

    def test_the_notification_shade_is_not_a_freeze(self):
        _, report = self.played(10, draws=[[-60, 3], [6, 99]], front="shade")
        self.assertNotIn("STOOD STILL", report)
        self.assertIn("Left out", report)

    def test_a_game_that_closes_says_so_first(self):
        _, report = self.played(8, draws=[[-60, 3]], dies=3)
        self.assertIn("THE GAME CLOSED 1 TIME(S)", report.splitlines()[0])

    def test_frames_from_before_the_recording_do_not_count(self):
        _, report = self.played(7, draws=[[-15, -14.5], [2, 99]])
        self.assertNotIn("STOOD STILL", report)

    def test_a_hair_more_or_less_does_not_change_the_verdict(self):
        for name, refresh, target, usual, odd in (("30 on 60 Hz", 16666666, 30, 33.333, 50), ("60 on 120 Hz", 8333333, 60, 16.667, 25)):
            first = [self.run_it("report", self.recording(f"{target}{i}", ([usual] * 9 + [odd + e]) * 200, refresh=refresh), "--target", target).splitlines()[0] for i, e in enumerate((-.02, .02))]
            self.assertEqual(first[0], first[1], name)

    def test_60_on_a_90_hz_screen_is_smooth_and_not_called_90(self):
        text = self.run_it("report", self.recording("a", [11.11, 22.22] * 3000 + [11.11], refresh=11111111))
        self.assertIn("Phone check: SMOOTH", text)
        self.assertNotIn("runs at about", text)

    def test_one_long_hitch_is_not_smooth(self):
        self.assertIn("with hitches", self.run_it("report", self.recording("a", [16.67] * 3600 + [900])).splitlines()[0])

    def test_a_mark_pattern_without_a_group_works(self):
        folder = self.recording("a", [16.67] * 300, ["  1002.000000  1  2 I Unity   : [Fx] bomb"])
        self.assertIn("| [Fx] bomb | 1 |", self.run_it("report", folder, "--mark", r"\[Fx\] \w+"))

    def test_no_phone_says_what_to_do(self):
        fake = self.root / "adb.py"
        for answer, says in (("", "no phone connected"), ("X\\tunauthorized\\n", "accept the USB debugging question"), ("X\\tdevice\\nY\\tdevice\\n", "choose with --phone")):
            fake.write_text(f'print("List of devices attached\\n{answer}")', encoding="utf8")
            self.phone.ADB = [sys.executable, str(fake)]
            self.run_it("info", "--app", APP, fails=says)


if __name__ == "__main__":
    unittest.main()

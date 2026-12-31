"""Tests for Workflow~/workflow/scripts/areas.py: sorting work, learning, new areas. Run: python Tests~/test_areas.py"""
import json
import os
import pathlib
import re
import shutil
import subprocess
import sys
import tempfile
import unittest

KIT = pathlib.Path(__file__).resolve().parents[1] / "Workflow~"


class AreaTests(unittest.TestCase):
    def setUp(self):
        self.root = pathlib.Path(tempfile.mkdtemp()).resolve()
        self.workflow = self.root / ".claude/workflow"
        for part in ("scripts", "teams"):
            shutil.copytree(KIT / "workflow" / part, self.workflow / part, ignore=shutil.ignore_patterns("__pycache__"))
        shutil.copytree(KIT / "agents", self.root / ".claude/agents")

    def tearDown(self):
        shutil.rmtree(self.root, ignore_errors=True)

    def areas(self, *args, code=0, session="s1"):
        r = subprocess.run([sys.executable, str(self.workflow / "scripts/areas.py"), *map(str, args)], capture_output=True, text=True, encoding="utf-8", env={**os.environ, "CLAUDE_CODE_SESSION_ID": session}, timeout=30)
        self.assertEqual(code, r.returncode, r.stdout + r.stderr)
        return r.stdout + r.stderr

    def jobs(self, *rows):
        """(session, areas, places that fit none, corrections)"""
        text = "".join(json.dumps({"t": f"2026-01-{i + 1:02}T09:00:00Z", "type": "job", "session": s, "areas": a, "none": n, "corrections": c}) + "\n" for i, (s, a, n, c) in enumerate(rows))
        (self.workflow / "learn-log.jsonl").write_text(text, encoding="utf-8")

    def test_files_are_sorted_by_what_they_are_about(self):
        for file, area in {"Assets/Scripts/Board/GridCell.cs": "gameplay", "Assets/Scripts/Hint/HintSystem.cs": "gameplay", "Assets/Scripts/Ui/SaveManager.cs": "data", "Assets/Scripts/Manager/MailboxManager.cs": "data",
                           "Assets/Scripts/Ui/RewardPopup.cs": "ui", "Assets/Editor/ChestRewardUiBuilder.cs": "ui", "Assets/Scripts/_uiscreen/ProfileNameField.cs": "ui", "Assets/Scripts/Shop/ShopFx.cs": "motion", "Assets/Scripts/WeeklyRank/WeeklyRankRule.cs": "events", "Assets/Scripts/WeeklyRank/WeeklyRankScreen.cs": "ui", "Assets/Scripts/DailyChallenge/DailyState.cs": "events",
                           "Assets/Scripts/DailyChallenge/DailyChallengeAnalytics.cs": "data", "Previews/Win/page.js": "ui",
                           "Assets/Editor/PerfLabBuild.cs": "performance", "ProjectSettings/QualitySettings.asset": "performance", str(self.root / "Assets/Scripts/Orders/OrderList.cs"): "gameplay"}.items():
            with self.subTest(file):
                self.assertRegex(self.areas("of", file), rf": {area} → read \.claude/workflow/teams/\w+/{area}/README.md")
        self.assertIn("fits no area", self.areas("of", "Assets/Scripts/Sound/Mixer.cs"))
        self.assertIn("gameplay/README.md and parts/tutorial.md", self.areas("of", "Assets/Scripts/Tutorial/HandTutorial.cs"))
        self.assertIn("events/README.md and parts/ranking.md", self.areas("of", "Assets/Scripts/WeeklyRank/WeeklyRankRule.cs"))
        for file in ("Docs/notes.md", ".claude/settings.json", "Assets/A/x.cs.meta"):
            self.assertIn("not the game's work", self.areas("of", file))

    def test_every_agent_has_its_folder_and_every_folder_its_agent(self):
        shipped = json.loads((KIT / "workflow/teams/areas.json").read_text(encoding="utf-8"))
        agents = {p.stem for p in (KIT / "agents").glob("team-*.md")}
        self.assertEqual({f"team-{a}{level}" for names in shipped["teams"].values() for a in names for level in (("-sr", "-jr") if a != "outside-reviewer" else ("",))}, agents)
        for team, names in shipped["teams"].items():
            self.assertTrue((KIT / "workflow/teams" / team / "README.md").exists())
            for name in names:
                folder = KIT / "workflow/teams" / team / name
                for level, model, tools in (("-sr", "opus", True), ("-jr", "sonnet", False)) if name != "outside-reviewer" else (("", "opus", False),):
                    text = (KIT / f"agents/team-{name}{level}.md").read_text(encoding="utf-8")
                    if level == "-jr":  # its card is all it reads
                        self.assertNotRegex(text, r"\.claude/workflow/(teams|README|project)")
                    else:
                        self.assertIn(f".claude/workflow/teams/{team}/{name}/", text)
                    self.assertIn(f"\nmodel: {model}\n", text)
                    self.assertEqual(tools, bool(re.search(r"(?m)^tools: .*\bAgent\b", text)), "only a Senior starts others")
                if name != "outside-reviewer":
                    self.assertTrue((folder / "senior.md").exists())
                for part in shipped["parts"].get(name, {}):
                    self.assertTrue((folder / f"parts/{part}.md").exists(), part)
                self.assertTrue((folder / "README.md").exists())
                self.assertGreater(len(list(folder.glob("*.md"))), 1, f"{name} has no rules")
                self.assertFalse((folder / "learned.md").exists() or (folder / "examples.md").exists(), "what a game learned must not ship")
                self.assertIn(name, (KIT / "workflow/teams/README.md").read_text(encoding="utf-8"))

    def test_a_new_rule_is_written_once_and_the_second_time_asks_for_a_check(self):
        out = self.areas("learn", "gameplay", "Freeze the timer while the board refills", "--why", "players lost seconds they could not use", "--from", "bug")
        self.assertIn("Tell the person this line", out)
        file = self.workflow / "teams/game/gameplay/learned.md"
        self.assertRegex(file.read_text(encoding="utf-8"), r"(?m)^- \*\*Freeze the timer while the board refills\.\*\* players lost seconds they could not use\. \(\d{4}-\d\d-\d\d, bug\)$")
        again = self.areas("learn", "gameplay", "The timer must freeze when the board is refilling", "--why", "again", code=1)
        self.assertIn("IT IS A RULE ALREADY, in learned.md", again)
        self.assertIn("areas.py check gameplay", again)
        self.assertEqual(1, file.read_text(encoding="utf-8").count("- **"))
        self.assertIn("already, in rewards.md", self.areas("learn", "data", "Save a reward the moment it is given", "--why", "x", code=1).lower(), "the shipped rules count too")
        self.areas("learn", "gameplay", "The timer must freeze when the board is refilling", "--why", "it is another timer", "--anyway")
        self.areas("check", "gameplay", "a running timer during a refill", "run board.timer.test")
        self.assertIn("- CHECK a running timer during a refill: `run board.timer.test`", file.read_text(encoding="utf-8"))
        self.areas("good", "gameplay", "The refill order of level 12, in Refill.cs")
        self.assertTrue((file.parent / "examples.md").exists())

    def test_a_different_rule_is_not_taken_for_a_known_one(self):
        for rule in ("Orders never ask for an item that is not on the board yet", "The last move counts double in a side mode", "A frozen tile thaws after three moves beside it"):
            self.areas("learn", "gameplay", rule, "--why", "asked")
        self.assertIn("3 learned here", self.areas("list"))

    def test_a_new_area_is_found_from_the_work_and_made_after_a_yes(self):
        self.jobs(("a", {"ui": 2}, ["Sound"], {}), ("b", {}, ["Sound"], {}))
        self.assertIn("nothing to change", self.areas("suggest"), "two jobs are not enough")
        self.jobs(("a", {"ui": 2}, ["Sound"], {}), ("b", {}, ["Sound"], {}), ("c", {}, ["Sound", "Net"], {}))
        out = self.areas("suggest")
        self.assertIn("3 jobs worked in Sound, which fits no area", out)
        self.assertIn("Ask the person", out)
        self.assertNotIn("Net", out)
        self.assertFalse((self.root / ".claude/agents/team-sound-sr.md").exists(), "nothing is made by itself")

        self.areas("new", "sound", "--team", "design", "--what", "Music, sounds, volume", "--files", "Sound/,(?i)audio")
        for level, model in (("sr", "opus"), ("jr", "sonnet")):
            agent = (self.root / f".claude/agents/team-sound-{level}.md").read_text(encoding="utf-8")
            self.assertRegex(agent, rf"(?s)^---\nname: team-sound-{level}\ndescription: .*Music, sounds, volume\..*\nmodel: {model}\nmaxTurns: \d+\n")
            self.assertNotRegex(agent, r"\b(NAME|TEAM|WHAT)\b")
        for page in ("README.md", "senior.md"):
            self.assertNotRegex((self.workflow / "teams/design/sound" / page).read_text(encoding="utf-8"), r"\b(NAME|TEAM|WHAT)\b")
        self.assertIn(": sound →", self.areas("of", "Assets/Scripts/Sound/Mixer.cs"))
        self.assertIn("nothing to change", self.areas("suggest"))
        self.assertIn("sound: Music, sounds, volume", self.areas("list"))
        self.areas("learn", "sound", "Two hits in one frame play one sound", "--why", "it was too loud")
        self.assertIn("there already", self.areas("new", "sound", "--team", "design", "--what", "x", "--files", "y", code=1))
        self.assertIn("no team art", self.areas("new", "voice", "--team", "art", "--what", "x", "--files", "y", code=1))
        self.assertIn("is wrong", self.areas("new", "voice", "--team", "design", "--what", "x", "--files", "(", code=1))

    def test_folders_that_belong_together_are_proposed_as_one(self):
        self.jobs(("a", {}, ["Rocket", "RocketFuel", "Weather"], {}), ("b", {}, ["Rocket", "RocketFuel"], {}), ("c", {}, ["Rocket"], {}), ("d", {}, ["Weather"], {}), ("e", {}, ["Weather"], {}))
        out = self.areas("suggest")
        self.assertIn('3 jobs worked in Rocket, RocketFuel, which fit no area, mostly in the same jobs, so it is one subject', out)
        self.assertIn('--files "Rocket/,RocketFuel/"', out)
        self.assertIn("3 jobs worked in Weather, which fits", out)
        self.assertEqual(2, out.count("no area"))

    def test_general_folders_are_no_subject(self):
        out = subprocess.run([sys.executable, "-c", "import sys; sys.path.insert(0, sys.argv[1]); import areas; print([areas.where(f) for f in sys.argv[2:]])", str(self.workflow / "scripts"), "Assets/Scripts/Manager/X.cs", "Assets/_Game/Scripts/Data/Y.cs",
                              "Assets/Tests/EditMode/Z.cs", "Assets/Scripts/Sound/S.cs", "Assets/Z.cs"], capture_output=True, text=True).stdout
        self.assertEqual("[None, None, None, 'Sound', None]", out.strip())

    def test_what_only_this_game_has_is_a_part_of_its_area(self):
        for i in range(3):
            self.jobs(*[(s, {"gameplay": 1}, [], {}) for s in "abc"])
        rows = [json.loads(x) for x in (self.workflow / "learn-log.jsonl").read_text(encoding="utf-8").splitlines()]
        (self.workflow / "learn-log.jsonl").write_text("".join(json.dumps({**r, "loose": ["gameplay/MergeBoard"]}) + "\n" for r in rows), encoding="utf-8")
        self.assertIn('areas.py part gameplay merge-board', self.areas("suggest"))
        self.areas("part", "gameplay", "board", "--what", "the merge board", "--files", "Board/")
        self.assertIn("nothing to change", self.areas("suggest"))
        self.assertIn("gameplay/README.md and parts/board.md", self.areas("of", "Assets/Scripts/MergeBoard/Cell.cs"))
        self.areas("learn", "gameplay/board", "Two equal items merge only when both are free", "--why", "fast taps merged three")
        self.assertIn("**Two equal items merge only when both are free.** fast taps merged three.", (self.workflow / "teams/game/gameplay/parts/board.md").read_text(encoding="utf-8"))
        self.assertIn("IT IS A RULE ALREADY, in board.md", self.areas("learn", "gameplay", "Equal items merge when both are free only", "--why", "x", code=1))
        self.areas("learn", "gameplay/tutorial", "Step four waits for the second order", "--why", "it came too early")
        self.assertIn("[tutorial] it came too early", (self.workflow / "teams/game/gameplay/learned.md").read_text(encoding="utf-8"))
        self.assertIn("tutorial, levels, board (this game)", self.areas("list").replace("board (this game), tutorial, levels", "tutorial, levels, board (this game)"))
        self.assertIn("has no part rocket", self.areas("learn", "gameplay/rocket", "Never do this one again", "--why", "x", code=1))
        self.assertIn("a part board already", self.areas("part", "gameplay", "board", "--what", "x", "--files", "y", code=1))

    def test_a_folder_can_be_given_to_a_known_area(self):
        (self.root / "Assets/Scripts/Sound/Fx").mkdir(parents=True)
        self.areas("folder", "Assets/Scripts/Sound", "motion")
        self.assertIn(": motion →", self.areas("of", "Assets/Scripts/Sound/Fx/Save.cs"), "said by hand wins over the names")
        self.jobs(*[(s, {}, ["Sound"], {}) for s in "abcd"])
        self.assertIn("nothing to change", self.areas("suggest"))
        self.assertIn("no area rocket", self.areas("folder", "Assets/Scripts/Sound", "rocket", code=1))

    def test_areas_that_are_not_used_or_too_full_are_named(self):
        self.areas("new", "sound", "--team", "design", "--what", "Sounds", "--files", "Sound/")
        self.jobs(*[(f"s{i}", {"ui": 1}, [], {"ui": 4 if i < 7 else 1}) for i in range(12)])
        (self.workflow / "teams/design/ui/learned.md").write_text("\n".join(f"- **Rule {i}.** x" for i in range(41)), encoding="utf-8")
        out = self.areas("list")
        self.assertIn("sound had no work in the last 10 jobs", out)
        self.assertIn("ui learned 41 rules", out)
        self.assertIn("12 jobs, 2.8 corrections each (the last 5: 1.0, before: 4.0)", out)

    def test_updates_never_touch_what_a_game_learned(self):
        """Everything it writes has a name the package does not ship."""
        shipped = {p.relative_to(KIT).as_posix() for p in KIT.rglob("*") if p.is_file()}
        before = {p.relative_to(self.root / ".claude").as_posix(): p.read_bytes() for p in (self.root / ".claude").rglob("*") if p.is_file()}
        self.areas("learn", "data", "Two wallets are never merged without asking", "--why", "x")
        self.areas("good", "data", "The claim flow of the mail")
        self.areas("nothing", "only a try")
        self.areas("new", "sound", "--team", "design", "--what", "Sounds", "--files", "Sound/")
        for p in (self.root / ".claude").rglob("*"):
            name = p.relative_to(self.root / ".claude").as_posix()
            if p.is_file() and "__pycache__" not in name and before.get(name) != p.read_bytes():
                self.assertNotIn(name, shipped)


if __name__ == "__main__":
    unittest.main()

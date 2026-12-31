"""The index of the agent workflow must name everything there is, and only that. Run: python Tests~/test_index.py"""
import pathlib
import re
import subprocess
import sys
import unittest

KIT = pathlib.Path(__file__).resolve().parents[1] / "Workflow~"
INDEX = (KIT / "workflow/README.md").read_text(encoding="utf-8")


class IndexTests(unittest.TestCase):
    def test_every_moment_of_the_library(self):
        out = subprocess.run([sys.executable, str(KIT / "library/lib.py"), "index"], capture_output=True, text=True, encoding="utf-8").stdout
        for moment in re.search(r"about: (.*)", out)[1].split(", "):
            self.assertRegex(INDEX, rf"\b{moment}\b")

    def test_every_command_and_script(self):
        for skill in (KIT / "skills").iterdir():
            self.assertIn(f"/{skill.name}", INDEX)
        for script in (KIT / "workflow/scripts").glob("*.py"):
            self.assertIn(f"W/scripts/{script.name}", INDEX)

    def test_every_page_it_names_exists(self):
        own = {"project.md", "game-rules.md", "lessons/lead.md"}
        for path in re.findall(r"`W/([\w./-]+\.(?:md|py))", INDEX):
            if path not in own:
                self.assertTrue((KIT / "workflow" / path).exists(), path)

    def test_every_agent_and_leading_command_reads_it(self):
        for page in [*(KIT / "agents").glob("*.md"), KIT / "skills/ui-setup/SKILL.md", KIT / "skills/new-feature/SKILL.md"]:
            if page.stem != "team-outside-reviewer" and not page.stem.endswith("-jr"):  # the first must not learn how the work is usually made, a Junior reads only its card
                self.assertIn(".claude/workflow/README.md", page.read_text(encoding="utf-8"), page.name)

    def test_it_stays_short(self):
        self.assertLess(len(INDEX), 7500, "every session and every agent reads it whole: move detail to the page it names")


if __name__ == "__main__":
    unittest.main()

"""Tests for the marks on a page: format, server, Send and answers. Run: python Tests~/test_marks.py"""
import json
import os
import pathlib
import shutil
import subprocess
import sys
import tempfile
import time
import unittest
import urllib.error
import urllib.request

TOOL = pathlib.Path(__file__).resolve().parents[1] / "Workflow~/workflow/scripts/marks.py"
OLD = {"next": 9, "items": [{"id": 4, "number": 1, "text": "no shine needed in title", "box": [350, 252, 438, 121], "parts": ["Title_Plaque"], "inList": False, "scroll": 0, "answer": "Removed.", "done": True},
                            {"id": 8, "number": 2, "text": "here too", "box": [1, 2, 3, 4], "parts": []}], "settings": {"open": 1}}


class MarksTests(unittest.TestCase):
    def setUp(self):
        self.root = pathlib.Path(tempfile.mkdtemp())
        self.folder = self.root / "Docs/Shop one"
        self.folder.mkdir(parents=True)
        self.page = self.folder / "Shop.html"
        self.page.write_text("<html><body><h1>Shop</h1></body></html>", encoding="utf-8")
        self.env = {**os.environ, "MARKS_ROOT": str(self.root), "PYTHONDONTWRITEBYTECODE": "1"}

    def tearDown(self):
        self.tool("stop", self.page, ok=None)
        for _ in range(20):
            shutil.rmtree(self.root, ignore_errors=True)
            if not self.root.exists():
                break
            time.sleep(.1)

    def tool(self, *args, ok=True):
        r = subprocess.run([sys.executable, str(TOOL), *map(str, args)], capture_output=True, text=True, encoding="utf-8", timeout=40, env=self.env)
        if ok is not None:
            self.assertEqual(ok, r.returncode == 0, r.stdout + r.stderr)
        return r.stdout + r.stderr

    def web(self, address, path, data=None, origin=None, host=None):
        headers = {"Content-Type": "application/json", "Origin": origin or address, **({"Host": host} if host else {})}
        request = urllib.request.Request(address + path, None if data is None else json.dumps(data).encode(), headers)
        try:
            with urllib.request.urlopen(request, timeout=5) as r:
                return r.status, r.read().decode()
        except urllib.error.HTTPError as e:
            return e.code, ""

    def marks(self):
        return json.loads((self.folder / "comments.json").read_text(encoding="utf-8"))

    def test_mark_send_answer_and_the_old_ones_stay(self):
        (self.folder / "comments.json").write_text(json.dumps(OLD), encoding="utf-8")
        address = self.tool("show", self.page).splitlines()[0]
        self.assertIn('<script src="/marks.js"></script></body>', self.web(address, "/")[1])
        code, body = self.web(address, "/comments", {"item": {"text": "too low", "box": [1, 2, 3, 4], "parts": ["Btn"], "answer": "never", "done": True}})
        self.assertEqual((200, 9), (code, json.loads(body)["id"]))
        data = self.marks()
        self.assertEqual([(4, 1), (8, 2), (9, 3)], [(i["id"], i["number"]) for i in data["items"]])
        self.assertEqual((1, 10, {"open": 1}), (data["format"], data["next"], data["settings"]), "what an older page kept is not lost")
        self.assertNotIn("answer", data["items"][2], "only the agent answers")

        waiting = subprocess.Popen([sys.executable, str(TOOL), "wait", str(self.page)], stdout=subprocess.PIPE, text=True, encoding="utf-8", env=self.env)
        for _ in range(80):
            if json.loads(self.web(address, "/comments")[1])["listening"]:
                break
            time.sleep(.1)
        self.assertTrue(json.loads(self.web(address, "/send", {"answer": "SHOP round 1\nA: 4/5"})[1])["listening"])
        text = waiting.communicate(timeout=15)[0]
        self.assertEqual(0, waiting.returncode)
        for part in ("SENT at", "A: 4/5", "id 9, no. 3: too low", "on: Btn", "open marks: 2"):
            self.assertIn(part, text)
        self.assertNotIn("no shine", text, "done ones are not read again")
        self.assertEqual(address, self.tool("show", self.page).splitlines()[0], "the server is still there, at the same place")

        self.tool("answer", self.page, 9, "Moved down 6 px.")
        self.assertEqual(("Moved down 6 px.", True), tuple(self.marks()["items"][2][k] for k in ("answer", "done")))
        self.web(address, "/comments", {"item": {"id": 9, "text": "still too low", "box": [1, 2, 3, 4]}})
        self.assertFalse(self.marks()["items"][2]["done"], "more words under a finished one open it again")
        self.web(address, "/comments", {"remove": 4})
        self.web(address, "/comments", {"remove": 8})
        self.assertEqual(["no shine needed in title"], [i["text"] for i in self.marks()["old"]])
        self.assertEqual([(9, 1)], [(i["id"], i["number"]) for i in self.marks()["items"]])

    def test_a_server_that_was_ended_comes_back_at_the_same_address(self):
        address = self.tool("show", self.page).splitlines()[0]
        self.assertIn("stopped", self.tool("stop", self.page))
        self.assertEqual(address, self.tool("show", self.page).splitlines()[0])

    def test_sent_while_nobody_listens_is_kept(self):
        address = self.tool("show", self.page).splitlines()[0]
        self.web(address, "/comments", {"item": {"text": "one", "box": [1, 2, 3, 4]}})
        self.assertFalse(json.loads(self.web(address, "/send", {})[1])["listening"])
        self.assertIn("one", self.tool("wait", self.page, 1))

    def test_only_this_page_and_this_computer(self):
        address = self.tool("show", self.page).splitlines()[0]
        self.assertEqual(404, self.web(address, "/../comments.json")[0])
        self.assertEqual(403, self.web(address, "/comments", {"remove": 1}, origin="http://evil.example")[0])
        self.assertEqual(403, self.web(address, "/comments", host="evil.example")[0])
        self.assertEqual(400, self.web(address, "/comments", {"item": 3})[0])

    def test_unity_uses_the_same_file_and_commands(self):
        file = self.root / ".claude/workflow/marks/unity.json"
        file.parent.mkdir(parents=True)
        file.write_text(json.dumps({"format": 1, "next": 3, "items": [{"id": 1, "number": 1, "text": "not centred", "box": [1, 2, 3, 4], "parts": ["Number"], "picture": 5}, {"id": 2, "number": 1, "text": "b", "box": [1, 2, 3, 4], "parts": [], "picture": 6}]}), encoding="utf-8")
        (self.folder / "comments.json").write_text(json.dumps(OLD), encoding="utf-8")
        text = self.tool("list")
        for part in ("unity.json: 2", "Docs/Shop one/comments.json: 1", "picture 5"):
            self.assertIn(part, text)
        self.tool("answer", "unity", 1, "Which one?", "--open")
        kept = json.loads(file.read_text(encoding="utf-8"))["items"]
        self.assertEqual(("Which one?", False, [1, 1]), (kept[0]["answer"], kept[0]["done"], [i["number"] for i in kept]))
        self.assertIn("no mark with id 7", self.tool("answer", "unity", 7, "x", ok=False))


if __name__ == "__main__":
    unittest.main()

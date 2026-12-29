"""Tests for psd.py and measure.py (ui-setup) and scene_diff.py. Run: python Tests~/test_ui_tools.py   (needs numpy, pillow, git; opencv for match)"""
import importlib.util
import pathlib
import shutil
import struct
import subprocess
import sys
import tempfile
import unittest

import numpy as np
from PIL import Image

KIT = pathlib.Path(__file__).resolve().parents[1] / "Workflow~"
SCRIPTS = KIT / "skills/ui-setup/scripts"
sys.dont_write_bytecode = True


def run(script, *args, code=0, cwd=None):
    r = subprocess.run([sys.executable, str(script), *map(str, args)], capture_output=True, text=True, encoding="utf-8", cwd=cwd)
    assert r.returncode == code, r.stdout + r.stderr
    return r.stdout + r.stderr


def tagged(key, content):
    return b"8BIM" + key + struct.pack(">I", len(content)) + content


def layer(name, box=(0, 0, 0, 0), hidden=False, opacity=255, *more):
    """One layer record as Photoshop writes it. box = x, y, w, h."""
    x, y, w, h = box
    short = name.encode("latin-1", "replace")[:20]
    pascal = bytes([len(short)]) + short
    pascal += b"\0" * (-len(pascal) % 4)
    extra = struct.pack(">II", 0, 0) + pascal + tagged(b"luni", struct.pack(">I", len(name)) + name.encode("utf-16-be")) + b"".join(more)
    return struct.pack(">4iH", y, x, y + h, x + w, 0) + b"8BIMnorm" + bytes([opacity, 0, 2 if hidden else 0, 0]) + struct.pack(">I", len(extra)) + extra


def psd(*records, version=1):
    body = struct.pack(">h", len(records)) + b"".join(records)
    info = struct.pack(">I", len(body)) + body
    return b"8BPS" + struct.pack(">H", version) + b"\0" * 6 + struct.pack(">HIIHH", 3, 100, 100, 8, 3) + struct.pack(">II", 0, 0) + struct.pack(">I", len(info)) + info


GROUP, END = tagged(b"lsct", struct.pack(">I", 1)), tagged(b"lsct", struct.pack(">I", 3))


class PsdTests(unittest.TestCase):
    def setUp(self):
        self.folder = pathlib.Path(tempfile.mkdtemp())

    def tearDown(self):
        shutil.rmtree(self.folder)

    def read(self, data, *args):
        (self.folder / "a.psd").write_bytes(data)
        return [x.rstrip() for x in run(SCRIPTS / "psd.py", self.folder / "a.psd", *args).splitlines()[1:]]

    def test_layers_groups_and_hidden_states(self):
        out = self.read(psd(layer("Back", (0, 0, 90, 80)), layer("</Layer group>", (0, 0, 0, 0), False, 255, END), layer("Knopf Ä", (-3, 5, 20, 10), False, 128),
                            layer("Locked", (0, 0, 0, 0), True, 255, GROUP), layer("Top", (1, 2, 3, 4))))
        self.assertEqual(["  Back  x 0 y 0 w 90 h 80", "  (off) [Locked", "    (off) Knopf Ä  x -3 y 5 w 20 h 10 opacity 50%", "  (off) ]", "  Top  x 1 y 2 w 3 h 4"], out)

    def test_text_size_is_as_drawn_and_only_effects_that_are_on_are_named(self):
        text = b"\0\1" + struct.pack(">6d", .5, 0, 0, .5, 0, 0) + b"/FontSize 60.0 /FillColor << /Type 1 /Values [ 1.0 1.0 .5 0.0 ] >>"
        effects = b"masterFXSwitchbool\1" + b"DrShObjc\0\0enabbool\1" + b"FrFXObjc\0\0enabbool\0"
        out = self.read(psd(layer("Title", (1, 1, 9, 9), False, 255, tagged(b"TySh", text), tagged(b"lfx2", effects))))
        self.assertEqual(["  Title  x 1 y 1 w 9 h 9  TEXT size 30.0 colour 255,128,0 FX drop-shadow"], out)
        self.assertEqual([], self.read(psd(layer("Title")), "--find", "coin"))

    def test_files_it_can_not_read_say_so(self):
        self.assertIn("PSB", self.read(psd(version=2))[0])
        self.assertIn("not a PSD", self.read(b"GIF89a")[0])
        self.assertIn("damaged", self.read(psd(layer("A", (0, 0, 5, 5)))[:60])[0])


class MeasureTests(unittest.TestCase):
    def setUp(self):
        self.folder = pathlib.Path(tempfile.mkdtemp())
        rng = np.random.default_rng(3)
        self.icon = rng.integers(0, 255, (20, 24, 3), np.uint8)

    def tearDown(self):
        shutil.rmtree(self.folder)

    def screen(self, name, x, y):
        a = np.full((120, 160, 3), 200, np.uint8)
        a[y:y + 20, x:x + 24] = self.icon
        Image.fromarray(a).save(self.folder / name)
        return self.folder / name

    def test_same_names_the_shift(self):
        design = self.screen("d.png", 50, 40)
        self.assertIn("icon: differs 0.00 of 255, in place", run(SCRIPTS / "measure.py", "same", design, self.screen("a.png", 50, 40), "icon:45,35,80,65"))
        self.assertIn("sits 2 right, 3 up (there 0.00)", run(SCRIPTS / "measure.py", "same", design, self.screen("b.png", 52, 37), "icon:45,35,80,65"))

    def test_same_works_at_the_edge_and_refuses_other_sizes(self):
        design = self.screen("d.png", 0, 0)
        self.assertIn("in place", run(SCRIPTS / "measure.py", "same", design, design, "icon:0,0,24,20"))
        Image.new("RGB", (10, 10)).save(self.folder / "small.png")
        self.assertIn("different sizes", run(SCRIPTS / "measure.py", "same", design, self.folder / "small.png", "0,0,5,5", code=1))

    @unittest.skipUnless(importlib.util.find_spec("cv2"), "needs opencv-python")
    def test_match_takes_a_folder(self):
        sprites = self.folder / "Sprites/deep"
        sprites.mkdir(parents=True)
        Image.fromarray(self.icon).convert("RGBA").save(sprites / "icon.png")
        Image.new("RGBA", (9, 9), (0, 0, 0, 40)).save(sprites / "glow.png")
        out = run(SCRIPTS / "measure.py", "match", self.screen("d.png", 50, 40), self.folder / "Sprites")
        self.assertRegex(out, r"icon\.png +rms +0\.\d +scale 1\.000 +x 50\.\.74 +y 40\.\.60")
        self.assertRegex(out, r"glow\.png: .*see-through")


SCENE = """%YAML 1.1
--- !u!1 &10
GameObject:
  m_Name: Shop
--- !u!224 &11
RectTransform:
  m_GameObject: {fileID: 10}
  m_AnchoredPosition: {x: 0, y: 5}
--- !u!1 &20
GameObject:
  m_Name: Old Button
--- !u!114 &21
MonoBehaviour:
  m_GameObject: {fileID: 20}
  m_Text: Buy
--- !u!224 &30 stripped
RectTransform:
  m_PrefabInstance: {fileID: 1}
"""


class SceneDiffTests(unittest.TestCase):
    def setUp(self):
        self.root = pathlib.Path(tempfile.mkdtemp())
        (self.root / ".claude/workflow/scripts").mkdir(parents=True)
        self.script = shutil.copy(KIT / "workflow/scripts/scene_diff.py", self.root / ".claude/workflow/scripts")
        self.scene = self.root / "Assets/My Scenes/Home.unity"
        self.scene.parent.mkdir(parents=True)
        self.scene.write_text(SCENE, encoding="utf-8", newline="\n")
        shutil.copy(self.scene, self.scene.with_name("HomeBackup.unity"))
        for args in (["init", "-q"], ["add", "Assets"], ["-c", "user.name=t", "-c", "user.email=t@t", "commit", "-qm", "x"]):
            subprocess.run(["git", *args], cwd=self.root, check=True, capture_output=True)

    def tearDown(self):
        shutil.rmtree(self.root, onexc=lambda f, p, e: (pathlib.Path(p).chmod(0o700), f(p))) if sys.version_info >= (3, 12) else shutil.rmtree(self.root, ignore_errors=True)

    def test_nothing_changed(self):
        self.scene.write_text(SCENE, encoding="utf-8", newline="\r\n")
        out = run(self.script, "Home")
        self.assertIn("LOST 0: nothing", out)
        self.assertIn("CHANGED 0", out)

    def test_lost_new_and_changed(self):
        text = SCENE.replace("y: 5", "y: 9").replace("&20", "&40").replace("&21", "&41").replace("fileID: 20", "fileID: 40").replace("Old Button", "New Button").replace("--- !u!224 &30 stripped", "--- !u!224 &31 stripped")
        self.scene.write_text(text, encoding="utf-8", newline="\n")
        out = run(self.script, "Assets/My Scenes/Home.unity", code=1)
        self.assertIn("LOST 2\n  Old Button: GameObject, MonoBehaviour", out)
        self.assertIn("NEW 2\n  New Button: GameObject, MonoBehaviour", out)
        self.assertIn("Shop | RectTransform: m_AnchoredPosition: {x: 0, y: 5} => m_AnchoredPosition: {x: 0, y: 9}", out)

    def test_an_unclear_name_lists_the_choices(self):
        self.assertIn("which one?", run(self.script, "ome", code=1))
        self.assertIn("no such scene", run(self.script, "Shop", code=1))


if __name__ == "__main__":
    unittest.main()

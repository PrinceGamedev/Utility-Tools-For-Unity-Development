"""Tests for C# logic on a preview page (csharp.cs, csharp.js, logic.js). Run: python Tests~/test_logic.py
Needs a Unity on this computer (for its C# compiler), pillow and a browser."""
import json
import os
import pathlib
import re
import shutil
import subprocess
import sys
import tempfile
import unittest
from concurrent.futures import ThreadPoolExecutor

PACKAGE = pathlib.Path(__file__).resolve().parents[1]
TOOLS = PACKAGE / "Workflow~/workflow/preview"
SHOP = """using System; using UtilityTools.Motion;
public interface IWallet { int Coins { get; } bool Pay(int price); }
public sealed class ShopLogic {
    private readonly IScreen m_View; private readonly IWallet m_Wallet; private readonly Action m_Close; private const int Price = 900;
    public ShopLogic(IScreen view, IWallet wallet, Action close) { m_View = view; m_Wallet = wallet; m_Close = close; m_View.Clicked += Tapped; }
    public void Open() {
        m_View.SetText("price", $"{Price:N0}");
        m_View.SetNumber("coins", m_Wallet.Coins, Math.Max(0, m_Wallet.Coins - Price));
        m_View.Show(m_Wallet.Coins >= Price ? "enough" : "poor", "open");
    }
    private void Tapped(string button) {
        if (button == "x") { m_View.Clicked -= Tapped; m_Close(); }
        if (button == "buy" && m_Wallet.Pay(Price)) m_View.Play("pay", Open);
    }
}"""
PAGE = """Preview.start({ title: "t", code: "T", size: [400, 800], states: [{ id: "enough" }, { id: "poor" }], moments: [{ id: "open" }, { id: "pay" }],
  logic: [{ name: "Rich", run(view, L, say) { const w = { Coins: 1000, Pay(p) { say("pays " + p); this.Coins -= p; return true; } }; new L.ShopLogic(view, w, () => say("closed")).Open(); } }],
  build(s, { state, moment }) {
    const buy = s.box("buy", { x: 200, y: 500, w: 200, h: 100 }); s.button(buy, "x"); s.text("price", "1", { in: buy, x: 100, y: 50, size: 30, w: 180 });
    s.button(s.box("x", { x: 340, y: 100, w: 100, h: 100 }), "x"); const c = s.text("coins", "0", { x: 200, y: 200, size: 40, w: 200, count: 0 });
    if (moment === "pay") s.move(c, { count: [0, 5] }, 0, .5); } });"""


class LogicTests(unittest.TestCase):
    def setUp(self):
        self.root = pathlib.Path(tempfile.mkdtemp())
        (self.root / "ProjectSettings").mkdir()
        self.page = self.root / "Previews/Shop"
        self.page.mkdir(parents=True)
        (self.root / "Assets").mkdir()

    def tearDown(self):
        shutil.rmtree(self.root, ignore_errors=True)

    def tool(self, name, *args, ok=True):
        r = subprocess.run([sys.executable, "-B", str(TOOLS / name), *map(str, args)], capture_output=True, text=True, encoding="utf8", timeout=80, env={**os.environ, "PYTHONIOENCODING": "utf8"})
        self.assertEqual(ok, r.returncode == 0, r.stdout + r.stderr)
        return r.stdout + r.stderr

    def build(self, logic, page):
        (self.root / "Assets/Logic.cs").write_text(logic, encoding="utf-8-sig")
        (self.page / "art.json").write_text('{"@logic": ["Assets/Logic.cs"]}', encoding="utf8")
        (self.page / "page.js").write_text(page, encoding="utf8")
        self.tool("build.py", self.page)
        return self.page / "preview.html"

    def test_a_page_answers_as_unity_does(self):
        code = (PACKAGE / "Tests/Editor/Logic/LogicSample.cs").read_text(encoding="utf-8-sig")
        page = self.build(code, 'Preview.start({ title: "t", logic: [{ name: "All", run(view, L, say) { for (const l of L.LogicSample.Run()) say(JSON.stringify(l)); } }], build() {} });')
        made = [json.loads(l) for l in re.findall(r'"(?:[^"\\]|\\.)*"', self.tool("film.py", "play", page).splitlines()[0].split(": ", 1)[1])]
        wanted = (PACKAGE / "Tests~/logic/expected.txt").read_text(encoding="utf8").rstrip("\n").split("\n")
        self.assertEqual(wanted, [l.replace("\\", "\\\\").replace("\n", "\\n") for l in made])

    def test_the_same_screen_file_plays_on_the_page(self):
        text = self.tool("film.py", "play", self.build(SHOP, PAGE))
        self.assertIn('Rich: price = "900"; coins = 1000 to 100; shows enough/open; [on the screen: price 900, coins 1,000]\n', text)
        self.assertIn('tap buy:; pays 900; plays pay; price = "900"; coins = 100 to 0; shows poor/open; [on the screen: price 900, coins 100]', text)
        self.assertIn("tap x:; closed", text)
        self.assertIn("closed; tap buy:; nothing happens", text, "after -= it hears nothing more")
        self.assertIn("WRONG: 0", text)

    def test_what_is_wrong_in_a_screen_is_found_without_a_person(self):
        def one(case):
            old, new, says = case
            test = LogicTests()
            test.setUp()
            try:
                test.assertIn(says, test.tool("film.py", "play", test.build(SHOP.replace(old, new), PAGE), ok=False))
            finally:
                test.tearDown()
        with ThreadPoolExecutor(3) as pool:
            list(pool.map(one, (('"poor"', '"broke"', 'the page has no state "broke". It has: enough, poor'), ('SetText("price"', 'SetText("prize"', 'sets "prize", and no state'), ("m_Close();", "m_Close(); int z = 0; z = 1 / z;", "divide by zero"))))

    def test_what_can_not_be_the_same_is_refused_with_its_place(self):
        body = "using System; using System.Collections.Generic; using System.Linq;\npublic class A {\n  public float F; public int I; public List<int> L = new List<int>();\n  public void Go() {\n    %s\n  }\n}"
        cases = (("I = (int)(I * 1.15f);", "one more or less on a phone"), ("I += (int)F; I *= 2; I = I * 2; I *= (int)1.5f; float g = F; I = (int)(g * 2);", "one more or less on a phone"), ("var t = DateTime.Now;", "System.DateTime.Now can't be used on a page. Give the logic the time"),
                 ("var r = new Random();", "Func<int, int> that draws a number"), ("L.Sort();", "Use OrderBy"), ("UnityEngine.Debug.Log(1);", "Logic for a page knows nothing of Unity"), ("var d = new Dictionary<(int, int), int>();", "can't be a key"), ("decimal d = 1m; d += 1;", "can't be"),
                 ("byte b = (byte)I;", "(byte) can't be used"), ("I = \"x\";", "Cannot implicitly convert"), ("Console.WriteLine(1);", "System.Console.WriteLine can't be used on a page"), ("string s = $\"{F:E3}\";", 'the format "E3"'), ("goto end; end: I = 1;", "can't be used on a page"))

        def one(case):
            file = self.root / f"c{cases.index(case)}.cs"
            file.write_text(body % case[0], encoding="utf8")
            text = self.tool("csharp.py", file, ok=False)
            self.assertIn(case[1], text)
            self.assertIn(f"{file.name}:5: ", text)
        self.tool("csharp.py", PACKAGE / "Tests/Editor/Logic/LogicSample.cs")  # builds the converter once
        with ThreadPoolExecutor(5) as pool:
            list(pool.map(one, cases))
        for bad, says in (("public struct P { public int X; }", "Make it a class or a readonly struct"), ("public class P { public void A() {} public void A(int x) {} }", "two methods of one name"), ("public class P { public void A(ref int x) {} }", "ref, out and params")):
            file = self.root / "d.cs"
            file.write_text(bad, encoding="utf8")
            self.assertIn(says, self.tool("csharp.py", file, ok=False))

    def test_the_page_and_the_package_mean_the_same_screen(self):
        squeeze = lambda s: re.sub(r"\s+", "", re.sub(r"///.*", "", s))
        package = squeeze((PACKAGE / "Runtime/IScreen.cs").read_text(encoding="utf-8-sig"))
        there = "".join(re.findall(r'"((?:[^"\\]|\\.)*)"', (TOOLS / "csharp.cs").read_text(encoding="utf8").split("CSharpSyntaxTree.ParseText(", 2)[2].split(", options)")[0]))
        self.assertEqual(package, squeeze(there))


if __name__ == "__main__":
    unittest.main()

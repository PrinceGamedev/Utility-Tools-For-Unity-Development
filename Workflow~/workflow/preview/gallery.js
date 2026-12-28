// The page of the library: every piece moving, with its settings, and a chain to combine them. Made by build.py --library.
(() => {
"use strict";
const L = Preview.LIBRARY, KINDS = { motion: "Motion", particles: "Particles", effects: "Effects (particles combined)", chains: "Chains", ui: "UI looks and places" }, S = 1000, BLUE = "#2a5fb0";
const needed = { dx: 260, dy: -330, to: 1250, size: 72 };      // values for settings that have no usual one
const extremes = (piece, end, vars) => Object.fromEntries(Object.entries(piece.settings || {}).filter(([, o]) => typeof o[end] !== "undefined").map(([k, o]) => [k, typeof o[end] === "string" ? Preview.formula(o[end], vars) : o[end]]));
if (!Object.keys(L).length) return void document.body.append("The library is not here.");
const need = (piece, more = {}) => ({ ...Object.fromEntries(Object.entries(piece.settings || {}).filter(([, o]) => o.default === undefined).map(([k]) => [k, needed[k]])), ...more });
const thing = (s, o = {}) => s.box("thing", { x: S / 2, y: S / 2, w: 240, h: 240, colour: "#5ab8ff", round: 44, ...o });

// Shows one piece with these settings (undefined = usual).
function show(s, kind, name, given) {
  const piece = L[kind][name];
  if (kind === "motion") {
    const part = piece.only === "text" ? s.text("thing", "0", { x: S / 2, y: S / 2, size: 200, w: 900, count: 0 }) : /^fill/.test(name) ? s.box("thing", { x: S / 2, y: S / 2, w: 700, h: 90, colour: "#59d66f", round: 45 }) : thing(s);
    const t = s.use(name, part, .15, need(piece, given));
    if (!piece.ends) for (const [prop, at] of Object.entries({ scale: 1, scaleX: 1, scaleY: 1, alpha: 1, x: 0, y: 0, turn: 0, lift: 0, flash: 0 })) if (part.tracks[prop] && Math.abs(part.moved(prop, t.end + .01) - at) > .001) s.problem(`${name} does not bring ${prop} back to rest, so nothing can follow it`);
    if (t.hit < t.start - 1e-6 || t.hit > t.end + 1e-6) s.problem(`${name}: its hit lies outside it`);
  }
  if (kind === "particles" || kind === "effects") { s.move(thing(s, { alpha: .5 }), { alpha: 0 }, .2, .1); s.effect(name, .2, [S / 2, S / 2], { size: 240, ...(kind === "particles" && !piece.recipe.colours ? { colours: ["#ffe9a0", "#ffffff"] } : {}), ...given }); }
  if (kind === "chains") {
    const roles = {}, has = r => r in piece.roles;
    if (has("shade")) roles.shade = s.box("shade", { x: S / 2, y: S / 2, w: S, h: S, colour: "rgba(4,16,52,.7)" });
    if (has("panel")) {
      const panel = roles.panel = s.box("panel", { x: S / 2, y: S / 2, w: 640, h: 780, colour: "#fff4dc", round: 50 });
      const title = s.text("title", "Title", { in: panel, x: 320, y: 70, size: 80, w: 500, colour: "#5a3d12" }), button = s.box("button", { in: panel, x: 320, y: 680, w: 320, h: 110, colour: "#4cc13a", round: 40 });
      s.text("go", "Go", { in: button, x: 160, y: 55, size: 60 });
      const items = [0, 1, 2].map(i => s.box("row" + i, { in: panel, x: 320, y: 200 + i * 150, w: 560, h: 120, colour: "#f0dfb8", round: 26 }));
      if (has("title")) Object.assign(roles, { title, items, buttons: [button] });
    }
    if (has("counter")) { roles.counter = s.box("counter", { x: 790, y: 120, w: 260, h: 90, colour: "#16305f", round: 45 }); roles.number = s.text("number", "0", { in: roles.counter, x: 130, y: 45, size: 60, w: 220, count: 0 }); given = { "count-up": { to: 50 }, ...given }; }
    if (has("thing")) roles.thing = thing(s, has("counter") ? { x: 300, y: 700, w: 130, h: 130, colour: "#ffd24a", round: 65 } : {});
    if (has("number") && !roles.number) roles.number = s.text("number", "x50", { x: S / 2, y: 720, size: 90, outline: [7, "#132b50"] });
    if (has("button")) { roles.button = s.box("button", { x: S / 2, y: S / 2, w: 440, h: 150, colour: "#4cc13a", round: 50 }); s.text("label", "Continue", { in: roles.button, x: 220, y: 72, size: 74 }); }
    s.chain(name, roles, .1, given);
  }
  if (kind === "ui") {
    const at = (W, H) => typeof given === "function" ? given({ W, H, w: 120, h: 120, n: 5 }) : given || {};
    if (piece.way) { const card = s.box("card", { x: S / 2, y: S / 2, w: 760, h: 760, colour: "#fff4dc", round: 50 }), item = piece.way === "column" ? { h: 110 } : piece.way === "row" ? { w: 130, h: 130 } : { h: 170 }; s.arrange(name, card, Array.from({ length: piece.way === "row" ? 4 : 5 }, () => ({ ...item })), at(760, 760)).forEach((o, i) => s.box("item" + i, { ...o, colour: "#5ab8ff", round: 26 })); }
    else if (piece.place) { const whole = name === "foot-button", bar = name === "bar-fill" || name === "label-on-button", parent = whole ? null : s.box("parent", { x: S / 2, y: S / 2, w: 620, h: bar ? 150 : 620, colour: bar ? "#16305f" : "#fff4dc", round: 40 }), o = s.place(name, parent, name === "bar-fill" ? {} : { w: 120, h: 120 }, whole ? at(S, S) : at(620, bar ? 150 : 620)); "w" in piece.gives && name !== "bar-fill" ? s.text("placed", "Label", { ...o, size: 80, colour: bar ? "#fff" : "#4a3a1a" }) : s.box("placed", { ...o, colour: "#ff8a5a", round: 36 }); }
    else { const own = need(piece, at(S, S)), back = own.panel || own.behind || (piece.settings.panel ? "#fff4dc" : BLUE); s.box("behind", { x: S / 2, y: S / 2, w: S, h: S, colour: back }); s.text("sample", "Sample 120", { x: S / 2, y: S / 2, w: 940, ...s.look(name, own) }); }
  }
}
const all = Object.entries(KINDS).flatMap(([kind]) => Object.keys(L[kind] || {}).map(name => ({ id: `${kind}/${name}`, name, kind })));
const base = { title: "The library", code: "LIB", size: [S, S], background: BLUE, leastTap: 0 };

// film.py check, sheet and still work on this page too: every piece with its usual, least and most settings.
if (/[?&](info|check|sheet|numbers|pictures)/.test(location.search)) return void Preview.start({ ...base, versions: all, states: [{ id: "usual" }, { id: "least" }, { id: "most" }], build(s, { version, state }) {
  const [kind, name] = version.split("/"), piece = L[kind][name], vars = { w: 240, h: 240, W: S, H: S, size: 240, n: 5 };
  const end = state === "least" ? "min" : "max"; show(s, kind, name, state === "usual" || kind === "chains" ? {} : kind === "ui" ? v => extremes(piece, end, v) : extremes(piece, end, vars));
} });

const make = (tag, css, parent, text) => { const n = document.createElement(tag); if (css) n.className = css; if (parent) parent.append(n); if (text != null) n.textContent = text; return n; };
let one = { kind: "motion", name: "pop-in", given: {} }, chain = [], scene, t = 0, last = 0, speed = 1, combining = false;
const wrap = make("div", "wrap", document.body), head = make("header", "", wrap); make("h1", "", head, "The library"); make("p", "", head, "Pick a piece and change its settings. Add motions and effects to the chain to combine them.");
const lab = make("div", "lab", wrap), left = make("div", "left", lab), host = make("div", "", left), bar = make("div", "line", left), side = make("div", "side", lab);
const button = (text, parent, f, css = "") => { const b = make("button", css, parent, text); b.onclick = f; return b; };
button("Replay", bar, () => { t = 0; }, "main"); const slow = button("Slow motion", bar, () => { speed = speed === 1 ? .2 : 1; slow.setAttribute("aria-pressed", speed !== 1); });
const info = make("section", "", side), chainBox = make("section", "", side), list = make("section", "", side), marks = [];
for (const [kind, title] of Object.entries(KINDS)) { make("h2", "", list, title).style.marginTop = "14px"; const line = make("div", "line", list); for (const name of Object.keys(L[kind] || {})) { const b = button(name, line, () => { one = { kind, name, given: {} }; combining = false; draw(); }); marks.push([b, kind, name]); } }

function sliders(parent, piece, given, change) {
  for (const [k, o] of Object.entries(piece.settings || {})) {
    const vars = { w: 240, h: 240, W: S, H: S, size: 240, n: 5 }, value = v => typeof v === "string" ? Preview.formula(v, vars) : v, usual = value(o.default ?? needed[k]), row = make("label", "knob", parent); make("b", "", row, k);
    if (typeof usual === "string") { const c = make("input", "", row); c.type = "color"; c.value = given[k] ?? usual; c.oninput = () => { given[k] = c.value; change(); }; }
    else { const low = value(o.min ?? Math.min(0, usual * 2)), high = value(o.max ?? Math.max(1, usual * 2)), r = make("input", "", row), n = make("span", "clock", row); Object.assign(r, { type: "range", min: low, max: high, step: (high - low) / 200, value: given[k] ?? usual }); const say = () => n.textContent = Math.round(r.value * 1000) / 1000; say(); r.oninput = () => { given[k] = +r.value; say(); change(); }; }
    make("small", "", row, o.what);
  }
}
const js = o => { const s = JSON.stringify(Object.fromEntries(Object.entries(o).map(([k, v]) => [k, typeof v === "number" ? Math.round(v * 1000) / 1000 : v]))); return s === "{}" ? "" : ", " + s; };
const short = o => "{\n" + Object.entries(o).map(([k, v]) => ` ${JSON.stringify(k)}: ` + (Array.isArray(v) ? "[\n" + v.map(x => "  " + JSON.stringify(x)).join(",\n") + "\n ]" : JSON.stringify(v))).join(",\n") + "\n}";
function code() {
  if (combining) return short({ name: "my-combination", does: "", roles: { thing: "what moves" }, steps: chain.map((c, i) => ({ id: "step" + (i + 1), [c.kind === "motion" ? "use" : "effect"]: c.name, on: "thing", at: i ? `${chain[i - 1].kind === "motion" ? "step" + i + "." + c.when : "step" + i + ".start"}` : "start", ...(Object.keys(c.given).length ? { with: c.given } : {}) })) });
  const { kind, name, given } = one; return kind === "motion" ? `s.use("${name}", part, 0${js(given)});` : kind === "ui" ? `s.${L.ui[name].way ? `arrange("${name}", card, items` : L.ui[name].place ? `place("${name}", parent, { w, h }` : `look("${name}"`}${js(given)})` : kind === "chains" ? `s.chain("${name}", { ${Object.keys(L.chains[name].roles).join(", ")} }, 0);` : `s.effect("${name}", 0, part${js(given)});`;
}
function play() {
  scene?.remove(); const width = Math.max(240, Math.min(host.clientWidth || 420, 460));
  scene = new Preview.Scene(host, { ...base, shapes: [{ id: "design" }], build(s) {
    if (!combining) return show(s, one.kind, one.name, one.given);
    const part = thing(s); let before = { start: .1, hit: .1, end: .1 };
    for (const c of chain) { const at = before[c.when]; before = c.kind === "motion" ? s.use(c.name, part, at, need(L.motion[c.name], c.given)) : (s.effect(c.name, at, part, { ...(L.particles?.[c.name] && !L.particles[c.name].recipe.colours ? { colours: ["#ffe9a0", "#fff"].map(x => x === "#fff" ? "#ffffff" : x) } : {}), ...c.given }), { start: at, hit: at, end: at }); }
  } }, { shape: "design" }, width);
  for (const p of [...scene.problems, ...scene.notes]) make("div", "bad", scene.frame, p); t = 0; output.textContent = code();
}
let output;
function draw() {
  for (const [b, kind, name] of marks) b.setAttribute("aria-pressed", !combining && one.kind === kind && one.name === name);
  info.textContent = ""; chainBox.textContent = "";
  if (!combining) {
    const piece = L[one.kind][one.name]; make("h1", "", info, one.name); make("p", "story", info, piece.does); sliders(info, piece, one.given, play);
    if (piece.wrong_when) make("p", "small", info, "Wrong when: " + piece.wrong_when.join("; ") + "."); if (piece.proof) make("p", "small", info, "Proof: " + piece.proof);
    if (["motion", "particles", "effects"].includes(one.kind)) button("Add to the chain", info, () => { chain.push({ kind: one.kind, name: one.name, given: { ...one.given }, when: chain.length && one.kind !== "motion" ? "hit" : "end" }); combining = true; draw(); }, "main");
  }
  if (chain.length) {
    make("h2", "", chainBox, "Chain"); if (!combining) button("Show the chain", chainBox, () => { combining = true; draw(); });
    else chain.forEach((c, i) => { const box = make("div", "step", chainBox), line = make("div", "line", box); make("b", "", line, `${i + 1}  ${c.name}`); if (i) make("span", "small", line, `starts at the`); if (i) for (const w of ["start", "hit", "end"]) { const b = button(`${w} of ${i}`, line, () => { c.when = w; draw(); }); b.setAttribute("aria-pressed", c.when === w); } button("Remove", line, () => { chain.splice(i, 1); combining = chain.length > 0; draw(); }); const more = make("details", "", box); make("summary", "", more, "Settings"); sliders(more, L[c.kind][c.name], c.given, play); });
  }
  output = make("div", "answer", combining ? chainBox : info); play();
}
make("style", "", document.head, ".knob{display:grid;grid-template-columns:92px minmax(80px,1fr) 60px;gap:4px 10px;align-items:center;margin-top:10px}.knob small{grid-column:2/4;color:var(--soft)}.knob input{accent-color:var(--on)}.step{border:1px solid var(--line);border-radius:8px;padding:10px;margin-bottom:8px}.left{position:sticky;top:12px}");
draw(); requestAnimationFrame(function tick(now) { t += Math.min(.05, (now - last) / 1000) * speed; last = now; if (t > scene.end + 1) t = 0; scene.seek(t); requestAnimationFrame(tick); });
})();

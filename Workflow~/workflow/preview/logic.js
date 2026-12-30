// Runs a screen's own C# logic on the page. The page is its IScreen, as MotionPlayer is in Unity.
(() => {
"use strict";
const { Scene } = Preview;
const known = (config, what, list, id) => { if (!config[list].some(i => i.id === id)) throw new Error(`the page has no ${what} "${id}". It has: ${config[list].map(i => i.id).join(", ")}`); };

// on: show(state, moment, done), play(moment, done), value(part).
Preview.screen = (config, on) => {
  let taps = []; const own = { texts: {}, numbers: {} };
  return { own, tap: name => { for (const f of [...taps]) f(name); }, view: {
    Show: (state, moment = null, done = null) => { known(config, "state", "states", state); if (moment !== null) known(config, "moment", "moments", moment); on.show(state, moment, done); },
    Play: (moment, done = null) => { known(config, "moment", "moments", moment); on.play(moment, done); },
    SetText: (part, text) => { own.texts[part] = text; on.value(part); }, SetNumber: (part, from, to) => { own.numbers[part] = [from, to, false]; on.value(part); },
    add_Clicked: f => { taps.push(f); }, remove_Clicked: f => { const i = taps.lastIndexOf(f); if (i >= 0) taps.splice(i, 1); } } };
};
Preview.classes = () => { if (!window.PREVIEW_LOGIC) throw new Error('no C# logic: art.json needs "@logic": ["Assets/….cs"]'); return CSHARP.load(window.PREVIEW_LOGIC); };

// Numbers whose count was on the screen show their new value from now on, until then the old one.
// Only those it began with: one that was set later belongs to what comes next.
Scene.prototype.counted = function () { for (const p of this.parts) if (p.began && p.tracks.count) p.began[2] = true; };

// The game's own values instead of the page's examples.
Scene.prototype.fillIn = function (own) {
  for (const name of [...Object.keys(own.texts), ...Object.keys(own.numbers)]) if (!this.parts.some(p => p.name === name)) { if (!this.missing?.has(name)) (this.missing ??= new Set()).add(name); }
  for (const p of this.parts) { if (p.name in own.numbers) { p.range = own.numbers[p.name]; if (!p.tracks.count) p.o.text = p.number(p.range[p.range[2] ? 1 : 0]); } if (p.name in own.texts) { p.o.text = own.texts[p.name] ?? ""; p.sets = p.sets.filter(c => c.text == null); } }
};

// Goes through a screen by itself: every button after every other, three taps deep. Gives back what happened, in words.
Preview.explore = config => {
  const L = Preview.classes(), host = document.createElement("div"); document.body.append(host); const lines = [], wrong = new Set();
  const names = { any: new Set() };
  const go = (scenario, path) => {
    const log = []; let scene, state, waiting = [], moved = 0;
    const show = (st, moment, done) => { state = st; moved++; scene?.counted(); scene?.remove(); scene = new Scene(host, config, { version: config.versions[0].id, state: st, moment: moment ?? config.moments[0].id, still: moment === null, shape: config.shapes[0].id, own: screen.own }, 300); for (const p of scene.problems) wrong.add(p); scene.seek(scene.end); scene.parts.forEach(p => names.any.add(p.name)); if (done) waiting.push(done); };
    const screen = Preview.screen(config, { show: (st, m, done) => { log.push(`shows ${st}${m ? "/" + m : ""}`); show(st, m, done); }, play: (m, done) => { if (state === undefined) throw new Error("Play before Show: nothing is on the screen yet"); log.push(`plays ${m}`); show(state, m, done); }, value: part => { moved++; if (screen.own.texts[part] !== undefined) log.push(`${part} = "${screen.own.texts[part]}"`); else log.push(`${part} = ${screen.own.numbers[part].slice(0, 2).join(" to ")}`); scene?.fillIn(screen.own); } });
    const settle = () => { for (let n = 0; waiting.length; n++) { if (n > 50) throw new Error("it never comes to rest: every end starts another moment"); waiting.shift()(); } };
    try {
      scenario.run(screen.view, L, text => { moved++; log.push(text); }); settle();
      for (const tap of path) { moved = 0; log.push(`tap ${tap}:`); screen.tap(tap); settle(); if (!moved) log.push("nothing happens"); }
    } catch (e) { log.push(`ERROR ${e.message}`); wrong.add(`${scenario.name}${path.length ? ", taps " + path.join(", ") : ""}: ${e.message}`); }
    const open = scene ? scene.buttons.map(b => b.part).filter(p => scene.visible(p, scene.end)).map(p => p.name) : [];
    for (const n of scene?.missing || []) if (!names.any.has(n)) (names.missing ??= new Set()).add(n);
    if (scene && log.length) { const shown = scene.parts.filter(p => p.kind === "text" && (p.name in screen.own.texts || p.name in screen.own.numbers) && scene.visible(p, scene.end)).map(p => `${p.name} ${p.label.textContent}`); if (shown.length) log.push(`[on the screen: ${shown.join(", ")}]`); }
    scene?.remove(); return { log, open, failed: log.some(l => l.startsWith("ERROR")), dead: log.includes("nothing happens") };
  };
  for (const scenario of config.logic || []) {
    let paths = [[]]; const seen = new Set();
    for (let deep = 0; deep <= 3 && lines.length < 200; deep++) { const next = []; for (const path of paths) { const r = go(scenario, path), text = r.log.join("; "); if (!seen.has(text) && !(r.dead && deep > 2)) lines.push(`${scenario.name}: ${text}`); seen.add(text); if (!r.failed && !r.dead) for (const b of r.open) next.push([...path, b]); } paths = next.slice(0, 40); }
  }
  for (const n of names.missing || []) if (!names.any.has(n)) wrong.add(`the logic sets "${n}", and no state of the page has a part of that name`);
  host.remove(); return { lines, wrong: [...wrong] };
};
})();

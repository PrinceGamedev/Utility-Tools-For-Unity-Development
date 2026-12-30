// Lets a preview use the library's pieces: s.use, s.chain, s.effect, s.look, s.place, s.arrange (library.md beside this file).
// Pieces are data, never code. Their formulas know only numbers, colours, + - * / ( ) and the functions below.
(() => {
"use strict";
const LIBRARY = window.PREVIEW_LIBRARY || {}, { Scene, Part, REST } = Preview;
const rgb = c => [1, 3, 5].map(i => parseInt(c.slice(i, i + 2), 16)), mix = (a, b, u) => "#" + rgb(a).map((v, i) => Math.round(v + (rgb(b)[i] - v) * u).toString(16).padStart(2, "0")).join("");
const FUNCTIONS = { min: Math.min, max: Math.max, round: Math.round, abs: Math.abs, dark: (c, u) => mix(c, "#000000", u), light: (c, u) => mix(c, "#ffffff", u) };

// Works out "h * 0.6 + gap" with the values it is given.
function formula(text, values) {
  const parts = text.match(/#[0-9a-f]{6}\b|\d*\.?\d+|[a-z_][\w-]*(?:\.[a-z]+)?|[-+*/(),]|\S/gi) || []; let i = 0;
  const wrong = why => { throw new Error(`"${text}": ${why}`); };
  // a name can hold a "-" (get-ready.hit), so a minus between two names needs spaces
  const one = () => {
    const p = parts[i++];
    if (p === undefined) wrong("it ends too early");
    if (p === "-") return -one();
    if (p === "(") { const v = sum(); if (parts[i++] !== ")") wrong("a ) is missing"); return v; }
    if (p[0] === "#") return p;
    if (/^[\d.]/.test(p)) return +p;
    if (parts[i] === "(") { if (!FUNCTIONS[p]) wrong(`no function "${p}"`); i++; const a = []; while (parts[i] !== ")") { a.push(sum()); if (parts[i] === ",") i++; else if (parts[i] !== ")") wrong("a ) is missing"); } i++; return FUNCTIONS[p](...a); }
    if (!(p in values)) wrong(`"${p}" is not known here. Known: ${Object.keys(values).join(", ")}`);
    return values[p];
  };
  const product = () => { let v = one(); while (parts[i] === "*" || parts[i] === "/") v = parts[i++] === "*" ? v * one() : v / one(); return v; };
  const sum = () => { let v = product(); while (parts[i] === "+" || parts[i] === "-") v = parts[i++] === "+" ? v + product() : v - product(); return v; };
  const v = sum(); if (i < parts.length) wrong(`"${parts[i]}" is not expected here`);
  if (typeof v === "number" && !isFinite(v)) wrong("this gives no number");
  return v;
}
const work = (v, values) => typeof v === "string" ? formula(v, values) : Array.isArray(v) ? v.map(x => work(x, values)) : v;

Scene.prototype.piece = function (kind, name) {
  const found = LIBRARY[kind]?.[name];
  if (!found) throw new Error(Object.keys(LIBRARY).length ? `the library has no ${kind} "${name}". There are: ${Object.keys(LIBRARY[kind] || {}).join(", ")}` : "the library is not in this project (run workflow.setup)");
  (this.used ??= new Set()).add(`${kind}/${name}`); return found;
};
// The piece's settings, with what was given in place of the usual values.
Scene.prototype.settings = function (piece, given, values) {
  const all = { ...values }, own = piece.settings || {};
  for (const k of Object.keys(given)) if (!own[k] && !["delay"].includes(k)) throw new Error(`"${piece.name}" has no setting "${k}". It has: ${Object.keys(own).join(", ") || "none"}`);
  for (const [k, o] of Object.entries(own)) {
    if (given[k] === undefined && o.default === undefined) throw new Error(`"${piece.name}" needs "${k}": ${o.what}`);
    if (o.picture) { all[k] = given[k] ?? o.default; continue; }      // a picture's key, not a formula
    const v = all[k] = given[k] ?? work(o.default, all), low = o.min !== undefined && work(o.min, all), high = o.max !== undefined && work(o.max, all);
    if (typeof v === "number" && (low !== false && v < low - 1e-9 || high !== false && v > high + 1e-9)) this.notes.push(`"${piece.name}": ${k} ${Math.round(v * 1000) / 1000} is outside its tested range (${low === false ? "" : "from " + Math.round(low * 1000) / 1000}${high === false ? "" : " to " + Math.round(high * 1000) / 1000})`);
  }
  return all;
};

// ---- what a version is made of, written down as it is built, so that it can be kept as a chain
const note = (scene, call) => { if (!scene.inside) (scene.calls ??= []).push(call); };
const within = (scene, f) => { scene.inside = (scene.inside || 0) + 1; try { return f(); } finally { scene.inside--; } };
const track = Scene.prototype.track, particles = Scene.prototype.particles;
Scene.prototype.track = function (part, props, at, seconds, ease, over, loop) { note(this, { kind: "move", name: "own", on: part, at, end: at + seconds, own: { move: props, seconds, ease, ...(over === undefined ? {} : { over }), ...(loop ? { loop } : {}) } }); return track.call(this, part, props, at, seconds, ease, over, loop); };
Scene.prototype.particles = function (name, recipe, at, where) { note(this, { kind: "particles", name: "own", on: where, at, end: at, own: recipe }); return particles.call(this, name, recipe, at, where); };

// ---- motion. part: one, or several that follow each other. Gives back { start, hit, end }: hit = the moment others should answer.
Scene.prototype.use = function (name, part, at = 0, given = {}) {
  const piece = this.piece("motion", name);
  if (Array.isArray(part)) { const all = part.map((p, i) => this.use(name, p, at + i * (given.delay ?? .06), { ...given, delay: undefined })); return { start: at, hit: all[0]?.hit ?? at, end: Math.max(at, ...all.map(a => a.end)), last: all.at(-1)?.hit ?? at, first: all[0]?.end ?? at }; }
  if (!(part instanceof Part)) throw new Error(`"${name}" needs a part`);
  const call = { kind: "use", name, on: part, at, given }; note(this, call);
  if (piece.only && part.kind !== piece.only) throw new Error(`"${name}" works only on a ${piece.only}, and "${part.name}" is a ${part.kind}`);
  if (piece.pivot && !part.o.pivot) { part.o.pivot = piece.pivot; part.node.style.transformOrigin = piece.pivot.map(v => v * 100 + "%").join(" "); }
  const { delay, ...own } = given, v = this.settings(piece, own, { w: part.w, h: part.h, W: this.w, H: this.h }); let end = at;
  within(this, () => { for (const { at: from = 0, seconds, ease = "OutQuad", over, loop, ...props } of piece.moves)
    end = Math.max(end, this.track(part, Object.fromEntries(Object.entries(props).map(([k, x]) => [k, work(x, v)])), at + work(from, v), work(seconds, v), ease, over === undefined ? undefined : work(over, v), !!loop)); });
  return Object.assign(call.times = { start: at, hit: at + work(piece.hit ?? 0, v), end });
};

// ---- particles. A piece, or an effect made of several. size = how large the thing is; every length in a piece is a share of it.
Scene.prototype.effect = function (name, at, where, given = {}) {
  if (Array.isArray(where) && where[0] instanceof Part) { where.forEach((p, i) => this.effect(name, at + i * (given.delay ?? .06), p, { ...given, delay: undefined })); return at; }
  given = Object.fromEntries(Object.entries(given).filter(([k, x]) => k !== "delay" && x !== undefined)); note(this, { kind: "effect", name, on: where, at, given, times: { start: at, hit: at, end: at } });
  const { from = "centre", follow, picture, last = 1, ...own } = given;      // picture and last (times its usual life) fit every piece and effect
  if (where instanceof Part) { own.size ??= Math.max(where.w, where.h) * (where.o.scale ?? 1); if (!follow) where = where.outside(where.w / 2, where.h * { top: 0, centre: .5, foot: 1 }[from], at); }
  if (!(own.size > 0)) throw new Error(`"${name}" needs size: how large the thing is, in design pixels`);
  const whole = LIBRARY.effects?.[name];
  if (whole) {
    this.piece("effects", name); const v = this.settings(whole, Object.fromEntries(Object.entries(own).filter(([k]) => k !== "size")), { size: own.size });
    within(this, () => { for (const layer of whole.layers) {
      const x = { size: own.size, last }; if (picture) x.picture = picture; for (const [k, y] of Object.entries(layer.with || {})) x[k] = Array.isArray(y) && y.every(c => typeof c === "string" && !c.startsWith("#")) ? y.map(c => work(c, v)) : work(y, v);
      this.effect(layer.piece, at + work(layer.after ?? 0, v), layer.across ? shift(where, work(layer.across, v)) : where, x);
    } });
    return at;
  }
  const piece = this.piece("particles", name), { size, colours, ...rest } = own, v = this.settings(piece, rest, { size }), recipe = {};
  for (const [k, x] of Object.entries(piece.recipe)) recipe[k] = ["picture", "shape"].includes(k) ? x : work(x, v);
  if (picture) recipe.picture = picture; recipe.life = (recipe.life || [.5, .8]).map(t => t * last);
  recipe.count = Math.max(1, Math.round(recipe.count)); recipe.colours = (colours || recipe.colours || ["#ffffff"]).slice(0, 8);
  let label = name; for (let n = 2; this.bursts.some(b => b.name === label); n++) label = `${name} ${n}`;
  return within(this, () => this.particles(label, recipe, at, where));
};
const shift = (where, x) => where instanceof Part ? where : [where[0] + x, where[1]];

// Where a part's middle is before anything moves it, so the order in which a page is written makes no difference.
const home = part => { const kept = []; for (let p = part; p; p = p.o.in) { kept.push([p, p.tracks]); p.tracks = {}; } try { return part.centre(0); } finally { for (const [p, t] of kept) p.tracks = t; } };

// ---- chains: whole animations. roles: { thing: part, number: part, items: [parts] }. given: settings per step, { land: { squash: .1 } }.
Scene.prototype.chain = function (name, roles, at = 0, given = {}) {
  const chain = this.piece("chains", name), times = { start: at }; let last = "start";
  for (const [role, p] of Object.entries(roles)) if (p instanceof Part) [times[`${role}.x`], times[`${role}.y`]] = home(p);      // where things rest, to fly from one to the other
  for (const [role, what] of Object.entries(chain.roles)) if (!roles[role] && !what.startsWith("optional")) throw new Error(`"${name}" needs the role "${role}": ${what}`);
  for (const role of Object.keys(roles)) if (!chain.roles[role]) throw new Error(`"${name}" has no role "${role}". It has: ${Object.keys(chain.roles).join(", ")}`);
  const named = s => s.id || s.use || s.effect;
  for (const id of Object.keys(given)) if (!chain.steps.some(s => named(s) === id)) throw new Error(`"${name}" has no step "${id}"`);
  chain.steps.forEach((step, n) => {
    const id = named(step) || "own" + n, on = roles[step.on], begin = step.at === undefined ? times[last] : work(step.at, times);
    if (!on) { for (const k of ["start", "hit", "end", "last", "first"]) times[`${id}.${k}`] = begin; return; }
    const one = Array.isArray(on) ? on[0] : on, values = { ...times, w: one?.w, h: one?.h, W: this.w, H: this.h, size: Math.max(one?.w || 0, one?.h || 0) }, plain = ["picture", "follow"];
    const spot = p => { if (step.follow) return p; const [x, y] = home(p); return step.away ? [x + step.away[0] * values.size, y + step.away[1] * values.size] : [x, y]; };
    const own = { ...Object.fromEntries(Object.entries(step.with || {}).map(([k, x]) => [k, plain.includes(k) ? x : work(x, values)])), ...given[id] }, all = Array.isArray(on) ? on : [on];
    let made = { start: begin, hit: begin, end: begin };
    if (step.move) { const ends = all.map((p, i) => this.track(p, work2(step.move, values), begin + i * (own.delay ?? step.delay ?? 0), step.seconds, step.ease, step.over, !!step.loop)); made.end = Math.max(...ends); made.first = ends[0]; }
    else if (step.particles) all.forEach((p, i) => { let label = `${name} ${n}`; while (this.bursts.some(b => b.name === label)) label += "'"; this.particles(label, Object.fromEntries(Object.entries(step.particles).map(([k, x]) => [k, ["picture", "shape", "colours"].includes(k) ? x : work(x, values)]).concat(["picture", "colours"].filter(k => own[k]).map(k => [k, own[k]]))), begin + i * (own.delay ?? step.delay ?? 0), spot(p)); });
    else {
      const other = own.piece; delete own.piece; if (other) for (const k of Object.keys(step.with || {})) if (!(k in (given[id] || {}))) delete own[k];      // another piece in this step brings its own usual settings
      made = step.use ? this.use(other || step.use, on, begin, own) : (step.away ? all.forEach((p, i) => this.effect(other || step.effect, begin + i * (own.delay ?? .06), spot(p), { size: values.size, ...own, delay: undefined })) : this.effect(other || step.effect, begin, on, { ...own, from: step.from }), made);
    }
    for (const [k, x] of Object.entries(made)) times[`${id}.${k}`] = x;
    if (step.use || step.move) last = `${id}.end`;
  });
  return times;
};

// The version as a chain that works in any game: times count from other steps' hits, lengths are shares of the part or the screen.
const DRAWN = ["dot", "glow", "spark", "streak", "smoke", "chip", "wedge"], tidy = v => Math.round(v * 1000) / 1000;
Scene.prototype.recorded = function () {
  const calls = (this.calls || []).filter(c => !(c.on?.o?.extra)).sort((a, b) => a.at - b.at), start = calls.length ? calls[0].at : 0, roles = {}, steps = [], times = { start: { hit: start } }, done = new Set();
  const nearest = where => { let best, far = 1e9; for (const p of this.parts) if (!p.o.extra && p.w) { const [x, y] = home(p), d = Math.hypot(x - where[0], y - where[1]); if (d <= far) { far = d; best = p; } } return best; };
  const same = (a, b) => a.kind === b.kind && a.name === b.name && JSON.stringify([a.given, a.own]) === JSON.stringify([b.given, b.own]);
  for (const c of calls) {
    if (done.has(c)) continue;
    const part = c.on instanceof Part ? c.on : nearest(c.on), alike = [c]; if (!part) continue;
    // The same thing done to several parts, always a little later, is one step.
    for (const d of calls) if (d !== c && !done.has(d) && same(c, d) && d.on !== c.on) { const gap = d.at - alike.at(-1).at; if (alike.length < 2 ? gap >= 0 && gap < .5 : Math.abs(gap - (alike[1].at - alike[0].at)) < .002) alike.push(d); }
    const many = alike.length > 2 ? alike : [c]; many.forEach(d => done.add(d));
    const role = many.length > 1 ? part.name.replace(/[\s_-]*\d+$/, "") + "s" : part.name.replace(/[^\w-]/g, "_"), size = Math.max(part.w, part.h);
    roles[role] ??= many.length > 1 ? `several, one after the other (${part.kind})` : `a ${part.kind}`;
    let id = c.name === "own" ? `own${steps.length}` : c.name; for (let n = 2; times[id]; n++) id = `${c.name}_${n}`;
    // When: as little as possible after a moment of an earlier step.
    let from = "start", gap = c.at - start;
    for (const [k, t] of Object.entries(times)) if (k !== "start") for (const w of ["hit", t.several ? "first" : "end", "start"]) { const d = c.at - t[w]; if (d > -.002 && d < gap - .002) { gap = d; from = `${k}.${w}`; } }
    const step = { id, ...(c.kind === "use" ? { use: c.name } : c.kind === "effect" ? { effect: c.name } : {}), on: role, at: gap > .002 ? `${from} + ${tidy(gap)}` : from }; if (step.id === (step.use || step.effect)) delete step.id;
    if (!(c.on instanceof Part)) { const [px, py] = home(part), away = [(c.on[0] - px) / size, (c.on[1] - py) / size].map(tidy); if (away.some(v => Math.abs(v) > .01)) step.away = away; }      // where it starts, seen from the part's middle
    const share = (v, long) => typeof v === "number" && v ? `${long} * ${tidy(v / (long === "size" ? size : long === "h" ? part.h || size : this.h))}` : v, delay = many.length > 1 ? tidy(many[1].at - many[0].at) : 0;
    if (c.given) {
      const piece = LIBRARY.motion?.[c.name] || LIBRARY.effects?.[c.name] || LIBRARY.particles?.[c.name], own = {}, values = { w: part.w, h: part.h, W: this.w, H: this.h, size };
      for (const [k, x] of Object.entries(c.given)) {
        if (x === undefined || k === "delay") continue;
        if (k === "from" && c.kind === "effect") { step.from = x; continue; }
        const usual = piece?.settings?.[k]?.default; let v = x;
        if (k === "dx" || k === "dy") { const [px, py] = home(part), goal = this.parts.find(p => !p.o.extra && p !== part && p.w && Math.hypot(...home(p).map((q, i) => q - [px + c.given.dx, py + c.given.dy][i])) < 12), axis = k[1]; if (goal) { const g = goal.name.replace(/[^\w-]/g, "_"); roles[g] ??= `a ${goal.kind}`; v = `${g}.${axis} - ${role}.${axis}`; } else v = share(x, "H").replace(/^H/, "H"); }
        else if (k === "size") v = share(x, "size");
        else if (k === "picture" && !DRAWN.includes(x)) { step.needs_art = x; continue; }
        else if (typeof x === "number" && typeof usual === "string" && /\b[whWH]\b|size/.test(usual)) { const now = formula(usual, values), ratio = tidy(x / now); if (ratio === 1) continue; v = `(${usual}) * ${ratio}`; }
        else if (x === usual) continue; else if (typeof x === "number") v = tidy(x);
        own[k] = v;
      }
      if (delay) own.delay = delay; if (Object.keys(own).length) step.with = own;
    } else if (c.kind === "move") {
      step.move = Object.fromEntries(Object.entries(c.own.move).map(([k, x]) => [k, ["x", "y", "lift"].includes(k) ? (Array.isArray(x) ? x.map(v => v ? share(v, "h") : 0) : x ? share(x, "h") : 0) : x])); Object.assign(step, { seconds: tidy(c.own.seconds), ease: c.own.ease, ...(c.own.over ? { over: c.own.over } : {}), ...(c.own.loop ? { loop: true } : {}), ...(delay ? { delay } : {}) });
    } else {
      const long = ["speed", "size", "radius", "width", "height", "gravity"], recipe = {}; for (const [k, x] of Object.entries(c.own)) recipe[k] = long.includes(k) ? (Array.isArray(x) ? x.map(v => share(v, "size")) : share(x, "size")) : x;
      if (recipe.picture && !DRAWN.includes(recipe.picture)) { step.needs_art = recipe.picture; recipe.picture = "chip"; } step.particles = recipe; if (c.on instanceof Part) step.follow = true; if (delay) step.delay = delay;
    }
    steps.push(step); const t = c.times || { start: c.at, hit: c.at, end: c.end }; times[id] = { ...t, first: t.end, several: many.length > 1 };      // of several, "first" is when the first one is done
  }
  return { roles, steps, seconds: tidy(this.end - start), looks: this.used ? [...this.used].filter(u => u.startsWith("ui/")).map(u => u.slice(3)) : [] };
};

// ---- UI. Each gives back options for s.text, s.picture or s.box, so they can be mixed and changed.
Scene.prototype.look = function (name, given = {}) { const piece = this.piece("ui", name); if (!piece.gives || piece.place) throw new Error(`"${name}" is not a look: use s.${piece.way ? "arrange" : "place"}`); return work2(piece.gives, this.settings(piece, given, { W: this.w, H: this.h })); };
Scene.prototype.place = function (name, parent, own = {}, given = {}) {
  const piece = this.piece("ui", name); if (!piece.place) throw new Error(`"${name}" is not a place`);
  const box = parent || { w: this.w, h: this.h }, v = this.settings(piece, given, { W: box.w, H: box.h, w: own.w ?? 0, h: own.h ?? 0 });
  return { ...own, ...work2(piece.gives, v), ...(parent ? { in: parent } : {}) };
};
const work2 = (o, v) => Object.fromEntries(Object.entries(o).map(([k, x]) => [k, work(x, v)]));
// items: [{ w, h }]. Gives each its place in the parent. Gaps get smaller before anything sticks out.
Scene.prototype.arrange = function (name, parent, items, given = {}) {
  const piece = this.piece("ui", name), way = piece.way; if (!way) throw new Error(`"${name}" does not arrange`);
  const v = this.settings(piece, given, { W: parent.w, H: parent.h, n: items.length }), side = v.side ?? 0, top = v.top ?? side, foot = v.foot ?? top, wide = parent.w - side * 2, high = parent.h - top - foot;
  const columns = way === "row" ? items.length : way === "column" ? 1 : Math.max(1, Math.round(v.columns)), rows = Math.ceil(items.length / columns);
  const fit = (sizes, room, gap, what) => { const all = sizes.reduce((a, b) => a + b, 0), n = sizes.length - 1, g = n > 0 ? Math.min(gap, (room - all) / n) : 0; const over = all + (v.least ?? 0) * Math.max(0, n) - room; if (over > .5) this.notes.push(`"${name}" in "${parent.name}": the items don't fit ${what}, ${Math.round(over)} too much`); return Math.max(0, g); };
  const cell = way === "grid" ? (wide - v.gap * (columns - 1)) / columns : 0, w = i => way === "column" ? items[i].w ?? wide : way === "grid" ? cell : items[i].w, h = i => items[i].h;
  const heights = Array.from({ length: rows }, (_, r) => Math.max(...items.slice(r * columns, (r + 1) * columns).map(i => i.h))), gapY = fit(heights, high, v.gap, "from top to foot"), tall = heights.reduce((a, b) => a + b, 0) + gapY * (rows - 1);
  let y = top + (piece.from === "top" ? 0 : (high - tall) / 2); const out = [];
  for (let r = 0; r < rows; r++) {
    const ids = items.map((_, i) => i).slice(r * columns, (r + 1) * columns), gapX = fit(ids.map(w), wide, v.gap, "from side to side"), all = ids.reduce((a, i) => a + w(i), 0) + gapX * (ids.length - 1); let x = side + (wide - all) / 2;
    for (const i of ids) { out.push({ in: parent, x: x + w(i) / 2, y: y + heights[r] / 2, w: w(i), h: h(i) }); x += w(i) + gapX; }
    y += heights[r] + gapY;
  }
  return out;
};
Preview.formula = formula; Preview.LIBRARY = LIBRARY;
})();

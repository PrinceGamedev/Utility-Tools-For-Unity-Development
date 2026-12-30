// The preview engine behind /mockup, /animation-lab and /particle-lab. Don't edit it for one preview: write a page.js
// (README.md in this folder lists everything a page can use).
// Every frame is worked out from the time alone, so playing, slow motion, scrubbing, frame sheets and the exported numbers always agree.
(() => {
"use strict";
const ART = window.PREVIEW_ART || {};
const clamp = (v, a = 0, b = 1) => Math.min(b, Math.max(a, v));
const lerp = (a, b, u) => a + (b - a) * u;
const round = (v, d = 2) => Math.round(v * 10 ** d) / 10 ** d;

// Same names and curves as DOTween with its default settings.
const out = f => u => 1 - f(1 - u), inOut = f => u => u < .5 ? f(2 * u) / 2 : 1 - f(2 - 2 * u) / 2;
const EASE = { Linear: u => u };
for (const [name, f] of Object.entries({
  Sine: u => 1 - Math.cos(u * Math.PI / 2), Quad: u => u ** 2, Cubic: u => u ** 3, Quart: u => u ** 4,
  Expo: u => u <= 0 ? 0 : 2 ** (10 * u - 10), Circ: u => 1 - Math.sqrt(1 - u * u) })) {
  EASE["In" + name] = f; EASE["Out" + name] = out(f); EASE["InOut" + name] = inOut(f);
}
const back = s => u => u * u * ((s + 1) * u - s);
const ease = (name, u, over = 1.70158) => {
  if (name === "InBack") return back(over)(u);
  if (name === "OutBack") return out(back(over))(u);
  if (name === "InOutBack") return inOut(back(over * 1.525))(u);
  if (name === "OutElastic") { const a = Math.max(1, over), wait = .3 / (2 * Math.PI) * Math.asin(1 / a); return u <= 0 ? 0 : u >= 1 ? 1 : a * 2 ** (-10 * u) * Math.sin((u - wait) * 2 * Math.PI / .3) + 1; }
  if (name === "OutBounce") {
    const n = 7.5625, d = 2.75;
    return u < 1 / d ? n * u * u : u < 2 / d ? n * (u -= 1.5 / d) * u + .75 : u < 2.5 / d ? n * (u -= 2.25 / d) * u + .9375 : n * (u -= 2.625 / d) * u + .984375;
  }
  if (!EASE[name]) throw new Error("no such ease: " + name);
  return EASE[name](u);
};
const random = seed => () => { seed = seed + 0x6D2B79F5 | 0; let t = Math.imul(seed ^ seed >>> 15, 1 | seed); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; };
const fileOf = key => ART[key]?.file || (ART[key] ? `art/${key}.png` : undefined);      // no game file: a stand-in in the preview's folder
// Any browser colour as #rrggbb, or #rrggbbaa when it is see-through, as Unity reads it.
const hex = colour => { const c = hex.c ??= Object.assign(document.createElement("canvas"), { width: 1, height: 1 }).getContext("2d", { willReadFrequently: true }); c.clearRect(0, 0, 1, 1); c.fillStyle = "#000"; c.fillStyle = colour; const now = c.fillStyle; if (now[0] === "#") return now; const [r, g, b, a = 1] = now.match(/[\d.]+/g).map(Number); return "#" + [r, g, b, a * 255].map(v => Math.round(v).toString(16).padStart(2, "0")).join(""); };
const make = (tag, css, parent, text) => { const n = document.createElement(tag); if (css) n.className = css; if (parent) parent.append(n); if (text != null) n.textContent = text; return n; };

// ---------------------------------------------------------------- one part of a screen
// x, y are offsets from its resting place; scale, scaleX, scaleY and alpha multiply; turn is degrees, clockwise.
const REST = { x: 0, y: 0, scale: 1, scaleX: 1, scaleY: 1, turn: 0, alpha: 1, fill: 1, flash: 0, lift: 0 };

class Part {
  constructor(scene, kind, name, o) {
    Object.assign(this, { scene, kind, name, o, tracks: {}, sets: [], rest: { ...REST, scale: o.scale ?? 1, turn: o.turn ?? 0, alpha: o.alpha ?? 1, fill: o.fill ?? 1 } });
    this.w = o.w ?? 0; this.h = o.h ?? 0;
    this.node = make("div", "part " + kind, o.in ? o.in.node : scene.node);
    this.node.dataset.name = name;
    const [px, py] = o.pivot || [.5, .5];
    Object.assign(this.node.style, { left: o.x - this.w / 2 + "px", top: o.y - this.h / 2 + "px", width: this.w + "px", height: this.h + "px", transformOrigin: px * 100 + "% " + py * 100 + "%" });
  }
  // The value of one property at time t, with the part's own: scale and alpha are times it, turn is added to it.
  at(prop, t) {
    const v = this.moved(prop, t), own = this.rest[prop];
    return !this.tracks[prop] ? v : prop === "scale" || prop === "alpha" ? own * v : prop === "turn" ? own + v : v;
  }
  // What the moves say. One without a "from" starts where the one before it left the part.
  moved(prop, t) {
    let v = prop === "count" ? this.o.count ?? 0 : this.tracks[prop] && prop in REST && prop !== "fill" ? REST[prop] : this.rest[prop];
    const list = this.tracks[prop];
    if (!list) return v;
    if (t < list[0].at && list[0].from !== undefined) return list[0].from;
    for (const k of list) {
      if (t < k.at) break;
      const next = list[list.indexOf(k) + 1], end = next ? Math.min(t, next.at) : t;      // the next move takes over from where this one is
      const from = k.from ?? v, u = k.seconds > 0 ? (end - k.at) / k.seconds : 1;
      if (prop === "lift") v = u >= 1 ? 0 : k.to * 4 * u * (1 - u);
      else if (k.loop) { const p = u % 2; v = lerp(from, k.to, ease(k.ease, p > 1 ? 2 - p : p, k.over)); }
      else v = lerp(from, k.to, ease(k.ease, clamp(u), k.over));
    }
    return v;
  }
  show(t) {
    const g = p => this.at(p, t), s = this.node.style, scale = g("scale");
    s.transform = `translate(${g("x")}px,${g("y") - g("lift")}px) rotate(${g("turn")}deg) scale(${scale * g("scaleX")},${scale * g("scaleY")})`;
    s.opacity = clamp(g("alpha"));
    if (this.tracks.fill || this.o.fill != null) s.clipPath = `inset(0 ${(1 - clamp(g("fill"))) * 100}% 0 0)`;
    if (this.tracks.flash) this.white().style.opacity = clamp(g("flash"));
    if (this.kind === "text") {
      let text = this.o.text;
      if (this.tracks.count) { let v = g("count"); if (this.range) { const l = this.tracks.count, a = l[0].from ?? this.o.count ?? 0, b = l.at(-1).to; v = a === b ? this.range[1] : this.range[0] + (this.range[1] - this.range[0]) * (v - a) / (b - a); } text = this.number(v); }
      for (const c of this.sets) if (t >= c.at && c.text != null) text = c.text;
      if (this.label.textContent !== text) this.label.textContent = text;
    }
    if (this.kind === "picture") {
      let key = this.o.picture;
      for (const c of this.sets) if (t >= c.at && c.picture) key = c.picture;
      if (key !== this.shown) { this.paint(this.shown = key); if (this.veil) this.paint(key, this.veil); }
    }
  }
  number(v) { return (this.o.before || "") + Math.round(v).toLocaleString("en-US") + (this.o.after || ""); }
  paint(key, node = this.skin) {
    const a = ART[key], s = node.style;
    if (!a) { this.scene.problem(`picture "${key}" is not in art.json or art/`); node.classList.add("missing"); node.textContent = key; return; }
    if (a.b && this.o.slice !== false) {
      // Drawn in one piece at the design's own size: a browser's border images show thin lines where the pieces meet.
      let c = node.querySelector("canvas"); if (!c) { c = make("canvas", "", node); }
      const W = c.width = Math.max(1, Math.round(this.w)), H = c.height = Math.max(1, Math.round(this.h)), g = c.getContext("2d"), r = a.r || 1, k = (this.o.border ?? 1) * (a.u || 1);
      const [top, right, bottom, left] = a.b, fit = Math.min(1, W / ((left + right) * k || 1), H / ((top + bottom) * k || 1));      // Unity too makes the edges smaller when they don't fit
      const xs = [0, Math.round(left * k * fit), W - Math.round(right * k * fit), W], ys = [0, Math.round(top * k * fit), H - Math.round(bottom * k * fit), H];
      const iw = a.image.naturalWidth, ih = a.image.naturalHeight, us = [0, left * r, iw - right * r, iw], vs = [0, top * r, ih - bottom * r, ih];
      for (let i = 0; i < 3; i++) for (let j = 0; j < 3; j++) if (xs[i + 1] > xs[i] && ys[j + 1] > ys[j] && us[i + 1] > us[i] && vs[j + 1] > vs[j]) g.drawImage(a.image, us[i], vs[j], us[i + 1] - us[i], vs[j + 1] - vs[j], xs[i], ys[j], xs[i + 1] - xs[i], ys[j + 1] - ys[j]);
      s.background = "none";
    } else { node.querySelector("canvas")?.remove(); s.background = `url(${a.src}) center/100% 100% no-repeat`; }
  }
  // The part's own shape in white, laid over it.
  white() {
    if (!this.veil) {
      this.veil = make("div", "veil");
      if (this.kind === "picture") { this.skin.after(this.veil); this.veil.classList.add("own"); this.paint(this.shown, this.veil); }
      else { this.node.append(this.veil); this.veil.style.background = "#fff"; this.veil.style.borderRadius = "inherit"; }
    }
    return this.veil;
  }
  // Where a point inside this part is on the screen at time t.
  outside(lx, ly, t) {
    const [px, py] = this.o.pivot || [.5, .5], ox = px * this.w, oy = py * this.h, a = this.at("turn", t) * Math.PI / 180, s = this.at("scale", t);
    const dx = (lx - ox) * s * this.at("scaleX", t), dy = (ly - oy) * s * this.at("scaleY", t);
    const x = this.o.x - this.w / 2 + ox + this.at("x", t) + dx * Math.cos(a) - dy * Math.sin(a), y = this.o.y - this.h / 2 + oy + this.at("y", t) - this.at("lift", t) + dx * Math.sin(a) + dy * Math.cos(a);
    return this.o.in ? this.o.in.outside(x, y, t) : [x, y];
  }
  centre(t = 0) { return this.outside(this.w / 2, this.h / 2, t); }
}

// ---------------------------------------------------------------- particles
// A recipe uses only what Unity's Particle System has, so `run fx.build` can make the same effect as a prefab.
const RECIPE = { picture: "dot", count: 12, over: 0, shape: "point", radius: 0, width: 0, height: 0, angle: 0, spread: 360, life: [.5, .8], speed: [200, 400], size: [20, 40],
  gravity: 0, drag: 0, turn: [0, 360], spin: [0, 0], colours: ["#ffffff"], alpha: 1, fadeIn: .15, fadeOut: .5, grow: [.6, 1, 1], light: false, along: false };
const PICTURES = {
  dot: (c, n) => { const g = c.createRadialGradient(n / 2, n / 2, 0, n / 2, n / 2, n / 2); g.addColorStop(0, "#fff"); g.addColorStop(.55, "#fff"); g.addColorStop(.8, "rgba(255,255,255,.35)"); g.addColorStop(1, "rgba(255,255,255,0)"); c.fillStyle = g; c.fillRect(0, 0, n, n); },
  glow: (c, n) => { const d = c.createImageData(n, n); for (let y = 0; y < n; y++) for (let x = 0; x < n; x++) { const r = Math.hypot(x + .5 - n / 2, y + .5 - n / 2) / (n / 2), a = r >= 1 ? 0 : (1 - r * r) ** 2.6; d.data.set([255, 255, 255, a * 255], (y * n + x) * 4); } c.putImageData(d, 0, 0); },
  spark: (c, n) => { const d = c.createImageData(n, n), h = n / 2; for (let y = 0; y < n; y++) for (let x = 0; x < n; x++) { const X = Math.abs(x + .5 - h) / h, Y = Math.abs(y + .5 - h) / h, r = Math.hypot(X, Y), arm = (a, b) => Math.exp(-b * 42 / (1.02 - Math.min(1, a))) * (1 - Math.min(1, a)) ** 1.4, a = clamp(arm(X, Y) + arm(Y, X) + Math.exp(-r * r * 60)); d.data.set([255, 255, 255, a * 255], (y * n + x) * 4); } c.putImageData(d, 0, 0); },
  streak: (c, n) => { const d = c.createImageData(n, n), h = n / 2; for (let y = 0; y < n; y++) for (let x = 0; x < n; x++) { const X = Math.abs(x + .5 - h) / h, Y = Math.abs(y + .5 - h) / h, a = clamp((1 - X * X) ** 1.5 * Math.exp(-((Y / .1) ** 2))); d.data.set([255, 255, 255, a * 255], (y * n + x) * 4); } c.putImageData(d, 0, 0); },
  smoke: (c, n) => { const r = random(7), d = c.createImageData(n, n), blobs = Array.from({ length: 9 }, () => [.5 + (r() - .5) * .42, .5 + (r() - .5) * .42, .16 + r() * .16]); for (let y = 0; y < n; y++) for (let x = 0; x < n; x++) { let a = 0; const X = (x + .5) / n, Y = (y + .5) / n; for (const [bx, by, s] of blobs) a += .2 * Math.exp(-((X - bx) ** 2 + (Y - by) ** 2) / (s * s)); a = clamp(a) * clamp((1 - 2 * Math.hypot(X - .5, Y - .5)) * 3); d.data.set([255, 255, 255, a * 255], (y * n + x) * 4); } c.putImageData(d, 0, 0); },
  // a cut piece with a bright, a middle and a dark side, so it still reads as solid when it is coloured
  wedge: (c, n) => { for (const [v, points] of [["#fff", [[.08, .3], [.62, .06], [.48, .52]]], ["#cdcdcd", [[.62, .06], [.93, .66], [.48, .52]]], ["#a0a0a0", [[.08, .3], [.48, .52], [.93, .66], [.4, .94]]]]) { c.fillStyle = v; c.beginPath(); points.forEach(([x, y], i) => i ? c.lineTo(x * n, y * n) : c.moveTo(x * n, y * n)); c.closePath(); c.fill(); } },
  chip: (c, n) => { c.fillStyle = "#fff"; c.beginPath(); c.moveTo(n * .2, n * .28); c.lineTo(n * .74, n * .16); c.lineTo(n * .84, n * .66); c.lineTo(n * .38, n * .86); c.closePath(); c.fill(); },
};
const drawn = {}, tinted = new Map();
const canvas = n => { const c = document.createElement("canvas"); c.width = c.height = n; return c; };
const picture = key => {
  if (drawn[key]) return drawn[key];
  if (ART[key]) return drawn[key] = ART[key].image;
  if (!PICTURES[key]) return null;
  const c = canvas(128); PICTURES[key](c.getContext("2d"), 128); return drawn[key] = c;
};
const tint = (key, colour) => {
  const id = key + colour; if (tinted.has(id)) return tinted.get(id);
  const p = picture(key); if (!p) return null;
  const c = document.createElement("canvas"); c.width = p.naturalWidth || p.width; c.height = p.naturalHeight || p.height;
  const g = c.getContext("2d"); g.drawImage(p, 0, 0);
  const rgb = [1, 3, 5].map(i => parseInt(colour.slice(i, i + 2), 16) / 255);
  if (rgb.some(v => v < 1)) { const d = g.getImageData(0, 0, c.width, c.height); for (let i = 0; i < d.data.length; i += 4) for (let j = 0; j < 3; j++) d.data[i + j] *= rgb[j]; g.putImageData(d, 0, 0); }
  tinted.set(id, c); return c;
};

class Burst {
  constructor(scene, name, recipe, at, where, seed) {
    const known = new Set([...Object.keys(RECIPE)]);
    for (const k of Object.keys(recipe)) if (!known.has(k)) throw new Error(`particles "${name}": no such field "${k}". Known: ${[...known].join(", ")}`);
    const r = this.r = { ...RECIPE, ...recipe };
    Object.assign(this, { scene, name, start: at, where, seed });
    const wrong = text => { throw new Error(`particles "${name}": ${text}`); }, number = v => typeof v === "number" && isFinite(v);
    // negative speed flies inwards
    for (const k of ["count", "over", "radius", "width", "height", "angle", "spread", "gravity", "drag", "alpha", "fadeIn", "fadeOut"]) if (!number(r[k])) wrong(`${k} must be a number`);
    for (const k of ["life", "speed", "size", "turn", "spin"]) if (!Array.isArray(r[k]) || r[k].length !== 2 || !r[k].every(number)) wrong(`${k} must be [least, most]`);
    if (!Array.isArray(r.grow) || r.grow.length !== 3 || !r.grow.every(v => number(v) && v >= 0) || !r.grow.some(v => v > 0)) wrong("grow must be [start, quarter, end], not below 0");
    if (!Number.isInteger(r.count) || r.count < 1 || r.count > 2000) wrong("count must be a whole number from 1 to 2000");
    if (r.life[0] <= 0 || r.size[0] < 0 || ["over", "drag", "fadeIn", "fadeOut", "radius", "width", "height"].some(k => r[k] < 0)) wrong("life must be above 0, and size, over, drag, the fades and the shape's sizes not below 0");
    if (r.fadeIn > 1 || r.fadeOut > 1 || r.alpha < 0 || r.alpha > 1) wrong("fadeIn, fadeOut and alpha go from 0 to 1");
    if (!["point", "circle", "ring", "box"].includes(r.shape)) wrong(`no shape "${r.shape}". Known: point, circle, ring, box`);
    if ((r.shape === "circle" || r.shape === "ring") && (recipe.angle != null || recipe.spread != null)) wrong(`from a ${r.shape} they always fly outwards. For one direction use shape "box"`);
    if (r.shape === "box" && recipe.spread != null) wrong('from a box they all fly along "angle". For a spread use shape "point"');
    if (!Array.isArray(r.colours) || !r.colours.length || r.colours.length > 8 || !r.colours.every(c => /^#[0-9a-f]{6}$/i.test(c))) wrong('colours must be 1 to 8 like "#ffcc00"');
    if (!picture(r.picture)) scene.problem(`particle picture "${r.picture}" is not in art.json, art/ or built in (${Object.keys(PICTURES).join(", ")})`);
    const rnd = random(seed), between = ([a, b]) => lerp(a, b, rnd());
    this.bits = Array.from({ length: r.count }, (_, i) => {
      const born = at + (r.over > 0 ? r.over * i / r.count : 0), [ox, oy] = where instanceof Part ? where.centre(born) : where;
      let x = 0, y = 0, angle = (r.angle + (rnd() - .5) * r.spread) * Math.PI / 180;
      if (r.shape === "circle" || r.shape === "ring") { const a = rnd() * 2 * Math.PI, d = (r.shape === "ring" ? 1 : Math.sqrt(rnd())) * r.radius; x = Math.cos(a) * d; y = Math.sin(a) * d; angle = Math.PI / 2 - a; }
      // width lies across the direction they fly in, height along it
      if (r.shape === "box") { angle = r.angle * Math.PI / 180; const across = (rnd() - .5) * r.width, along = (rnd() - .5) * r.height; x = Math.cos(angle) * across + Math.sin(angle) * along; y = Math.cos(angle) * along - Math.sin(angle) * across; }
      const v = between(r.speed);
      return { born, x: ox + x, y: oy - y, vx: Math.sin(angle) * v, vy: -Math.cos(angle) * v, life: between(r.life), size: between(r.size), turn: between(r.turn), spin: between(r.spin), colour: r.colours[Math.floor(rnd() * r.colours.length)] };
    });
    this.end = Math.max(at, ...this.bits.map(b => b.born + b.life));
  }
  alive(t) { return this.bits.filter(b => t >= b.born && t < b.born + b.life).length; }
  draw(c, t) {
    const r = this.r;
    c.globalCompositeOperation = r.light ? "lighter" : "source-over";
    for (const b of this.bits) {
      const age = t - b.born, u = age / b.life; if (age < 0 || u >= 1) continue;
      const k = r.drag, slow = k > 0 ? (1 - Math.exp(-k * age)) / k : age, fall = k > 0 ? (age - slow) / k : age * age / 2;
      const x = b.x + b.vx * slow, y = b.y + b.vy * slow + r.gravity * fall, [g0, g1, g2] = r.grow, size = b.size * (u < .25 ? lerp(g0, g1, u / .25) : lerp(g1, g2, (u - .25) / .75));
      const p = tint(r.picture, b.colour); if (!p) continue;
      c.globalAlpha = r.alpha * Math.min(r.fadeIn > 0 ? clamp(u / r.fadeIn) : 1, r.fadeOut > 0 ? clamp((1 - u) / r.fadeOut) : 1);
      const vy = b.vy * Math.exp(-k * age) + r.gravity * slow, vx = b.vx * Math.exp(-k * age), big = Math.max(p.width, p.height), w = size * p.width / big, h = size * p.height / big;
      c.save(); c.translate(x, y); c.rotate(r.along ? Math.atan2(vy, vx) : (b.turn + b.spin * age) * Math.PI / 180); c.drawImage(p, r.along ? -w : -w / 2, -h / 2, w, h); c.restore();      // Unity too draws a stretched particle behind its place
    }
    c.globalAlpha = 1; c.globalCompositeOperation = "source-over";
  }
}

// ---------------------------------------------------------------- one screen at one moment
class Scene {
  constructor(host, config, choice, width, onTap) {
    this.config = config; this.choice = choice; this.onTap = onTap; this.parts = []; this.bursts = []; this.layers = []; this.drawings = []; this.buttons = []; this.problems = []; this.notes = [];
    [this.w, this.h] = shapeSize(config, choice.shape);
    this.k = width / this.w;
    this.frame = make("div", "screen", host); Object.assign(this.frame.style, { width: width + "px", height: this.h * this.k + "px" });
    this.node = make("div", "stage", this.frame); Object.assign(this.node.style, { width: this.w + "px", height: this.h + "px", transform: `scale(${this.k})`, background: config.background || "#1b2233" });
    try { config.build(this, choice); } catch (e) { this.problem("page.js: " + e.message); console.error(e); }
    if (choice.still) { for (const p of this.parts) { p.tracks = {}; p.sets = []; } this.bursts = []; this.layers = []; }
    if (choice.own) { this.fillIn(choice.own); for (const p of this.parts) p.began = p.range; }
    this.finish();
  }
  problem(text) { if (!this.problems.includes(text)) this.problems.push(text); }
  add(kind, name, o) {
    if (this.parts.some(p => p.name === name)) throw new Error(`two parts are called "${name}"`);
    if (typeof o.x !== "number" || typeof o.y !== "number") throw new Error(`"${name}" needs x and y (its centre)`);
    const p = new Part(this, kind, name, o); this.parts.push(p); return p;
  }
  // ---- parts. o: x, y = centre in design pixels; w, h; in = the part it belongs to (x, y then count from that part's top left); pivot; turn; alpha
  group(name, o) { return this.add("group", name, o); }
  box(name, o) { const p = this.add("box", name, o), s = p.node.style; s.background = o.colour || "#fff"; s.borderRadius = (o.round || 0) + "px"; if (o.line) s.boxShadow = `inset 0 0 0 ${o.line[0]}px ${o.line[1]}`; return p; }
  picture(name, o) {
    o = { picture: name, ...o }; const a = ART[o.picture], sliced = a?.b && o.slice !== false;
    const own = a ? [a.w * (a.u || 1), a.h * (a.u || 1)] : [100, 100];
    if (o.w == null && o.h == null) [o.w, o.h] = own;
    else if (o.w == null) o.w = sliced ? own[0] : o.h * own[0] / own[1]; else if (o.h == null) o.h = sliced ? own[1] : o.w * own[1] / own[0];
    const p = this.add("picture", name, o); p.skin = make("div", "skin", p.node); p.paint(p.shown = o.picture); return p;
  }
  // o.w = the widest it may be: longer text is made smaller, never cut. outline: [px, colour], drop: [px, colour]
  text(name, text, o) {
    o = { size: 48, colour: "#fff", align: "center", ...o, text: String(text) }; o.h ??= o.size * 1.3; const room = o.w; o.w ??= 0;
    const p = this.add("text", name, o), s = p.node.style; p.room = room; p.label = make("span", "", p.node, o.text);
    Object.assign(s, { fontSize: o.size + "px", color: o.colour, justifyContent: { left: "flex-start", right: "flex-end" }[o.align] || "center", whiteSpace: o.wrap ? "normal" : "nowrap", textAlign: o.align });
    if (o.outline) { s.webkitTextStroke = o.outline[0] * 2 + "px " + o.outline[1]; s.paintOrder = "stroke fill"; }
    if (o.drop) s.textShadow = `0 ${o.drop[0]}px 0 ${o.drop[1]}`;
    return p;
  }
  // How wide a text will be.
  width(text, size, outline) { const c = Scene.ruler ??= document.createElement("canvas").getContext("2d"); c.font = `${size}px Game, system-ui, sans-serif`; return c.measureText(text).width + (outline ? outline[0] * 2 : 0); }
  // Pictures and texts beside each other, centred together on x, y. items: { picture, h } or { text, size, colour, outline, drop }. w = the widest it may be.
  row(name, o, items) {
    const gap = o.gap ?? 16, sizes = items.map(i => { if (i.text != null) return this.width(String(i.text), i.size ?? 48, i.outline) + 2; const a = ART[i.picture]; return i.w ?? (a ? i.h * a.w / a.h : i.h); });
    const all = sizes.reduce((a, b) => a + b, 0) + gap * (items.length - 1), k = o.w && all > o.w ? o.w / all : 1, g = this.group(name, { ...o, w: undefined }); let x = -all * k / 2;
    if (k < .7) this.notes.push(`row "${name}" is drawn at ${Math.round(k * 100)}% to fit`);
    g.items = items.map((i, n) => {
      const w = sizes[n] * k, at = { ...i, in: g, x: x + w / 2, y: i.y ?? 0 }; x += w + gap * k;
      if (i.text != null) return this.text(`${name} ${n + 1}`, i.text, { ...at, size: (i.size ?? 48) * k, w: w + 4, outline: i.outline && [i.outline[0] * k, i.outline[1]], drop: i.drop && [i.drop[0] * k, i.drop[1]] });
      return this.picture(`${name} ${n + 1}`, { ...at, w, h: i.h * k });
    });
    return g;
  }
  // go: { state, moment } opens that; or a sentence saying what it does in the game.
  button(part, go) { this.buttons.push({ part, go }); part.node.classList.add("button"); part.node.onclick = e => { e.stopPropagation(); this.onTap?.(go, part.name); }; return part; }
  // ---- motion. props: { x: [from, to], alpha: 1 }  (one number = to). at and seconds in seconds.
  move(part, props, at, seconds, easing = "OutQuad", over) { return this.track(part, props, at, seconds, easing, over, false); }
  loop(part, props, at, seconds, easing = "InOutSine") { return this.track(part, props, at, seconds, easing, undefined, true); }
  track(part, props, at, seconds, easing, over, loop) {
    if (!(part instanceof Part)) throw new Error("move and loop need a part");
    if (!(at >= 0) || !(seconds >= 0)) throw new Error(`"${part.name}": the start and the length must be numbers from 0`);
    if (loop && !(seconds > 0)) throw new Error(`"${part.name}": a loop needs a length`);
    ease(easing, .5, over);
    for (const [prop, v] of Object.entries(props)) {
      if (!(prop in REST) && prop !== "count") throw new Error(`"${part.name}": can't move "${prop}". Possible: ${Object.keys(REST).join(", ")}, count`);
      const [from, to] = Array.isArray(v) ? v : [undefined, v];
      (part.tracks[prop] ??= []).push({ at, seconds, from, to, ease: easing, over, loop }); part.tracks[prop].sort((a, b) => a.at - b.at);
    }
    return at + seconds;
  }
  // Fly by dx, dy over an arc of the given height.
  fly(part, dx, dy, at, seconds, { arc = 200, ease: e = "InQuad" } = {}) { this.move(part, { x: [0, dx], y: [0, dy] }, at, seconds, e); return this.move(part, { lift: [0, arc] }, at, seconds, "Linear"); }
  set(part, change, at) { part.sets.push({ at, ...change }); part.sets.sort((a, b) => a.at - b.at); return part; }
  // where: [x, y], or a part: then each bit starts where that part is at that moment.
  particles(name, recipe, at, where) {
    if (this.bursts.some(b => b.name === name)) throw new Error(`two effects are called "${name}"`);
    if (!(at >= 0) || !(where instanceof Part || Array.isArray(where) && where.length === 2 && where.every(isFinite))) throw new Error(`particles "${name}" need a start time and a place [x, y] or a part`);
    const b = new Burst(this, name, recipe, at, where, (this.config.seed || 1) * 1000 + this.bursts.length * 97); b.above = this.parts.at(-1)?.name; this.bursts.push(b); this.layer(c => b.draw(c, this.now), b.r.light); return at;
  }
  // Free drawing for what parts can't do. f(c, t, scene) must depend on t only: no Math.random, no memory.
  draw(f) { this.layer(c => f(c, this.now, this)); }
  layer(f, light = false) {
    let c = this.node.lastElementChild;
    if (!c || c.tagName !== "CANVAS" || c.classList.contains("light") !== light) {
      c = make("canvas", light ? "paint light" : "paint", this.node); const q = Math.min(1, this.k * (window.devicePixelRatio || 1)); c.width = Math.ceil(this.w * q); c.height = Math.ceil(this.h * q);
      Object.assign(c.style, { width: this.w + "px", height: this.h + "px" }); this.layers.push({ c, g: c.getContext("2d"), q, list: [] });
    }
    this.layers.find(l => l.c === c).list.push(f);
  }
  finish() {
    let end = 0;
    for (const p of this.parts) {
      for (const list of Object.values(p.tracks)) for (const k of list) end = Math.max(end, k.at + (k.loop ? Math.min(k.seconds * 2, 8) : k.seconds));      // light that turns for a minute does not make the page a minute long
      for (const c of p.sets) end = Math.max(end, c.at);
      if (p.kind === "text" && p.room) this.fit(p);
    }
    for (const b of this.bursts) end = Math.max(end, b.end);
    this.end = Math.max(end, this.choice.momentSeconds || 0);
    this.seek(0);
  }
  // Every value the text will show must fit, not only the first.
  fit(p) {
    const texts = [p.o.text, ...p.sets.map(c => c.text).filter(t => t != null)]; if (p.tracks.count) for (const k of p.tracks.count) texts.push(p.number(p.range ? p.range[1] : k.to), p.number(p.range ? p.range[0] : k.from ?? 0));
    let need = 0; const ring = p.o.outline ? p.o.outline[0] * 2 : 0;
    for (const t of texts) { p.label.textContent = t; need = Math.max(need, p.o.wrap ? 0 : p.label.offsetWidth + ring); }
    p.label.textContent = p.o.text;
    if (need > p.room) { p.fitted = p.o.size * p.room / need; p.node.style.fontSize = p.fitted + "px"; if (p.fitted < p.o.size * .7) this.notes.push(`text "${p.name}" is drawn at ${Math.round(p.fitted / p.o.size * 100)}% to fit its longest value`); }
  }
  seek(t) {
    this.now = t; for (const p of this.parts) p.show(t);
    for (const l of this.layers) { l.g.setTransform(1, 0, 0, 1, 0, 0); l.g.clearRect(0, 0, l.c.width, l.c.height); l.g.setTransform(l.q, 0, 0, l.q, 0, 0); for (const f of l.list) f(l.g, t); }
  }
  remove() { this.frame.remove(); }

  // Whether the person sees anything of a part, everything it belongs to included.
  visible(p, t, only) { for (let q = p; q; q = q.o.in) if (only !== "scale" && q.at("alpha", t) < .02 || Math.abs(q.at("scale", t)) < .02) return false; return true; }

  // ---- what is wrong, found without looking
  check() {
    const bad = [...this.problems], notes = [...this.notes]; let particles = 0;
    for (const p of this.parts) for (const [prop, list] of Object.entries(p.tracks)) for (const k of list) {
      if (prop === "lift" || prop === "count" || k.from === undefined || k === list[0] || k.at <= 0) continue;
      const before = p.moved(prop, k.at - 1e-6), size = { x: 4, y: 4, turn: 3 }[prop] || .04;
      if (Math.abs(before - k.from) > size && (prop === "alpha" ? this.visible(p, k.at - 1e-6, "scale") : this.visible(p, k.at - 1e-6))) bad.push(`"${p.name}" jumps at ${round(k.at)} s: ${prop} is ${round(before)}, the next move starts it at ${round(k.from)}`);
    }
    for (const p of this.parts) { const cut = Object.values(p.tracks).flat().find(k => k.loop && k.seconds < .2); if (cut) notes.push(`"${p.name}" loops every ${round(cut.seconds * 2)} s, which reads as shaking`); }
    this.seek(this.end); for (const p of this.parts) p.node.style.visibility = this.visible(p, this.end) ? "" : "hidden";      // what is not seen covers nothing in this check
    this.node.classList.add("checking");      // a text can lie over a button too, as in Unity
    const at = this.node.getBoundingClientRect(), least = this.config.leastTap ?? 100;
    for (const { part } of this.buttons) {
      const r = part.node.getBoundingClientRect(), w = r.width / this.k, h = r.height / this.k, x = r.left + r.width / 2, y = r.top + r.height / 2;
      if (!this.visible(part, this.end)) continue;
      if (r.left < at.left - 1 || r.right > at.right + 1 || r.top < at.top - 1 || r.bottom > at.bottom + 1) bad.push(`button "${part.name}" is partly off the screen`);
      if (Math.min(w, h) < least) notes.push(`button "${part.name}" is ${Math.round(w)} x ${Math.round(h)}, small to tap (least ${least})`);
      this.frame.scrollIntoView({ block: "nearest" }); const q = part.node.getBoundingClientRect(), hit = document.elementFromPoint(q.left + q.width / 2, q.top + q.height / 2), top = hit?.closest?.(".part.button");
      if (hit && top !== part.node) bad.push(`button "${part.name}" is covered by "${hit.closest(".part")?.dataset.name || hit.className}"`);
    }
    this.node.classList.remove("checking");
    // Texts: on the screen, inside what they belong to, and not half under something.
    const box = p => (p.kind === "text" ? p.label : p.node).getBoundingClientRect(), seen = p => { for (let q = p; q; q = q.o.in) if (q.at("alpha", this.end) < .3) return false; return p.at("scale", this.end) > .05; };
    const inside = (a, b, e = 4 * this.k) => a.left >= b.left - e && a.right <= b.right + e && a.top >= b.top - e && a.bottom <= b.bottom + e, within = (p, q) => { for (let o = p.o.in; o; o = o.o.in) if (o === q) return true; return false; };
    this.parts.forEach(p => {
      if (p.kind === "group" || p.o.extra || !seen(p)) return;
      const r = box(p); let home = p.o.in; while (home && !(home.w > 0 && home.h > 0)) home = home.o.in;
      if (home && !inside(r, home.node.getBoundingClientRect())) notes.push(`${p.kind} "${p.name}" sticks out of "${home.name}"`);
      if (p.kind !== "text") return;
      if (!inside(r, at)) bad.push(`text "${p.name}" is partly off the screen`);
      for (const q of this.parts) {      // everything drawn after it, whenever it was made
        if (q === p || q.kind === "group" || !(p.node.compareDocumentPosition(q.node) & 4) || within(q, p) || !seen(q)) continue;
        const c = box(q), wide = Math.min(r.right, c.right) - Math.max(r.left, c.left), high = Math.min(r.bottom, c.bottom) - Math.max(r.top, c.top), room = r.height * .18;      // a text's box is taller than its letters
        if (wide > 4 * this.k && high > room) notes.push(`text "${p.name}" is ${inside(r, c) ? "" : "partly "}covered by "${q.name}"`);
      }
    });
    if (this.config.longest && this.end > this.config.longest + .005) bad.push(`it takes ${round(this.end)} s, longer than ${this.config.longest} s`);
    if (this.bursts.length) { let peak = 0, when = 0; for (let t = 0; t <= this.end; t += .02) { const n = this.bursts.reduce((s, b) => s + b.alive(t), 0); if (n > peak) { peak = n; when = t; } } const most = this.config.mostParticles ?? 300; if (peak > most) bad.push(`${peak} particles alive at ${round(when)} s (limit ${most})`); particles = peak; }
    return { bad, notes, particles, seconds: round(this.end), ...this.ruleCheck?.() };
  }
  // The exact numbers for Unity.
  numbers() {
    const clean = o => Object.fromEntries(Object.entries(o).filter(([, v]) => v !== undefined));
    return {
      screen: { w: this.w, h: this.h }, seconds: round(this.end, 3),
      font: typeof window.PREVIEW_FONT === "string" ? window.PREVIEW_FONT : undefined, background: this.config.background,
      parts: this.parts.filter(p => !p.o.extra).map(p => {
        const { in: home, picture, x, y, w, h, size, outline, drop, line, colour, ...more } = p.o, go = this.buttons.find(b => b.part === p)?.go, edge = v => v && { units: round(v[0]), colour: hex(v[1]) };
        const width = p.kind === "text" && !p.w ? Math.ceil(p.label.offsetWidth) : p.w;      // a text without a widest size: as wide as it is
        return clean({ name: p.name, kind: p.kind, in: home?.name, x: round(x + (p.w ? 0 : p.o.align === "left" ? width / 2 : p.o.align === "right" ? -width / 2 : 0) * (p.kind === "text")), y: round(y), w: round(width), h: round(p.h), whole_screen: !home && p.w >= this.w - 1 && p.h >= this.h - 1 || undefined,
          picture, file: picture && fileOf(picture), size: size && round(p.fitted ?? size), colour: p.kind === "box" || p.kind === "text" ? hex(colour || "#fff") : undefined, outline: edge(outline), drop: edge(drop), line: edge(line), ...more, widest: p.room, button: go && (typeof go === "string" ? { does: go } : go) });
      }),
      moves: this.parts.filter(p => !p.o.extra).flatMap(p => Object.entries(p.tracks).flatMap(([prop, list]) => list.map(k => clean({ part: p.name, property: prop, from: k.from, to: k.to, at: round(k.at, 3), seconds: round(k.seconds, 3), ease: k.ease, overshoot: k.over, loop: k.loop || undefined })))).sort((a, b) => a.at - b.at),
      changes: this.parts.filter(p => !p.o.extra).flatMap(p => p.sets.map(c => clean({ part: p.name, ...c, file: c.picture && fileOf(c.picture) }))).sort((a, b) => a.at - b.at),
      effects: this.effects(), library: this.used && [...this.used],
      drawings: this.layers.length && this.layers.some(l => l.list.length) && this.usesDraw ? "this version also uses free drawing: read page.js" : undefined,
    };
  }
}
// The part an effect starts at, so that it stays with it on every screen shape: how far from that part's middle, at that moment.
Scene.prototype.beside = function (b) {
  let best, far = 1e9; for (const p of this.parts) if (!p.o.extra && p.w) { const [x, y] = p.centre(b.start), d = Math.hypot(x - b.where[0], y - b.where[1]); if (d <= far && d < Math.max(p.w, p.h)) { far = d; best = p; } }
  if (!best) return {}; const [x, y] = best.centre(b.start); return { near: best.name, dx: round(b.where[0] - x), dy: round(b.where[1] - y) };
};
// The same effect started eight times is one effect with eight starts.
Scene.prototype.effects = function () {
  const found = new Map();
  for (const b of this.bursts) {
    const follows = b.where instanceof Part, key = JSON.stringify([b.r, follows]), start = { at: round(b.start, 3), ...(follows ? { part: b.where.name } : { x: round(b.where[0]), y: round(b.where[1]), ...this.beside(b) }), above: b.above, seed: b.seed };
    if (found.has(key)) found.get(key).starts.push(start); else found.set(key, { name: b.name, starts: [start], follows, ...b.r, file: fileOf(b.r.picture) });
  }
  return [...found.values()];
};
const plainDraw = Scene.prototype.draw; Scene.prototype.draw = function (f) { this.usesDraw = true; plainDraw.call(this, f); };

// The canvas a screen shape gives, worked out as Unity's Canvas Scaler does ("Match Width Or Height").
function shapeSize(config, id) {
  const [w, h] = config.size, shape = config.shapes.find(s => s.id === id) || config.shapes[0];
  if (!shape.of) return [w, h];
  const [sw, sh] = shape.of, m = config.match ?? 0, k = (sw / w) ** (1 - m) * (sh / h) ** m;
  return [Math.round(sw / k), Math.round(sh / k)];
}

// ---------------------------------------------------------------- the page
window.Preview = {
  ease, lerp, clamp, random, Scene, Part, REST,
  async start(config) {
    config = { versions: [{ id: "A", name: "Version A" }], states: [{ id: "normal", name: "Normal" }], moments: [{ id: "open", name: "Open" }], round: 1, code: "PREVIEW", size: [1080, 1920], ...config };
    const wide = config.size[0] > config.size[1], usual = [{ id: "tall", name: "Tall phone", of: [1080, 2640] }, { id: "tablet", name: "Tablet", of: [1536, 2048] }].map(i => wide ? { ...i, of: [...i.of].reverse() } : i);      // every screen is looked at on both, unless the page says shapes: []
    config.shapes = [{ id: "design", name: "Design size" }, ...(config.shapes || usual)];
    for (const list of ["versions", "states", "moments", "shapes"]) if (!config[list].length || config[list].some(i => !i.id)) return fail(`${list} is empty, or one has no id`);
    for (const list of ["versions", "states", "moments", "shapes"]) if (new Set(config[list].map(i => i.id)).size !== config[list].length) return fail(`${list}: two have the same id`);
    await Promise.all(Object.values(ART).map(a => new Promise(r => { a.image = new Image(); a.image.onload = a.image.onerror = r; a.image.src = a.src; })));
    if (window.PREVIEW_FONT) await document.fonts.load("40px Game", "Aa0");
    document.title = config.title || "Preview";
    const q = new URLSearchParams(location.search);
    try { if (["info", "check", "numbers", "pictures", "chains", "play"].some(k => q.has(k))) answer(config, q); else if (q.has("sheet")) sheet(config, q); else page(config, q); } catch (e) { fail(e.message); throw e; }
  },
};
const fail = text => { make("pre", "fail", document.body, text); };
const pick = (config, q) => { const c = {}; for (const [key, list] of [["version", "versions"], ["state", "states"], ["moment", "moments"], ["shape", "shapes"]]) { const id = q.get(key) || config[list][0].id, item = config[list].find(i => i.id === id); if (!item) throw new Error(`no ${key} "${id}". There are: ${config[list].map(i => i.id).join(", ")}`); c[key] = id; if (key === "moment") c.momentSeconds = item.seconds; } return c; };

function answer(config, q) {
  let result;
  const host = make("div", "", document.body), run = (choice, f) => { const s = new Scene(host, config, choice, 400), r = f(s); s.remove(); return r; };
  if (q.has("info")) result = { title: config.title, code: config.code, round: config.round, size: config.size, ...Object.fromEntries(["versions", "states", "moments"].map(k => [k, config[k].map(i => i.id)])), shapes: Object.fromEntries(config.shapes.map(s => [s.id, shapeSize(config, s.id)])), ...run(pick(config, q), s => ({ seconds: s.end, problems: s.problems })) };
  else if (q.has("play")) result = Preview.explore(config);
  // One chain per version, from its first state and the moment asked for.
  else if (q.has("chains")) result = { code: config.code, round: config.round, about: config.about || "", versions: Object.fromEntries(config.versions.map(v => [v.id, { name: v.name || "", does: v.story || v.name || "", ...(v.from ? { from: v.from } : {}), ...run({ ...pick(config, q), version: v.id }, s => s.recorded()) }])) };
  else if (q.has("pictures")) result = run(pick(config, q), s => Object.fromEntries(s.bursts.map(b => b.r.picture).filter(k => picture(k)).map(k => { const p = picture(k), c = document.createElement("canvas"); c.width = p.naturalWidth || p.width; c.height = p.naturalHeight || p.height; c.getContext("2d").drawImage(p, 0, 0); return [k, c.toDataURL("image/png")]; })));
  else if (q.has("numbers")) result = run(pick(config, q), s => ({ code: `${config.code}-${s.choice.version} round ${config.round}`, prefix: `${config.code}-${s.choice.version}` + (config.states.length > 1 ? "-" + s.choice.state : ""), ...s.choice, momentSeconds: undefined, ...s.numbers() }));
  else { result = []; const only = (list, key) => q.has(key) ? list.filter(i => i.id === pick(config, q)[key]) : list; for (const v of only(config.versions, "version")) for (const st of only(config.states, "state")) for (const m of only(config.moments, "moment")) for (const sh of only(config.shapes, "shape")) result.push({ version: v.id, state: st.id, moment: m.id, kind: m.same || m.id, shape: sh.id, ...run({ version: v.id, state: st.id, moment: m.id, shape: sh.id, momentSeconds: m.seconds }, s => s.check()) }); }
  host.remove(); make("pre", "", document.body, JSON.stringify(result)).id = "answer";
}

// One picture with a row per version (or state) and a column per time. &crop=x0,y0,x1,y1 shows only that part, enlarged.
function sheet(config, q) {
  document.body.className = "sheet"; const width = +q.get("width") || 260, times = (q.get("t") || "end").split(","), crop = q.get("crop")?.split(",").map(Number);
  const versions = (q.get("versions") || pick(config, q).version).split(","), states = (q.get("states") || pick(config, q).state).split(","), columns = +q.get("columns") || 99;
  const cells = versions.map(v => states.flatMap(s => times.map(t => [v, s, t]))), lines = times.length === 1 ? cells : versions.flatMap(v => states.map(s => times.map(t => [v, s, t])));
  for (const line of lines) for (let i = 0; i < line.length; i += columns) {
    const row = make("div", "row", document.body);
    for (const [version, state, time] of line.slice(i, i + columns)) {
      const p = new URLSearchParams(q); p.set("version", version); p.set("state", state);
      const cell = make("div", q.has("plain") ? "cell plain" : "cell", row), choice = pick(config, p), full = shapeSize(config, choice.shape), k = crop ? width / (crop[2] - crop[0]) : width / full[0], view = make("div", "view", cell);
      Object.assign(view.style, { width: width + "px", height: (crop ? (crop[3] - crop[1]) * k : full[1] * k) + "px" });
      const s = new Scene(view, config, choice, full[0] * k); if (crop) Object.assign(s.frame.style, { marginLeft: -crop[0] * k + "px", marginTop: -crop[1] * k + "px" });
      const t = time === "end" ? s.end : +time; s.seek(t);
      if (!q.has("plain")) make("div", "tag", cell, `${version}${config.states.length > 1 ? " · " + state : ""} · ${round(t)} s`);
      for (const text of s.problems) make("div", "tag bad", cell, text);
    }
  }
}

function page(config, q) {
  const store = `preview:${config.code}:${config.round}`; let saved = {}; try { saved = JSON.parse(localStorage.getItem(store)) || {}; } catch { }
  const keep = () => { try { localStorage.setItem(store, JSON.stringify(saved)); } catch { } write(); };
  const choice = pick(config, q); let scene, tiles = [], t = 0, speed = 1, playing = true, last = 0, rest = 0;
  const wrap = make("div", "wrap", document.body), head = make("header", "", wrap); make("h1", "", head, config.title); if (config.lead) make("p", "", head, config.lead);
  const lab = make("div", "lab", wrap), left = make("div", "left", lab), host = make("div", "", left), side = make("div", "side", lab);

  const bar = make("div", "line", left), play = make("button", "main", bar, "Replay"), hold = make("button", "", bar, "Pause"), slow = make("button", "", bar, "Slow motion"), clock = make("span", "clock", bar);
  const scrub = make("input", "scrub", left); Object.assign(scrub, { type: "range", min: 0, max: 1000, value: 0 }); scrub.setAttribute("aria-label", "Time");
  const said = make("div", "said", left); said.setAttribute("role", "status");
  play.onclick = () => { t = 0; rest = 0; playing = true; marks(); }; hold.onclick = () => { playing = !playing; marks(); }; slow.onclick = () => { speed = speed === 1 ? .2 : 1; marks(); };
  scrub.oninput = () => { playing = false; t = scrub.value / 1000 * scene.end; show(); marks(); };
  const marks = () => { hold.textContent = playing ? "Pause" : "Go on"; slow.setAttribute("aria-pressed", speed !== 1); };

  const groups = {};
  const choose = (title, key, list) => { if (list.length < 2) return; const box = make("section", "", side); make("h2", "", box, title); const line = make("div", "line", box); groups[key] = list.map(i => { const b = make("button", "", line, (key === "version" ? i.id + "  " : "") + (i.name || i.id)); b.onclick = () => open({ [key]: i.id }); return [i.id, b]; }); if (key === "version") story = make("p", "story", box); };
  let story; choose("Versions", "version", config.versions); choose("State", "state", config.states); choose("Moment", "moment", config.moments); choose("Screen shape", "shape", config.shapes);

  let live, ended;
  if (config.logic) {
    const box = make("section", "", side); make("h2", "", box, "Play it with its real logic"); const line = make("div", "line", box), log = make("p", "story", box);
    for (const one of config.logic) make("button", "", line, one.name).onclick = () => {
      log.textContent = ""; let state; const say = text => { log.textContent = [...log.textContent.split(" · ").filter(Boolean), text].slice(-6).join(" · "); };
      try {
        const show = (st, moment, done) => { state = st; ended = done; scene?.counted(); open({ state: st, moment: moment ?? config.moments[0].id, still: moment === null, own: live.own }, true); };
        live = Preview.screen(config, { show, play: (moment, done) => show(state, moment, done), value: () => { if (scene) { scene.fillIn(live.own); scene.seek(Math.min(t, scene.end)); } } });
        one.run(live.view, Preview.classes(), say);
      } catch (e) { say("ERROR " + e.message); throw e; }
    };
  }

  const rate = make("section", "rate", side); make("h2", "", rate, "Your answer");
  const table = make("div", "votes", rate);
  for (const v of config.versions) {
    const mine = saved[v.id] ||= {}, line = make("div", "vote", table); make("b", "", line, v.id);
    const stars = make("span", "stars", line), all = [1, 2, 3, 4, 5].map(n => { const b = make("button", "", stars, "★"); b.setAttribute("aria-label", `${v.id}: ${n} of 5`); b.onclick = () => { mine.stars = mine.stars === n ? 0 : n; paint(); keep(); }; return b; });
    const chosen = make("button", "take", line, "Pick"); chosen.onclick = () => { mine.pick = !mine.pick; paint(); keep(); };
    const note = make("input", "", line); note.placeholder = "What to change"; note.value = mine.note || ""; note.setAttribute("aria-label", `Note on ${v.id}`); note.oninput = () => { mine.note = note.value; keep(); };
    const paint = () => { all.forEach((b, i) => b.classList.toggle("on", i < (mine.stars || 0))); chosen.setAttribute("aria-pressed", !!mine.pick); }; paint();
  }
  const text = make("div", "answer", rate), copy = make("button", "main", rate, "Copy answer"); make("p", "small", rate, "Paste it in the chat. Your answers stay in this browser.");
  copy.onclick = async () => { try { await navigator.clipboard.writeText(text.textContent); copy.textContent = "Copied"; } catch { const r = document.createRange(); r.selectNodeContents(text); getSelection().removeAllRanges(); getSelection().addRange(r); copy.textContent = "Selected: press Ctrl+C"; } setTimeout(() => copy.textContent = "Copy answer", 1800); };
  function write() { const lines = config.versions.map(v => [v, saved[v.id] || {}]).filter(([, m]) => m.stars || m.note || m.pick).map(([v, m]) => `${v.id}: ${[m.pick && "PICK", m.stars && m.stars + "/5", m.note].filter(Boolean).join(", ")}`); text.textContent = `${config.code} round ${config.round}\n` + (lines.join("\n") || "(nothing rated yet)"); }

  const many = config.versions.length > 1 && make("section", "", wrap); let grid;
  if (many) { make("h2", "", many, "All versions, side by side"); grid = make("div", "tiles", many); }

  function open(change, byLogic) {
    if (!byLogic) { live = ended = null; Object.assign(choice, { still: false, own: undefined }); }
    Object.assign(choice, change); choice.momentSeconds = config.moments.find(m => m.id === choice.moment).seconds;
    scene?.remove(); const full = shapeSize(config, choice.shape), width = Math.min(host.clientWidth || 400, (innerHeight - 230) * full[0] / full[1], 460);
    scene = new Scene(host, config, choice, Math.max(220, width), (go, name) => { if (live) { said.textContent = `tapped ${name}`; live.tap(name); } else if (go && typeof go === "object") { said.textContent = ""; open(go); } else said.textContent = `${name}: ${go || "does nothing yet"}`; });
    for (const p of scene.problems) make("div", "bad", scene.frame, p);
    for (const [key, list] of Object.entries(groups)) for (const [id, b] of list) b.setAttribute("aria-pressed", id === choice[key]);
    if (story) story.textContent = config.versions.find(v => v.id === choice.version).story || "";
    if (many) { tiles.forEach(s => s.remove()); grid.textContent = ""; tiles = config.versions.map(v => { const f = make("figure", "", grid), s = new Scene(f, config, { ...choice, version: v.id }, config.tile || 210); make("figcaption", "", f, `${v.id}  ${v.name || ""}`); f.onclick = () => { open({ version: v.id }); scrollTo({ top: 0, behavior: "smooth" }); }; return s; }); }
    t = 0; rest = 0; playing = true; marks(); show(); dispatchEvent(new Event("marks-paint"));
  }
  // For marks.js: what a mark must remember to show the same moment again.
  window.PREVIEW_MARKS = { screen: () => scene.frame, size: () => [scene.w, scene.h], pause: () => { playing = false; marks(); }, state: () => ({ version: choice.version, state: choice.state, moment: choice.moment, shape: choice.shape, t: round(Math.min(t, scene.end)) }),
    restore: it => { const { version, state, moment, shape } = it, change = Object.fromEntries(Object.entries({ version, state, moment, shape }).filter(([k, v]) => config[k + "s"].some(i => i.id === v))); open(change); playing = false; t = it.t ?? 0; show(); marks(); }, answer: () => /nothing rated/.test(text.textContent) ? "" : text.textContent };
  const longest = () => Math.max(scene.end, ...tiles.map(s => s.end));
  function show() { scene.seek(Math.min(t, scene.end)); for (const s of tiles) s.seek(Math.min(t, s.end)); clock.textContent = Math.min(t, scene.end).toFixed(2) + " / " + scene.end.toFixed(2) + " s"; if (document.activeElement !== scrub || playing) scrub.value = scene.end ? Math.min(t, scene.end) / scene.end * 1000 : 1000; }
  const loops = () => scene.parts.some(p => Object.values(p.tracks).flat().some(k => k.loop));
  function tick(now) {
    const step = Math.min(.05, (now - last) / 1000); last = now;
    if (playing) { t += step * speed; if (ended && t >= scene.end) { const done = ended; ended = null; done(); requestAnimationFrame(tick); return; } if (t < longest() + .1 || loops()) { if (loops()) { scene.seek(t); for (const s of tiles) s.seek(t); clock.textContent = t.toFixed(2) + " s"; } else show(); } else if (!live && config.repeat !== false && (rest += step) > 1.2) { t = 0; rest = 0; } }
    requestAnimationFrame(tick);
  }
  write(); open({}); if (q.has("t")) { playing = false; t = +q.get("t"); show(); marks(); } requestAnimationFrame(n => { last = n; tick(n); });
  addEventListener("keydown", e => { if (e.target.tagName === "INPUT" && e.target.type === "text") return; if (e.key === " ") { e.preventDefault(); hold.click(); } if (e.key === "r") play.click(); });
}
})();

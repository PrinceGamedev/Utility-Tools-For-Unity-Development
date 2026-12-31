// The written rules (teams/design: motion/effects.md, motion/motion.md, ui/layout.md) that can be measured, tested on every version before a person sees it.
// Each finding names its rule. One that the person asked for is allowed with their words: asked: { shine: "add a shine to the ticket" } in Preview.start.
(() => {
"use strict";
const { Scene, REST } = Preview, ART = window.PREVIEW_ART || {}, px = v => Math.round(v * 10) / 10;
const RULES = {
  shine: "no shine sweeps unless asked (motion.md)", ring: "no growing rings: they read as ripples and as cheap (effects.md)", starburst: "no starbursts for an impact (effects.md)",
  outline: "no stars with an outline, light looks like real light (effects.md)", soft: "each particle fades in and out, nothing pops in or is cut off (effects.md)", edge: "light fades to nothing before its own edge, or a square shows (effects.md)",
  burns: "adding light to a bright background burns it white: use normal alpha (effects.md)", cover: "an effect never hides a number or text (effects.md)", parked: "light moves with the thing it comes from (effects.md)",
  whole: "the entrance goes part by part, the whole screen never scales in (motion.md)", face: "faces and photos are squashed 7% at most (motion.md)", bounce: "a bounce is one soft hop (motion.md)",
  moving: "nothing keeps moving after it lands unless asked (motion.md)", long: "an entrance takes under 1.5 s (motion.md)", centre: "centred as one piece, one row = one centre line (layout.md)", gaps: "rows keep even gaps (layout.md)" };
const LIGHT = /glow|light|rays?(?![a-z])|halo|shine|beam/i, SHINE = /shine|sweep|gloss/i;

// ---- pictures, looked at once
const looked = {};
const pixels = key => {
  if (key in looked) return looked[key];
  const image = ART[key]?.image; if (!image?.naturalWidth) return looked[key] = null;
  const k = Math.min(1, 96 / Math.max(image.naturalWidth, image.naturalHeight)), w = Math.max(3, Math.round(image.naturalWidth * k)), h = Math.max(3, Math.round(image.naturalHeight * k)), c = document.createElement("canvas"); c.width = w; c.height = h;
  const g = c.getContext("2d"); g.drawImage(image, 0, 0, w, h); const d = g.getImageData(0, 0, w, h).data, a = (x, y) => x < 0 || y < 0 || x >= w || y >= h ? 0 : d[(y * w + x) * 4 + 3], bright = (x, y) => { const i = (y * w + x) * 4; return (d[i] * .3 + d[i + 1] * .59 + d[i + 2] * .11) / 255; };
  let edge = 0, rim = 0, rims = 0, core = 0, cores = 0, all = 0, solid = 0;
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
    const v = a(x, y); if (x === 0 || y === 0 || x === w - 1 || y === h - 1) edge = Math.max(edge, v);
    if (v < 200) continue; all += bright(x, y); solid++;
    let near = 9; for (const r of [1, 2, 3, 4, 6]) if ([[r, 0], [-r, 0], [0, r], [0, -r]].some(([p, q]) => a(x + p, y + q) < 90)) { near = r; break; }
    if (near <= 2) { rim += bright(x, y); rims++; } else if (near >= 6) { core += bright(x, y); cores++; }
  }
  return looked[key] = { edge: edge / 255, bright: solid ? all / solid : 0, solid: solid / (w * h), outlined: rims > 8 && cores > 8 && core / cores - rim / rims > .22 };
};
const brightness = colour => { const m = /^#([0-9a-f]{2})([0-9a-f]{2})([0-9a-f]{2})/i.exec(colour || ""); return m ? (parseInt(m[1], 16) * .3 + parseInt(m[2], 16) * .59 + parseInt(m[3], 16) * .11) / 255 : null; };

// ---- where things are, in design pixels, at one moment. Of a text only its capitals count: that is what the eye centres.
const boxOf = (s, p) => {
  const at = s.node.getBoundingClientRect(), r = (p.kind === "text" ? p.label : p.node).getBoundingClientRect(), k = s.k; let top = (r.top - at.top) / k, high = r.height / k;
  if (p.kind === "text" && !p.o.wrap) {
    const c = boxOf.ruler ??= document.createElement("canvas").getContext("2d"), size = p.fitted ?? p.o.size, grown = high / (size * 1.15); c.font = `${size}px Game, system-ui, sans-serif`;
    const m = c.measureText("H"), up = m.fontBoundingBoxAscent, down = m.fontBoundingBoxDescent, cap = m.actualBoundingBoxAscent, base = top + high / 2 + (up - down) / 2 * grown; top = base - cap * grown; high = cap * grown;
  }
  return { x: (r.left - at.left) / k, y: top, w: r.width / k, h: high };
};
const join = boxes => { const x = Math.min(...boxes.map(b => b.x)), y = Math.min(...boxes.map(b => b.y)); return { x, y, w: Math.max(...boxes.map(b => b.x + b.w)) - x, h: Math.max(...boxes.map(b => b.y + b.h)) - y }; };
const middle = b => [b.x + b.w / 2, b.y + b.h / 2];

Scene.prototype.ruleCheck = function () {
  const found = [], tell = (rule, text) => { if (!this.config.asked?.[rule]) found.push({ rule, text: `${text}. Rule: ${RULES[rule]}` }); }, end = this.end, calls = this.calls || [];
  const moved = (p, prop) => p.tracks[prop] || [], grows = p => moved(p, "scale").some(k => k.to > (k.from ?? 1) * 1.15), leaves = p => moved(p, "alpha").some(k => k.to < .05);
  const range = (p, prop) => { let lo = 1e9, hi = -1e9; for (let t = 0; t <= end + .001; t += Math.max(.02, end / 60)) { const v = p.at(prop, t); lo = Math.min(lo, v); hi = Math.max(hi, v); } return [lo, hi]; };

  // light and particles
  for (const p of this.parts) {
    const word = p.name + " " + (p.kind === "picture" ? p.o.picture : ""), anything = Object.keys(p.tracks).length;
    if (SHINE.test(word) && anything) tell("shine", `"${p.name}" runs over something`);
    if (grows(p) && leaves(p) && (p.kind === "box" && p.o.line && (p.o.round || 0) >= Math.min(p.w, p.h) * .45 || /ring|ripple|shock|wave/i.test(word))) tell("ring", `"${p.name}" grows and fades`);
    if (p.kind === "picture" && LIGHT.test(word) && (pixels(p.o.picture)?.edge ?? 0) > .06) tell("edge", `the picture of "${p.name}" is not clear at its edge`);
    if (p.kind === "picture" && LIGHT.test(word) && !p.o.in && !["x", "y", "lift"].some(k => p.tracks[k])) {
      const owner = this.parts.find((q, i) => i > this.parts.indexOf(p) && !q.o.in && q.kind !== "text" && Math.abs(q.o.x - p.o.x) < p.w * .25 && Math.abs(q.o.y - p.o.y) < p.h * .25 && q.w < p.w * 1.3 && ["x", "y", "lift"].some(k => q.tracks[k] && range(q, k)[1] - range(q, k)[0] > 6 && Math.abs(q.at(k, end) - 0) < 2));
      if (owner && p.at("alpha", 0) > .1) tell("parked", `"${p.name}" stays while "${owner.name}" moves in front of it`);
    }
    if (/face|photo|portrait|avatar/i.test(word)) for (const k of ["scaleX", "scaleY"]) if (p.tracks[k]) { const [lo, hi] = range(p, k); if (lo < .925 || hi > 1.075) tell("face", `"${p.name}" is squashed to ${Math.round((Math.abs(1 - lo) > Math.abs(hi - 1) ? lo : hi) * 100)}%`); }
  }
  for (const c of calls) {
    if (c.kind === "move" && /^Out(Bounce|Elastic)$/.test(c.own.ease)) tell("bounce", `"${c.on?.name}" uses ${c.own.ease}, several hops`);
    if (c.kind === "move" && c.own.loop) tell("moving", `"${c.on?.name}" moves without end`);
    if (c.kind !== "particles") continue;
    const r = c.own, round = (r.shape ?? "point") !== "box" && (r.spread ?? 360) >= 300 && (r.over ?? 0) < .05, key = r.picture ?? "dot", grow = r.grow ?? [.6, 1, 1], drawn = !ART[key];
    if (round && /star|burst|(^|[_\s-])rays?([_\s-]|$)/i.test(key)) tell("starburst", `"${key}" flies out in all directions at once at ${px(c.at)} s`);
    if ((r.fadeOut ?? .5) < .05 && grow[2] > .3) tell("soft", `the "${key}" particles at ${px(c.at)} s are cut off at the end`);
    if ((r.fadeIn ?? .15) < .02 && grow[0] > .8 && drawn && !/chip|wedge/.test(key)) tell("soft", `the "${key}" particles at ${px(c.at)} s pop in at full size`);
  }
  for (const b of this.bursts) {
    const key = b.r.picture, seen = pixels(key); if (seen?.outlined) tell("outline", `"${key}" has a dark outline`); if (seen && b.r.light && seen.edge > .06) tell("edge", `the particle picture "${key}" is not clear at its edge`);
    const upTo = b.above ? this.parts.findIndex(p => p.name === b.above) : -1, start = b.where instanceof Preview.Part ? b.where.centre(b.start) : b.where;
    if (b.r.light) {
      const under = this.parts.slice(0, upTo + 1).filter(p => ["box", "picture"].includes(p.kind) && this.visible(p, b.start) && (([x, y]) => Math.abs(x - start[0]) < p.w / 2 && Math.abs(y - start[1]) < p.h / 2)(p.centre(b.start))).at(-1);
      const light = under ? under.kind === "box" ? brightness(under.o.colour || "#ffffff") : (q => q && q.solid > .4 ? q.bright : null)(pixels(under.o.picture)) : brightness(this.config.background); if (light > .78) tell("burns", `the light of "${b.name}" is added to ${under ? `"${under.name}"` : "the background"}, which is bright`);
    }
    for (const p of this.parts.slice(0, upTo + 1).filter(p => p.kind === "text")) {
      const w = p.label.offsetWidth, h = p.h * .7; let worst = 0, times = 0;
      for (let t = b.start; t < b.end; t += .05) {
        if (!this.visible(p, t)) continue; const [cx, cy] = p.centre(t); let area = 0;
        for (const q of b.bits) { const age = t - q.born, u = age / q.life; if (age < 0 || u >= 1) continue; const slow = b.r.drag > 0 ? (1 - Math.exp(-b.r.drag * age)) / b.r.drag : age, x = q.x + q.vx * slow, y = q.y + q.vy * slow + b.r.gravity * age * age / 2, fade = b.r.alpha * Math.min(1, b.r.fadeIn ? u / b.r.fadeIn : 1, b.r.fadeOut ? (1 - u) / b.r.fadeOut : 1); if (Math.abs(x - cx) < w / 2 && Math.abs(y - cy) < h / 2) area += Math.min(q.size, w) * Math.min(q.size, h) * .45 * fade; }
        if (area > w * h * .4) { times++; worst = Math.max(worst, area / (w * h)); }
      }
      if (times > 2) tell("cover", `"${b.name}" hides the text "${p.name}" for ${px(times * .05)} s`);
    }
  }
  // the entrance
  if (/^(open|enter|appear|show)/i.test(this.choice.moment)) {
    const covers = p => p.w >= this.w * .95 && p.h >= this.h * .85, whole = p => covers(p) || p.kind === "group" && this.parts.some(q => { for (let o = q.o.in; o; o = o.o.in) if (o === p) return covers(q); return false; });
    for (const p of this.parts) if (!p.o.in && moved(p, "scale").some(k => (k.from ?? 1) < .97) && whole(p)) tell("whole", `"${p.name}" scales in with everything on it`);
    const last = Math.max(0, ...this.parts.flatMap(p => Object.values(p.tracks).flat().filter(k => !k.loop).map(k => k.at + k.seconds))); if (!this.config.longest && last > 1.5) tell("long", `it takes ${px(last)} s`);
  }
  // Centring. Only what is nearly in the middle is a mistake; far away is meant to be there.
  this.seek(end); const here = this.parts.filter(p => p.kind !== "group" && !p.o.extra && this.visible(p, end) && Math.abs(p.at("turn", end)) < 1), boxes = new Map(here.map(p => [p, boxOf(this, p)]).filter(([, b]) => b.w > 0 && b.h > 0));
  const home = p => { let o = p.o.in; while (o && o.kind === "group") o = o.o.in; return o || null; }, families = new Map(); for (const p of boxes.keys()) { const o = home(p); if (!families.has(o)) families.set(o, []); families.get(o).push(p); }
  const names = list => list.length > 3 ? `"${list[0].name}" and ${list.length - 1} more` : list.map(p => `"${p.name}"`).join(" + ");
  for (const [parent, children] of families) {
    if (parent && !boxes.has(parent)) continue; const P = parent ? boxes.get(parent) : { x: 0, y: 0, w: this.w, h: this.h }, where = parent ? `"${parent.name}"` : "the screen";
    const small = children.filter(p => { const b = boxes.get(p); return b.w < P.w * .97 && !(b.h > P.h * .9 && b.w > P.w * .9); }), bands = [];
    for (const p of [...small].sort((a, b) => middle(boxes.get(a))[1] - middle(boxes.get(b))[1])) { const b = boxes.get(p), band = bands.find(l => l.every(q => { const o = boxes.get(q); return Math.min(b.y + b.h, o.y + o.h) - Math.max(b.y, o.y) > Math.min(b.h, o.h) * .6; })); if (band) band.push(p); else bands.push([p]); }
    for (let band of bands) {
      // What hangs on a larger part (a close button on a panel's corner) does not count, and things far apart, such as a name and its price, are not one piece.
      const area = p => boxes.get(p).w * boxes.get(p).h, touch = (p, q) => { const a = boxes.get(p), b = boxes.get(q); return a.x < b.x + b.w && b.x < a.x + a.w && a.y < b.y + b.h && b.y < a.y + a.h; };
      band = band.filter(p => !band.some(q => q !== p && area(q) > area(p) * 2 && touch(p, q)));
      const line = band.map(p => boxes.get(p)).sort((a, b) => a.x - b.x), apart = line.some((b, i) => i && b.x - line[i - 1].x - line[i - 1].w > Math.max(b.h, line[i - 1].h));
      const all = join(band.map(p => boxes.get(p))), [x, y] = middle(all), [X, Y] = middle(P), offX = x - X, offY = y - Y, texts = band.some(p => p.kind === "text");
      const least = Math.max(3, P.w * (parent ? .012 : .004)), most = P.w * (parent ? .07 : .02);
      if (!apart && Math.abs(offX) > least && Math.abs(offX) < most) tell("centre", `${names(band)}: ${px(Math.abs(offX))} px too far ${offX > 0 ? "right" : "left"} in ${where}`);
      if (parent && bands.length === 1 && Math.abs(offY) > Math.max(3, P.h * (texts ? .045 : .02)) && Math.abs(offY) < P.h * .16) tell("centre", `${names(band)}: ${px(Math.abs(offY))} px too ${offY > 0 ? "low" : "high"} in ${where}`);
      if (parent || band.length < 5) for (const p of band.slice(1)) { const a = boxes.get(band[0]), b = boxes.get(p), off = middle(b)[1] - middle(a)[1], beside = Math.min(a.x + a.w, b.x + b.w) - Math.max(a.x, b.x) < 1; if (beside && Math.abs(off) > Math.max(3, Math.min(a.h, b.h) * .1) && Math.abs(off) < Math.min(a.h, b.h) * .4) tell("centre", `"${p.name}" is ${px(Math.abs(off))} px ${off > 0 ? "lower" : "higher"} than "${band[0].name}" beside it`); }
    }
    // Three or more of the same size in a line.
    const alike = new Map(); for (const p of small) { const b = boxes.get(p); if (p.kind === "text") continue; const key = `${Math.round(b.w)}x${Math.round(b.h)}`; if (!alike.has(key)) alike.set(key, []); alike.get(key).push(p); }
    for (const list of alike.values()) for (const [i, j, size] of [[0, 1, "w"], [1, 0, "h"]]) {
      const lines = new Map(); for (const p of list) { const at = Math.round(middle(boxes.get(p))[j]); if (!lines.has(at)) lines.set(at, []); lines.get(at).push(p); }
      for (const line of lines.values()) { if (line.length < 3) continue; const at = line.map(p => middle(boxes.get(p))[i]).sort((a, b) => a - b), gaps = at.slice(1).map((v, n) => v - at[n] - boxes.get(line[0])[size]), off = Math.max(...gaps) - Math.min(...gaps); if (off > 3 && off < Math.max(12, Math.min(...gaps) * .8)) tell("gaps", `the gaps between ${names(line)} differ by ${px(off)} px`); }
    }
  }
  return { rules: found, uses: [...new Set(calls.filter(c => c.kind === "effect" || c.kind === "particles").map(c => c.kind === "effect" ? c.name : "own " + JSON.stringify([c.own.picture ?? "dot", c.own.shape ?? "point", c.own.speed ?? 0, c.own.life ?? 0, c.own.colours ?? 0])))] };
};
Preview.RULES = RULES;
})();

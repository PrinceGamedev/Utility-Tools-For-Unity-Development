// Marks on a page: drag a box, it gets a number, write beside it, press Send. marks.py puts this into every page it shows, also one made by hand.
// A page can say more about itself in window.PREVIEW_MARKS (preview.js does): { screen(), size(), state(), restore(state), pause(), answer() }.
(() => {
"use strict";
const P = window.PREVIEW_MARKS || {}, screen = () => P.screen?.() || document.querySelector("[data-screen]") || document.documentElement;
const el = (tag, o = {}, ...kids) => { const e = Object.assign(document.createElement(tag), o); e.append(...kids); return e; };
document.head.append(el("style", { textContent: `
#mk{position:fixed;right:12px;top:12px;width:300px;max-height:calc(100vh - 24px);display:flex;flex-direction:column;gap:8px;z-index:2147483000;background:#1b1e25;color:#e9ecf2;border:1px solid #323743;border-radius:12px;padding:10px;font:13px/1.45 system-ui,"Segoe UI",sans-serif;box-shadow:0 8px 30px #0008;box-sizing:border-box}
#mk *{box-sizing:border-box}#mk button{font:600 12px/1.2 system-ui;color:#e9ecf2;background:#262b35;border:1px solid #3a4150;border-radius:8px;padding:8px 10px;cursor:pointer}#mk button.on{border-color:#ff4f9a;color:#ff8fbf}#mk button.send{background:#ffcf5c;border-color:#ffcf5c;color:#241a02}
#mk .bar{display:flex;gap:6px;flex-wrap:wrap}#mk .list{overflow:auto;display:flex;flex-direction:column;gap:8px;min-height:0}#mk .state{color:#9aa3b2;min-height:18px}#mk .state.bad{color:#ff8f80}
#mk .card{border:1px solid #323743;border-radius:8px;padding:8px}#mk .card.sel{border-color:#ff4f9a}#mk .card.done{border-color:#2e8f3b}#mk .head{display:flex;gap:6px;align-items:center;margin-bottom:6px}#mk .head b{background:#e0218a;color:#fff;border-radius:6px;padding:1px 7px}#mk .done .head b{background:#2e8f3b}
#mk .head span{flex:1;color:#9aa3b2;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;font-size:12px}#mk .head button{padding:4px 7px}#mk textarea{width:100%;font:13px/1.4 system-ui;color:#e9ecf2;background:#111317;border:1px solid #323743;border-radius:6px;padding:6px;resize:vertical}#mk p{margin:6px 0 0;color:#a9d8b0}#mk.small .list,#mk.small .state{display:none}#mk.small{width:auto}#mk.docked{position:static;width:auto;box-shadow:none;max-height:none}#mk.docked .list{max-height:300px}
#mkLay{position:fixed;z-index:2147482000;pointer-events:none;overflow:hidden}#mkLay.on{pointer-events:auto;cursor:crosshair;touch-action:none}#mkLay div{position:absolute;border:2px solid #e0218a;background:#e0218a1f;box-shadow:0 0 0 1px #fff}#mkLay div.sel{border-width:3px;background:#e0218a40}#mkLay div.done{border-color:#2e8f3b;background:#2e8f3b22}#mkLay b{position:absolute;left:-12px;top:-18px;background:#e0218a;color:#fff;font:700 13px system-ui;padding:1px 6px;border-radius:5px;pointer-events:auto;cursor:pointer}#mkLay .done b{background:#2e8f3b}
@media(max-width:700px){#mk:not(.docked){left:8px;right:8px;top:auto;bottom:8px;width:auto;max-height:45vh}}` }));
let items = [], on = false, shown = true, picked = 0, box = null, from = null, built = 0, busy = 0;
const lay = el("div", { id: "mkLay" }), mark = el("button", { textContent: "Mark an area" }), hide = el("button", { textContent: "Hide marks" }), send = el("button", { className: "send", textContent: "Send" }), fold = el("button", { textContent: "–", title: "Smaller" }), note = el("div", { className: "state" }), list = el("div", { className: "list" });
const panel = el("div", { id: "mk" }, el("div", { className: "bar" }, mark, hide, send, fold), note, list); note.setAttribute("role", "status");
document.body.append(lay);
const side = document.querySelector(".lab .side"); if (side) { panel.classList.add("docked"); side.prepend(panel); fold.remove(); } else document.body.append(panel);      // a page of the kit has room for it; over any other page it floats
const say = (text, bad) => { note.textContent = text; note.className = bad ? "state bad" : "state"; }, lost = () => say("The page's server is not running. What you wrote stays here; ask for it to be started again.", true);
const post = async (where, data) => { const r = await fetch(where, { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(data) }); if (!r.ok) throw r.status; return r.json(); };
const typing = () => /TEXTAREA|INPUT/.test(document.activeElement?.tagName), number = it => items.indexOf(it) + 1;

// ---- places. A box is kept in the screen's own pixels; one inside a list is kept in the list's, so it scrolls along.
const frame = () => { const s = screen(), whole = s === document.documentElement, r = whole ? { left: 0, top: 0, width: innerWidth, height: innerHeight } : s.getBoundingClientRect(), size = P.size?.() || [r.width, r.height]; return { left: r.left, top: r.top, width: r.width, height: r.height, k: r.width / size[0], x: whole ? scrollX : 0, y: whole ? scrollY : 0 }; };
const path = e => { const steps = []; for (; e && e !== document.body && e !== document.documentElement; e = e.parentElement) { if (e.id) { steps.unshift("#" + CSS.escape(e.id)); break; } steps.unshift(`${e.tagName.toLowerCase()}:nth-child(${[...e.parentElement.children].indexOf(e) + 1})`); } return steps.join(" > "); };
const scroller = (x, y) => { lay.style.visibility = "hidden"; let e = document.elementFromPoint(x, y); lay.style.visibility = ""; for (; e && e !== document.body && e !== document.documentElement; e = e.parentElement) if (e.scrollHeight > e.clientHeight + 4 && /auto|scroll/.test(getComputedStyle(e).overflowY)) return e; return null; };
const listOf = it => { try { return it.list ? document.querySelector(it.list) : null; } catch { return null; } };
const onScreen = it => { const f = frame(), l = listOf(it); if (l) { const r = l.getBoundingClientRect(); return [r.left - f.left + (it.box[0] - l.scrollLeft) * f.k, r.top - f.top + (it.box[1] - l.scrollTop) * f.k, it.box[2] * f.k, it.box[3] * f.k]; } return [(it.box[0] - f.x) * f.k, (it.box[1] - f.y) * f.k, it.box[2] * f.k, it.box[3] * f.k]; };
const here = it => { const now = P.state?.() || {}; return Object.keys(now).every(k => k === "t" || it[k] === undefined || it[k] === now[k]); };
const under = r => { const found = []; for (const e of screen().querySelectorAll("[data-name],[data-n],svg text,img,button,h1,h2,h3,p")) { if (panel.contains(e) || lay.contains(e)) continue; const b = e.getBoundingClientRect(), w = Math.min(b.right, r.right) - Math.max(b.left, r.left), h = Math.min(b.bottom, r.bottom) - Math.max(b.top, r.top); if (w > 0 && h > 0 && w * h >= .4 * b.width * b.height && b.width * b.height > 0) found.push([b.width * b.height, e.dataset.name || e.dataset.n || e.alt || (e.textContent || "").trim().slice(0, 40) && `"${(e.textContent || "").trim().slice(0, 40)}"`]); } return [...new Set(found.filter(f => f[1]).sort((a, b) => a[0] - b[0]).map(f => f[1]))].slice(0, 30); };

function paint() {
  const f = frame(); Object.assign(lay.style, { left: f.left + "px", top: f.top + "px", width: f.width + "px", height: f.height + "px" }); lay.className = on ? "on" : ""; lay.replaceChildren();
  const draw = (b, name, n, id) => { const d = el("div", { className: name }); [d.style.left, d.style.top, d.style.width, d.style.height] = b.map(v => v + "px"); if (n) d.append(el("b", { textContent: n, onpointerdown: e => { e.stopPropagation(); pick(id, true); } })); lay.append(d); };
  if (shown) for (const it of items) if (it.box && here(it) && (!it.done || it.id === picked)) draw(onScreen(it), (it.id === picked ? "sel" : "") + (it.done ? " done" : ""), number(it), it.id);
  if (box) draw(box, "sel");
}
function pick(id, focus) { picked = id; paint(); for (const c of list.children) c.classList.toggle("sel", +c.dataset.id === id); const c = [...list.children].find(c => +c.dataset.id === id); if (c && focus) { c.scrollIntoView({ block: "nearest" }); c.querySelector("textarea").focus({ preventScroll: true }); } }
function show(it) { P.restore?.(it); const l = listOf(it); if (l) l.scrollTop = it.scroll || 0; else if (screen() === document.documentElement) scrollTo(0, Math.max(0, it.box[1] - 200)); pick(it.id); }
async function save(it) { busy++; try { const { answer, done, number, ...mine } = it, r = await post("/comments", { item: mine }); it.id = r.id; say("Saved. Press Send when you are ready."); } catch { lost(); } finally { busy--; } }
function cards() {
  list.replaceChildren(...items.map(it => {
    let timer; const area = el("textarea", { value: it.text || "", rows: 2, placeholder: "Write what should change here", oninput: () => { it.text = area.value; it.done = false; busy = Math.max(busy, 0); clearTimeout(timer); timer = setTimeout(() => { timer = 0; save(it); }, 400); }, onblur: () => { if (timer) { clearTimeout(timer); timer = 0; save(it); } }, onfocus: () => { if (picked !== it.id) here(it) ? pick(it.id) : show(it); } }); area.setAttribute("aria-label", `Mark ${number(it)}`);
    const where = ["version", "state", "moment", "shape"].map(k => it[k]).filter(Boolean).join(" · ") || it.parts?.[0] || "", card = el("div", { className: "card" + (it.done ? " done" : "") + (it.id === picked ? " sel" : "") }, el("div", { className: "head" }, el("b", { textContent: number(it) }), el("span", { textContent: (it.done ? "done · " : "") + where }), el("button", { textContent: "Show", onclick: () => show(it) }), el("button", { textContent: "Delete", onclick: () => drop(it) })), area);
    if (it.answer) card.append(el("p", { textContent: it.answer })); card.dataset.id = it.id; return card;
  }));
  if (!items.length) list.append(el("div", { className: "state", textContent: 'Press "Mark an area" (or M), then drag a box on the screen.' }));
}
async function drop(it) { if ((it.text || "").trim() && !confirm(`Delete mark ${number(it)}?`)) return; try { await post("/comments", { remove: it.id }); items = items.filter(i => i !== it); cards(); paint(); say("Deleted"); } catch { lost(); } }
async function add(b) {      // b: on the glass, from the screen's left top
  const f = frame(), l = scroller(f.left + b[0] + b[2] / 2, f.top + b[1] + b[3] / 2), r = l?.getBoundingClientRect(), at = l ? [(f.left + b[0] - r.left) / f.k + l.scrollLeft, (f.top + b[1] - r.top) / f.k + l.scrollTop] : [b[0] / f.k + f.x, b[1] / f.k + f.y];
  const it = { ...(P.state?.() || {}), box: [...at, b[2] / f.k, b[3] / f.k].map(Math.round), parts: under({ left: f.left + b[0], top: f.top + b[1], right: f.left + b[0] + b[2], bottom: f.top + b[1] + b[3] }), text: "", ...(l ? { list: path(l), scroll: Math.round(l.scrollTop) } : {}) };
  items.push(it); await save(it); it.id ||= -items.length; cards(); pick(it.id, true);
}
const point = e => { const f = frame(); return [Math.max(0, Math.min(f.width, e.clientX - f.left)), Math.max(0, Math.min(f.height, e.clientY - f.top))]; };
lay.addEventListener("pointerdown", e => { if (!on || e.button) return; e.preventDefault(); e.stopPropagation(); document.activeElement?.blur(); from = point(e); });
addEventListener("pointermove", e => { if (!from) return; const p = point(e); box = [Math.min(p[0], from[0]), Math.min(p[1], from[1]), Math.abs(p[0] - from[0]), Math.abs(p[1] - from[1])]; paint(); });
addEventListener("pointerup", () => { if (!from) return; let b = box; if (!b || b[2] < 8 && b[3] < 8) b = [from[0] - 30, from[1] - 30, 60, 60]; from = box = null; add(b); });      // a click marks a small square
addEventListener("pointercancel", () => { from = box = null; paint(); });
const marking = v => { on = v; if (v) { shown = true; P.pause?.(); } mark.classList.toggle("on", on); mark.textContent = on ? "Drag a box (Esc ends)" : "Mark an area"; hide.textContent = shown ? "Hide marks" : "Show marks"; paint(); };
mark.onclick = () => marking(!on); hide.onclick = () => { shown = !shown; marking(false); }; fold.onclick = () => { fold.textContent = panel.classList.toggle("small") ? "+" : "–"; };
const sending = async () => {
  document.activeElement?.blur(); marking(false); for (let i = 0; busy && i < 40; i++) await new Promise(r => setTimeout(r, 50));
  try { for (const it of items) if (!(it.id > 0)) { delete it.id; await save(it); } const r = await post("/send", { answer: P.answer?.() || "" }); say(r.listening ? "Sent. It is being read now; answers appear here." : 'Kept, but nobody is listening right now. Say "read" in the chat.', !r.listening); } catch { lost(); }
};
send.onclick = sending;
addEventListener("keydown", e => { if (e.key === "Escape") { from = box = null; marking(false); } else if (e.key.toLowerCase() === "m" && !e.ctrlKey && !e.metaKey && !e.altKey && !typing()) marking(!on); });
async function load(first) {
  if (!first && (typing() || from || busy)) return;
  try {
    const d = await (await fetch("/comments")).json(); if (built && d.built !== built) return location.reload();      // the page was built again
    if (JSON.stringify(d.items) !== JSON.stringify(items.map(i => i))) { items = d.items; cards(); paint(); } if (!built) say(items.some(i => !i.done) ? "" : ""); else if (note.classList.contains("bad") && /server/.test(note.textContent)) say("The server is back."); built = d.built;
  } catch { if (!first) lost(); }
}
cards(); load(true).then(() => { const n = +new URLSearchParams(location.search).get("comment"); if (n && items[n - 1]) show(items[n - 1]); });
setInterval(load, 3000); addEventListener("focus", () => load()); addEventListener("resize", paint); addEventListener("scroll", paint, true); addEventListener("marks-paint", paint);
const rate = document.querySelector(".rate .answer"); if (rate) rate.after(el("button", { className: "main", textContent: "Send", onclick: sending }), " "); const hint = document.querySelector(".rate .small"); if (hint) hint.textContent = "Send gives your stars, notes and marks to the agent.";
})();

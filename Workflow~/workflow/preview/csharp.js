// What C# has and JavaScript lacks, for logic that csharp.cs turned into JavaScript. Every helper answers as .NET does, or throws as .NET does.
const CSHARP = (() => {
"use strict";
const fail = text => { throw new Error(text); };
const $throw = e => { throw e; };
let $_;
// ---- numbers
const $cut = v => (v = Math.trunc(v), v >= -2147483648 && v <= 2147483647 ? v : -2147483648);
const $long = v => Number.isSafeInteger(v) ? v : fail("a long grew larger than a page can hold exactly");
const $divide = (a, b) => b === 0 ? fail("Attempted to divide by zero.") : (a / b | 0);
const $divideLong = (a, b) => b === 0 ? fail("Attempted to divide by zero.") : Math.trunc(a / b);
const $rest = (a, b) => b === 0 ? fail("Attempted to divide by zero.") : (a % b) + 0;
const $round = v => { const low = Math.floor(v), d = v - low; return d < .5 ? low : d > .5 ? low + 1 : low % 2 === 0 ? low : low + 1; };      // halves go to the even number
const $clamp = (v, a, b) => v < a ? a : v > b ? b : v;
const $int = s => /^\s*[+-]?\d+\s*$/.test(s) ? parseInt(s, 10) : fail("Input string was not in a correct format.");
const $float = s => isFinite(s) && String(s).trim() ? Number(s) : fail("Input string was not in a correct format.");
const $value = v => v === null ? fail("Nullable object must have a value.") : v;
// ---- text
const $text = v => v === null || v === undefined ? "" : String(v);
// Numbers become text as in Unity: a float has 7 digits, a double 15, and halves are rounded away from zero.
const digits = (v, exact) => { const [m, e] = Math.abs(v).toExponential(exact - 1).split("e"); return { d: m.replace(".", "").replace(/0+$/, "") || "0", e: Number(e) }; };
const $number = (v, exact) => {
  if (!isFinite(v)) return isNaN(v) ? "NaN" : v > 0 ? "Infinity" : "-Infinity";
  if (v === 0) return "0";
  const { d, e } = digits(v, exact), sign = v < 0 ? "-" : "";
  if (e >= exact || e < -5) return `${sign}${d[0]}${d.length > 1 ? "." + d.slice(1) : ""}E${e < 0 ? "-" : "+"}${String(Math.abs(e)).padStart(2, "0")}`;
  return sign + (e < 0 ? "0." + "0".repeat(-e - 1) + d : d.length > e + 1 ? d.slice(0, e + 1) + "." + d.slice(e + 1) : d.padEnd(e + 1, "0"));
};
const $format = (v, format, exact) => {
  const grouped = s => s.replace(/^(-?)(\d+)/, (_, sign, n) => sign + n.replace(/\B(?=(\d{3})+$)/g, ","));
  const fixed = n => {
    if (!isFinite(v)) return $number(v, exact || 15);
    const { d, e } = v === 0 ? { d: "0", e: 0 } : digits(v, exact || 16), all = e < 0 ? "0".repeat(-e) + d : d.padEnd(e + 1, "0"), point = Math.max(e, 0) + 1;
    const kept = all.slice(0, point) + all.slice(point, point + n).padEnd(n, "0"), whole = BigInt(kept) + (all[point + n] >= "5" ? 1n : 0n), t = whole.toString().padStart(n + 1, "0");
    return (v < 0 && whole > 0n ? "-" : "") + (n ? t.slice(0, -n) + "." + t.slice(-n) : t);
  };
  let m;
  if (m = /^[Nn](\d*)$/.exec(format)) return grouped(fixed(m[1] === "" ? 2 : +m[1]));
  if (m = /^[Ff](\d*)$/.exec(format)) return fixed(m[1] === "" ? 2 : +m[1]);
  if (m = /^[Dd](\d*)$/.exec(format)) return !exact ? (v < 0 ? "-" : "") + String(Math.abs(v)).padStart(+m[1] || 1, "0") : fail("Format specifier was invalid.");
  if (m = /^#,(?:##)?0(?:\.(0+))?$/.exec(format)) return grouped(fixed(m[1] ? m[1].length : 0));
  if (m = /^(0+)(?:\.(0+))?$/.exec(format)) { const s = fixed(m[2] ? m[2].length : 0), sign = s[0] === "-" ? "-" : "", [a, b] = s.replace("-", "").split("."); return sign + a.padStart(m[1].length, "0") + (b ? "." + b : ""); }
  if (m = /^(0?)\.(#+)$/.exec(format)) { let s = fixed(m[2].length).replace(/\.?0+$/, ""); if (!m[1]) s = s.replace(/^(-?)0(?=\.|$)/, "$1"); return s; }
  return fail(`the format "${format}" can't be used on a page`);
};
const $name = (names, v) => names[v] ?? String(v);
const $substring = (s, from, length = s.length - from) => from < 0 || length < 0 || from + length > s.length ? fail("Index and length must refer to a location within the string.") : s.substr(from, length);
const $join = (sign, things) => $each(things).map(v => typeof v === "number" ? Number.isInteger(v) ? String(v) : fail("write the numbers out as text before joining them") : typeof v === "boolean" ? (v ? "True" : "False") : $text(v)).join(sign);
// ---- lists, arrays, dictionaries
const range = "Index was out of range. Must be non-negative and less than the size of the collection.";
const $each = v => v === null ? fail("Object reference not set to an instance of an object.") : Array.isArray(v) ? v : v instanceof Map || v instanceof Set || typeof v === "string" ? [...v] : v.d ? v.d : [...v];
const $at = (a, i) => a === null ? fail("Object reference not set to an instance of an object.") : i >= 0 && i < a.length ? a[i] : fail(range);
const $set = (a, i, v) => i >= 0 && i < a.length ? a[i] = v : fail(range);
const $array = (n, v) => n < 0 ? fail("Arithmetic operation resulted in an overflow.") : Array(n).fill(v);
const $grid = (n, v) => ({ n, d: Array(n.reduce((a, b) => a * b, 1)).fill(v) });
const place = (g, at) => at.reduce((sum, i, k) => i >= 0 && i < g.n[k] ? sum * g.n[k] + i : fail("Index was outside the bounds of the array."), 0);
const $cell = (g, ...at) => g.d[place(g, at)], $setCell = (g, at, v) => g.d[place(g, at)] = v;      // the place is worked out before the value, as in C#
const $size = (g, k) => g.n ? g.n[k] : g.length, $clone = g => g.n ? { n: [...g.n], d: [...g.d] } : [...g];
const $key = (m, k) => m.has(k) ? m.get(k) : fail(`The given key '${k}' was not present in the dictionary.`);
const $put = (m, k, v, isNew) => isNew && m.has(k) ? fail(`An item with the same key has already been added. Key: ${k}`) : (m.set(k, v), v);
const $addNew = (s, v) => !s.has(v) && !!s.add(v);
const none = () => fail("Sequence contains no elements"), yes = () => true, itself = v => v, order = Symbol("order");
const sorted = (a, by) => { const out = $each(a).map((v, i) => [v, i]).sort((x, y) => { for (const [key, sign] of by) { const p = key(x[0]), q = key(y[0]); if (typeof p === "string" && p !== q) return fail("text is ordered by the player's language in Unity. Order by a number"); if (p < q) return -sign; if (p > q) return sign; } return x[1] - y[1]; }).map(v => v[0]); out[order] = { a, by }; return out; };
const least = (a, f, sign) => { a = $each(a).map(f); if (!a.length) none(); return a.reduce((x, y) => sign * y < sign * x ? y : x); };
const $l = {
  Add: (a, v) => { a.push(v); }, AddRange: (a, b) => { a.push(...$each(b)); }, Insert: (a, i, v) => { i < 0 || i > a.length ? fail(range) : a.splice(i, 0, v); }, Remove: (a, v) => { const i = a.indexOf(v); if (i >= 0) a.splice(i, 1); return i >= 0; },
  RemoveAt: (a, i) => { $at(a, i); a.splice(i, 1); }, RemoveAll: (a, f) => { const keep = a.filter(v => !f(v)), n = a.length - keep.length; a.splice(0, a.length, ...keep); return n; }, Clear: a => { a.length = 0; }, Contains: (a, v) => $each(a).includes(v),
  IndexOf: (a, v) => a.indexOf(v), Find: (a, f) => a.find(v => f(v)) ?? null, FindAll: (a, f) => a.filter(v => f(v)), FindIndex: (a, f) => a.findIndex(v => f(v)), Exists: (a, f) => a.some(v => f(v)), ForEach: (a, f) => { [...a].forEach(v => f(v)); },
  Reverse: a => [...$each(a)].reverse(), ToArray: a => [...$each(a)], ToList: a => [...$each(a)], Any: (a, f = yes) => $each(a).some(v => f(v)), All: (a, f) => $each(a).every(v => f(v)), Where: (a, f) => $each(a).filter((v, i) => f(v, i)), Select: (a, f) => $each(a).map((v, i) => f(v, i)),
  SelectMany: (a, f) => $each(a).flatMap(v => $each(f(v))), Sum: (a, f = itself) => $each(a).reduce((s, v) => s + f(v), 0), Average: (a, f = itself) => $each(a).length ? $l.Sum(a, f) / $each(a).length : none(), Min: (a, f = itself) => least(a, f, 1), Max: (a, f = itself) => least(a, f, -1),
  Count: (a, f = yes) => $each(a).filter(v => f(v)).length, First: (a, f = yes) => { const i = $each(a).findIndex(v => f(v)); return i < 0 ? none() : $each(a)[i]; }, FirstOrDefault: (a, f = yes) => $each(a).find(v => f(v)),
  Last: (a, f = yes) => { const b = $each(a).filter(v => f(v)); return b.length ? b[b.length - 1] : none(); }, LastOrDefault: (a, f = yes) => $each(a).filter(v => f(v)).pop(), Take: (a, n) => $each(a).slice(0, Math.max(0, n)), Skip: (a, n) => $each(a).slice(Math.max(0, n)),
  Distinct: a => [...new Set($each(a))], Concat: (a, b) => [...$each(a), ...$each(b)], OrderBy: (a, f) => sorted(a, [[f, 1]]), OrderByDescending: (a, f) => sorted(a, [[f, -1]]), ThenBy: (a, f) => sorted(a[order].a, [...a[order].by, [f, 1]]), ThenByDescending: (a, f) => sorted(a[order].a, [...a[order].by, [f, -1]]),
  Enqueue: (a, v) => { a.push(v); }, Dequeue: a => a.length ? a.shift() : fail("Queue empty."), Push: (a, v) => { a.unshift(v); }, Pop: a => a.length ? a.shift() : fail("Stack empty."), Peek: a => a.length ? a[0] : fail("Queue empty."),
  SequenceEqual: (a, b) => { a = $each(a); b = $each(b); return a.length === b.length && a.every((v, i) => v === b[i]); }, GetRange: (a, i, n) => i < 0 || n < 0 || i + n > a.length ? fail(range) : a.slice(i, i + n), Range: (from, n) => Array.from({ length: n }, (_, i) => from + i), Repeat: (v, n) => Array(n).fill(v),
};
// ---- methods given away
const kept = new WeakMap();
const $bound = (on, name) => { if (!kept.has(on)) kept.set(on, {}); return kept.get(on)[name] ??= on[name].bind(on); };      // the same one each time, so that -= finds it
const $add = (list, f) => f === null ? list : [...(list ? [].concat(list) : []), ...[].concat(f)], $remove = (list, f) => { const a = [].concat(list || []), i = a.lastIndexOf(f); if (i >= 0) a.splice(i, 1); return a.length ? a : null; };
const $call = (f, ...values) => { let v = null; if (f) for (const one of [].concat(f)) v = one(...values); return v ?? null; };
const $as = (v, type) => v instanceof type ? v : null;
// The classes of a converted file.
const load = code => new Function("$throw", "$_", "$cut", "$long", "$divide", "$divideLong", "$rest", "$round", "$clamp", "$int", "$float", "$value", "$text", "$number", "$format", "$name", "$substring", "$join", "$each", "$at", "$set", "$array", "$grid", "$cell", "$setCell", "$size", "$clone", "$key", "$put", "$addNew", "$l", "$bound", "$add", "$remove", "$call", "$as", '"use strict";' + code)
  ($throw, $_, $cut, $long, $divide, $divideLong, $rest, $round, $clamp, $int, $float, $value, $text, $number, $format, $name, $substring, $join, $each, $at, $set, $array, $grid, $cell, $setCell, $size, $clone, $key, $put, $addNew, $l, $bound, $add, $remove, $call, $as);
return { load };
})();

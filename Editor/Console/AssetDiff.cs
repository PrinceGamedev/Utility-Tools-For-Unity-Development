#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace UtilityTools.AIConsole
{
    /// <summary>One difference between two versions of a scene or prefab, at the object it belongs to.</summary>
    internal sealed class AssetChange
    {
        /// <summary>added, removed, renamed, moved, changed, component added, component removed, override, unity.</summary>
        public string Kind;
        /// <summary>Hierarchy path, from the root object of the file.</summary>
        public string Path;
        public string Detail;

        public override string ToString() => Kind + "|" + Path + (string.IsNullOrEmpty(Detail) ? "" : "|" + Detail);
    }

    /// <summary>
    /// Object-level diff of two versions of a Unity YAML file (scene or prefab): what was added, removed, renamed,
    /// moved or changed, named by hierarchy path. Built and measured in experiment E3
    /// (Documentation~/design/agent-resource-keys.md). Pure apart from <see cref="NameOf"/>, which turns a script or
    /// prefab GUID into a name and is replaceable for tests.
    /// </summary>
    internal static class AssetDiff
    {
        /// <summary>GUID → asset name (script class, source prefab). Defaults to the AssetDatabase.</summary>
        internal static Func<string, string> NameOf = guid =>
        {
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
            return string.IsNullOrEmpty(path) ? null : System.IO.Path.GetFileNameWithoutExtension(path);
        };

        private static readonly Regex Field = new Regex(@"^  (\w+):", RegexOptions.Multiline);
        private static readonly Regex TransformParent = new Regex(@"m_TransformParent: \{fileID: (-?\d+)\}");
        private static readonly Regex Modification = new Regex(@"propertyPath: (\S+)\s+value: (.*)");
        private static readonly Regex ScriptGuid = new Regex(@"\{fileID: -?\d+, guid: (\w+)");
        private static readonly Regex SourcePrefab = new Regex(@"m_SourcePrefab: \{fileID: -?\d+, guid: (\w+)");

        /// <summary>One YAML document (one object) of the file, as a range of the text.</summary>
        private sealed class Doc
        {
            public int Cls;
            public string Id;
            public bool Stripped;
            public int HeaderStart; // the "--- !u!" line
            public int Start; // first character of the body (after the header line)
            public int End;
        }

        /// <summary>
        /// The file's objects, read lazily: only the objects that changed, and the chain of parents above them, are ever
        /// looked into. A big prefab has tens of thousands of objects and a save usually changes a handful.
        /// </summary>
        private sealed class Model
        {
            public readonly string Text;
            public readonly Dictionary<string, Doc> Docs = new Dictionary<string, Doc>();
            private readonly Dictionary<string, string> m_TransformOfGo = new Dictionary<string, string>();

            public Model(string text)
            {
                Text = text;
                int i = text.StartsWith("--- !u!", StringComparison.Ordinal) ? 0 : text.IndexOf("\n--- !u!", StringComparison.Ordinal);
                if (i > 0) i++;
                while (i >= 0 && i < text.Length)
                {
                    int lineEnd = text.IndexOf('\n', i);
                    if (lineEnd < 0) lineEnd = text.Length;
                    int next = text.IndexOf("\n--- !u!", lineEnd, StringComparison.Ordinal);
                    int bodyEnd = next < 0 ? text.Length : next + 1;
                    var doc = ParseHeader(text, i, lineEnd);
                    if (doc != null)
                    {
                        doc.HeaderStart = i;
                        doc.Start = Math.Min(lineEnd + 1, text.Length);
                        doc.End = bodyEnd;
                        Docs[doc.Id] = doc;
                    }

                    i = next < 0 ? -1 : next + 1;
                }
            }

            private static Doc ParseHeader(string text, int start, int end)
            {
                // --- !u!<class> &<id>[ stripped]
                int amp = text.IndexOf('&', start, end - start);
                if (amp < 0) return null;
                int clsStart = start + 7;
                if (!int.TryParse(text.Substring(clsStart, amp - 1 - clsStart).Trim(), out int cls)) return null;
                int idEnd = text.IndexOf(' ', amp, end - amp);
                if (idEnd < 0) idEnd = end;
                return new Doc { Cls = cls, Id = text.Substring(amp + 1, idEnd - amp - 1).TrimEnd('\r'), Stripped = idEnd < end && text.IndexOf("stripped", idEnd, end - idEnd, StringComparison.Ordinal) >= 0 };
            }

            public string Body(Doc d) => Text.Substring(d.Start, d.End - d.Start);

            /// <summary>The document with its header line, as it appears in the file.</summary>
            public string Whole(Doc d) => Text.Substring(d.HeaderStart, d.End - d.HeaderStart);

            /// <summary>What comes before the first document (%YAML / %TAG lines).</summary>
            public string Preamble => Docs.Count == 0 ? Text : Text.Substring(0, Docs.Values.Min(d => d.HeaderStart));

            /// <summary>The hierarchy path of the object a document belongs to, or null when it belongs to none.</summary>
            public string ObjectPath(Doc d)
            {
                if (d.Cls == 1001) return PathOfInstance(d);
                if (d.Stripped)
                {
                    var inst = InstanceDocOf(d.Id);
                    return inst != null ? PathOfInstance(inst) : null;
                }

                if (d.Cls == 1) return PathOf(d.Id);
                string owner = OwnerGo(d);
                return owner != null ? PathOf(owner) : null;
            }

            public bool SameBody(Doc mine, Model other, Doc theirs) =>
                mine.End - mine.Start == theirs.End - theirs.Start &&
                string.CompareOrdinal(Text, mine.Start, other.Text, theirs.Start, mine.End - mine.Start) == 0;

            /// <summary>The value after <c>  key: </c> at the top level of a document, or null.</summary>
            public string Value(Doc d, string key)
            {
                string needle = "\n  " + key + ": ";
                int at = Text.IndexOf(needle, d.Start - 1 < 0 ? 0 : d.Start - 1, d.End - (d.Start - 1 < 0 ? 0 : d.Start - 1), StringComparison.Ordinal);
                if (at < 0) return null;
                int from = at + needle.Length;
                int eol = Text.IndexOf('\n', from, d.End - from);
                return Text.Substring(from, (eol < 0 ? d.End : eol) - from).Trim();
            }

            public string Ref(Doc d, string key)
            {
                string v = Value(d, key);
                if (v == null) return null;
                int at = v.IndexOf("fileID: ", StringComparison.Ordinal);
                if (at < 0) return null;
                int from = at + 8, to = from;
                while (to < v.Length && (char.IsDigit(v[to]) || v[to] == '-')) to++;
                return v.Substring(from, to - from);
            }

            public bool IsGo(string id) => Docs.TryGetValue(id, out var d) && d.Cls == 1;
            public string GoName(string go) => Docs.TryGetValue(go, out var d) ? Value(d, "m_Name") ?? "" : "?";
            public string OwnerGo(Doc d) { string g = Ref(d, "m_GameObject"); return g == "0" ? null : g; }

            public string GoOfTransform(string tr) =>
                Docs.TryGetValue(tr, out var d) && !d.Stripped && (d.Cls == 4 || d.Cls == 224) ? OwnerGo(d) : null;

            public string TransformOfGo(string go)
            {
                if (m_TransformOfGo.TryGetValue(go, out var tr)) return tr;
                tr = null;
                if (Docs.TryGetValue(go, out var d))
                {
                    // A GameObject lists its components; the first one is its Transform.
                    int at = Text.IndexOf("component: {fileID: ", d.Start, d.End - d.Start, StringComparison.Ordinal);
                    if (at >= 0)
                    {
                        int from = at + 20, to = from;
                        while (to < d.End && (char.IsDigit(Text[to]) || Text[to] == '-')) to++;
                        tr = Text.Substring(from, to - from);
                    }
                }

                if (tr == null) tr = TransformsByGo().TryGetValue(go, out var found) ? found : null;
                m_TransformOfGo[go] = tr;
                return tr;
            }

            private Dictionary<string, string> m_TransformsByGo;

            /// <summary>Fallback when a GameObject lists no components: every Transform, by its GameObject (built once).</summary>
            private Dictionary<string, string> TransformsByGo()
            {
                if (m_TransformsByGo != null) return m_TransformsByGo;
                m_TransformsByGo = new Dictionary<string, string>();
                foreach (var d in Docs.Values)
                {
                    if (d.Stripped || d.Cls != 4 && d.Cls != 224) continue;
                    string owner = OwnerGo(d);
                    if (owner != null) m_TransformsByGo[owner] = d.Id;
                }

                return m_TransformsByGo;
            }

            public string Father(string tr) => Docs.TryGetValue(tr, out var d) ? Ref(d, "m_Father") : null;

            public string PathOf(string go)
            {
                var parts = new List<string>();
                int guard = 0;
                while (go != null && guard++ < 500)
                {
                    parts.Add(GoName(go));
                    string tr = TransformOfGo(go);
                    string f = tr == null ? null : Father(tr);
                    if (f == null || f == "0") break;
                    go = null;
                    while (f != null && GoOfTransform(f) == null && guard++ < 500)
                    {
                        // The parent is inside a nested prefab: name the instance, then go on from where it sits.
                        parts.Add(InstanceName(f));
                        f = ParentOfInstance(f);
                    }

                    if (f != null) go = GoOfTransform(f);
                }

                parts.Reverse();
                return string.Join("/", parts);
            }

            private Doc InstanceDocOf(string strippedTransform)
            {
                if (!Docs.TryGetValue(strippedTransform, out var d)) return null;
                string inst = Ref(d, "m_PrefabInstance");
                return inst != null && Docs.TryGetValue(inst, out var doc) ? doc : null;
            }

            private string ParentOfInstance(string strippedTransform)
            {
                var inst = InstanceDocOf(strippedTransform);
                if (inst == null) return null;
                string p = TransformParentOf(inst);
                return p != null && p != "0" ? p : null;
            }

            private string TransformParentOf(Doc instance)
            {
                var m = TransformParent.Match(Body(instance));
                return m.Success ? m.Groups[1].Value : null;
            }

            public string InstanceName(string strippedTransform)
            {
                var inst = InstanceDocOf(strippedTransform);
                return inst != null ? NameOfInstance(inst) : "?";
            }

            public string NameOfInstance(Doc instance)
            {
                string body = Body(instance);
                foreach (Match m in Modification.Matches(body))
                    if (m.Groups[1].Value == "m_Name") return m.Groups[2].Value.Trim();
                var src = SourcePrefab.Match(body);
                string name = src.Success ? NameOf(src.Groups[1].Value) : null;
                return name ?? "(prefab " + instance.Id + ")";
            }

            /// <summary>Where a nested prefab sits: the path of its parent object plus its own name.</summary>
            public string PathOfInstance(Doc instance)
            {
                string name = NameOfInstance(instance);
                string p = TransformParentOf(instance);
                string parentGo = p == null ? null : GoOfTransform(p);
                return parentGo != null ? PathOf(parentGo) + "/" + name : name;
            }

            public bool Under(string go, HashSet<string> set)
            {
                for (int guard = 0; guard < 500; guard++)
                {
                    string tr = TransformOfGo(go);
                    string f = tr == null ? null : Father(tr);
                    string parent = f == null || f == "0" ? null : GoOfTransform(f);
                    if (parent == null) return false;
                    if (set.Contains(parent)) return true;
                    go = parent;
                }

                return false;
            }
        }

        /// <summary>The changes from <paramref name="before"/> to <paramref name="after"/>.</summary>
        internal static List<AssetChange> Diff(string before, string after)
        {
            // git may check a file out with CRLF while Unity saves LF: compare content, not line endings.
            var a = new Model(Lf(before));
            var b = new Model(Lf(after));
            var changes = new List<AssetChange>();
            void Add(string kind, string path, string detail = null) => changes.Add(new AssetChange { Kind = kind, Path = path, Detail = detail });

            // Only objects whose text differs are looked at; everything else is skipped in one comparison.
            var changed = new List<(Doc da, Doc db)>();
            var added = new HashSet<string>();
            foreach (var db in b.Docs.Values)
            {
                if (!a.Docs.TryGetValue(db.Id, out var da)) { if (db.Cls == 1) added.Add(db.Id); changed.Add((null, db)); }
                else if (!b.SameBody(db, a, da)) changed.Add((da, db));
            }

            var removed = new HashSet<string>(a.Docs.Values.Where(d => d.Cls == 1 && !b.Docs.ContainsKey(d.Id)).Select(d => d.Id));

            foreach (var g in added) if (!b.Under(g, added)) Add("added", b.PathOf(g));
            foreach (var g in removed) if (!a.Under(g, removed)) Add("removed", a.PathOf(g));

            foreach (var (da, db) in changed)
            {
                if (da == null || db.Cls != 1) continue;
                string oldName = a.Value(da, "m_Name"), newName = b.Value(db, "m_Name");
                if (oldName != newName) Add("renamed", b.PathOf(db.Id), "from " + oldName);
                string x = a.Value(da, "m_IsActive"), y = b.Value(db, "m_IsActive");
                if (x != null && y != null && x != y) Add("changed", b.PathOf(db.Id), y == "1" ? "turned on" : "turned off");
            }

            foreach (var (da, db) in changed)
            {
                if (db.Cls == 1 || db.Cls == 1001 || db.Stripped) continue;
                string owner = b.OwnerGo(db);
                if (owner == null || added.Contains(owner)) continue;
                if (da == null)
                {
                    Add("component added", b.PathOf(owner), ClassName(b, db));
                    continue;
                }

                var fa = Fields(a.Body(da));
                var fb = Fields(b.Body(db));
                if (db.Cls == 4 || db.Cls == 224)
                {
                    if (fa.TryGetValue("m_Father", out var pa) && fb.TryGetValue("m_Father", out var pb) && pa != pb)
                    {
                        Add("moved", b.PathOf(owner), "from " + ParentPath(a, da));
                        continue;
                    }

                    fa.Remove("m_Children");
                    fb.Remove("m_Children");
                }

                var edited = fb.Keys.Where(k => fa.TryGetValue(k, out var v) && v != fb[k]).ToList();
                var introduced = fb.Keys.Where(k => !fa.ContainsKey(k)).ToList();
                if (edited.Count > 0) Add("changed", b.PathOf(owner), ClassName(b, db) + ": " + string.Join(", ", edited));
                // Fields a script gained since the file was last saved: Unity writes them on save, nobody edited them.
                if (introduced.Count > 0) Add("unity", b.PathOf(owner), ClassName(b, db) + " fields written by Unity: " + string.Join(", ", introduced));
            }

            foreach (var da in a.Docs.Values)
            {
                if (da.Cls == 1 || da.Cls == 1001 || da.Stripped || b.Docs.ContainsKey(da.Id)) continue;
                string owner = a.OwnerGo(da);
                if (owner == null || removed.Contains(owner)) continue;
                Add("component removed", a.PathOf(owner), ClassName(a, da));
            }

            foreach (var (da, db) in changed)
            {
                if (db.Cls != 1001) continue;
                if (da == null)
                {
                    Add("added", b.PathOfInstance(db), "prefab");
                    continue;
                }

                var old = new HashSet<string>(Modification.Matches(a.Body(da)).Cast<Match>().Select(m => m.Value));
                var paths = Modification.Matches(b.Body(db)).Cast<Match>().Where(m => !old.Contains(m.Value))
                    .Select(m => m.Groups[1].Value).Distinct().ToList();
                Add("override", b.PathOfInstance(db), paths.Count > 0 ? string.Join(", ", paths) : "overrides removed");
            }

            foreach (var da in a.Docs.Values.Where(d => d.Cls == 1001 && !b.Docs.ContainsKey(d.Id)))
                Add("removed", a.PathOfInstance(da), "prefab");

            return changes;
        }

        private static string Lf(string text) => string.IsNullOrEmpty(text) ? "" : text.IndexOf('\r') >= 0 ? text.Replace("\r\n", "\n") : text;

        /// <summary>
        /// Puts together a save made from an old copy with what others saved meanwhile, object by object.
        /// <paramref name="seen"/> is the version the saver last saw, <paramref name="current"/> the file just before its
        /// save (others' changes included), <paramref name="saved"/> what it saved. For each object:
        /// changed only by the saver → its version; changed only by others → theirs; changed by both → conflict.
        /// The saver may not change objects for which <paramref name="othersOwn"/> is true (parts held by others).
        /// Returns false with the reason when it can't merge safely; nothing is written then.
        /// </summary>
        internal static bool TryMerge(string seen, string current, string saved, Func<string, bool> othersOwn,
                                      out string merged, out string problem)
        {
            merged = null;
            problem = null;
            var o = new Model(Lf(seen));
            var c = new Model(Lf(current));
            var s = new Model(Lf(saved));

            bool Same(Model m1, Doc d1, Model m2, Doc d2) =>
                d1 == null ? d2 == null : d2 != null && m1.SameBody(d1, m2, d2) && d1.Cls == d2.Cls;

            var chosen = new Dictionary<string, (Model m, Doc d)>();
            var mine = new List<(Model m, Doc d)>();
            foreach (var id in o.Docs.Keys.Union(c.Docs.Keys).Union(s.Docs.Keys))
            {
                o.Docs.TryGetValue(id, out var od);
                c.Docs.TryGetValue(id, out var cd);
                s.Docs.TryGetValue(id, out var sd);

                if (Same(s, sd, c, cd)) { if (cd != null) chosen[id] = (c, cd); continue; }        // nothing to merge
                if (Same(s, sd, o, od)) { if (cd != null) chosen[id] = (c, cd); continue; }        // only others changed it
                if (Same(c, cd, o, od))                                                              // only the saver changed it
                {
                    var (pm, pd) = sd != null ? (s, sd) : (o, od);
                    string path = pm.ObjectPath(pd);
                    if (path != null && othersOwn(path))
                    {
                        problem = $"your save also {(sd == null ? "removed" : od == null ? "added" : "changed")} {path}, which belongs to a part another agent holds";
                        return false;
                    }

                    if (sd != null) { chosen[id] = (s, sd); mine.Add((s, sd)); }
                    continue;
                }

                string where = (sd != null ? s.ObjectPath(sd) : cd != null ? c.ObjectPath(cd) : null) ?? "object " + id;
                problem = $"{where} was changed both by you and by someone else since you last looked";
                return false;
            }

            // A changed object of the saver must not point at an object that is no longer there (deleted by someone else).
            foreach (var (m, d) in mine)
            {
                foreach (Match r in LocalRef.Matches(m.Body(d)))
                {
                    string target = r.Groups[1].Value;
                    if (target == "0" || chosen.ContainsKey(target)) continue;
                    problem = $"{m.ObjectPath(d) ?? "an object"} points at object {target}, which someone else removed";
                    return false;
                }
            }

            // Keep the saved file's order; objects only others added go at the end (Unity does not depend on the order).
            var sb = new StringBuilder(s.Text.Length + 1024);
            sb.Append(s.Preamble);
            var written = new HashSet<string>();
            foreach (var d in s.Docs.Values.OrderBy(d => d.HeaderStart))
            {
                if (!chosen.TryGetValue(d.Id, out var pick)) continue;
                sb.Append(EndWithNewline(pick.m.Whole(pick.d)));
                written.Add(d.Id);
            }

            foreach (var d in c.Docs.Values.OrderBy(d => d.HeaderStart))
            {
                if (written.Contains(d.Id) || !chosen.TryGetValue(d.Id, out var pick)) continue;
                sb.Append(EndWithNewline(pick.m.Whole(pick.d)));
            }

            merged = sb.ToString();
            return true;
        }

        private static readonly Regex LocalRef = new Regex(@"\{fileID: (-?\d+)\}");

        private static string EndWithNewline(string s) => s.EndsWith("\n", StringComparison.Ordinal) ? s : s + "\n";

        /// <summary>
        /// The changes as short text for an agent: a path prefix shared by all lines is written once, so a change
        /// deep in a big prefab does not repeat the same long path on every line.
        /// </summary>
        internal static string Format(IReadOnlyList<AssetChange> changes, int maxLines = 40)
        {
            if (changes.Count == 0) return "no changes";
            string prefix = CommonPrefix(changes.Select(c => c.Path).ToList());
            var sb = new StringBuilder();
            sb.Append(changes.Count).Append(changes.Count == 1 ? " change" : " changes");
            if (prefix.Length > 0) sb.Append(" under ").Append(prefix);
            sb.Append(':');
            foreach (var c in changes.Take(maxLines))
            {
                string path = prefix.Length > 0 ? c.Path.Substring(Math.Min(c.Path.Length, prefix.Length + 1)) : c.Path;
                sb.Append("\n- ").Append(c.Kind).Append(' ').Append(path.Length == 0 ? "(itself)" : path);
                if (!string.IsNullOrEmpty(c.Detail)) sb.Append(" — ").Append(c.Detail);
            }

            if (changes.Count > maxLines) sb.Append("\n- … ").Append(changes.Count - maxLines).Append(" more");
            return sb.ToString();
        }

        private static string CommonPrefix(List<string> paths)
        {
            if (paths.Count < 2) return "";
            var first = paths[0].Split('/');
            int n = first.Length - 1; // never the whole path of the first line
            foreach (var p in paths.Skip(1))
            {
                var parts = p.Split('/');
                int i = 0;
                while (i < n && i < parts.Length - 1 && parts[i] == first[i]) i++;
                n = i;
            }

            return n >= 2 ? string.Join("/", first.Take(n)) : "";
        }

        private static string ParentPath(Model m, Doc transform)
        {
            string f = m.Ref(transform, "m_Father");
            if (f == null || f == "0") return "(root)";
            string parent = m.GoOfTransform(f);
            return parent != null ? m.PathOf(parent) : m.InstanceName(f);
        }

        private static Dictionary<string, string> Fields(string body)
        {
            var result = new Dictionary<string, string>();
            var ms = Field.Matches(body);
            for (int i = 0; i < ms.Count; i++)
            {
                int start = ms[i].Index;
                int end = i + 1 < ms.Count ? ms[i + 1].Index : body.Length;
                result[ms[i].Groups[1].Value] = body.Substring(start, end - start);
            }

            return result;
        }

        private static string ClassName(Model m, Doc d)
        {
            if (d.Cls == 114)
            {
                var g = ScriptGuid.Match(m.Value(d, "m_Script") ?? "");
                string name = g.Success ? NameOf(g.Groups[1].Value) : null;
                return name ?? "MonoBehaviour";
            }

            switch (d.Cls)
            {
                case 4: return "Transform";
                case 20: return "Camera";
                case 23: return "MeshRenderer";
                case 33: return "MeshFilter";
                case 82: return "AudioSource";
                case 212: return "SpriteRenderer";
                case 222: return "CanvasRenderer";
                case 223: return "Canvas";
                case 224: return "RectTransform";
                case 225: return "CanvasGroup";
                default: return "component " + d.Cls;
            }
        }
    }
}
#endif

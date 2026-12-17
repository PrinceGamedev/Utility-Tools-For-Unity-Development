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

        private static readonly Regex Header = new Regex(@"^--- !u!(\d+) &(-?\d+)( stripped)?$", RegexOptions.Multiline);
        private static readonly Regex Field = new Regex(@"^  (\w+):", RegexOptions.Multiline);
        private static readonly Regex GameObjectRef = new Regex(@"m_GameObject: \{fileID: (-?\d+)\}");
        private static readonly Regex FatherRef = new Regex(@"m_Father: \{fileID: (-?\d+)\}");
        private static readonly Regex NameField = new Regex(@"m_Name: (.*)");
        private static readonly Regex InstanceRef = new Regex(@"m_PrefabInstance: \{fileID: (-?\d+)\}");
        private static readonly Regex TransformParent = new Regex(@"m_TransformParent: \{fileID: (-?\d+)\}");
        private static readonly Regex Modification = new Regex(@"propertyPath: (\S+)\s+value: (.*)");
        private static readonly Regex ScriptGuid = new Regex(@"m_Script: \{fileID: -?\d+, guid: (\w+)");
        private static readonly Regex SourcePrefab = new Regex(@"m_SourcePrefab: \{fileID: -?\d+, guid: (\w+)");

        private sealed class Doc
        {
            public int Cls;
            public string Id;
            public string Body;
            public bool Stripped;
        }

        private sealed class Model
        {
            public readonly Dictionary<string, Doc> Docs = new Dictionary<string, Doc>();
            public readonly Dictionary<string, string> GoName = new Dictionary<string, string>();
            public readonly Dictionary<string, string> GoOfTransform = new Dictionary<string, string>();
            public readonly Dictionary<string, string> TransformOfGo = new Dictionary<string, string>();
            public readonly Dictionary<string, string> Father = new Dictionary<string, string>();
            public readonly Dictionary<string, string> OwnerGo = new Dictionary<string, string>();

            public string PathOf(string go)
            {
                var parts = new List<string>();
                int guard = 0;
                while (go != null && guard++ < 500)
                {
                    parts.Add(GoName.TryGetValue(go, out var n) ? n : "?");
                    if (!TransformOfGo.TryGetValue(go, out var tr) || !Father.TryGetValue(tr, out var f) || f == "0") break;
                    go = null;
                    while (!GoOfTransform.ContainsKey(f) && guard++ < 500)
                    {
                        // The parent is inside a nested prefab: name the instance, then go on from where it sits.
                        parts.Add(InstanceName(f));
                        var up = ParentOfInstance(f);
                        if (up == null) { f = null; break; }
                        f = up;
                    }

                    if (f != null) GoOfTransform.TryGetValue(f, out go);
                }

                parts.Reverse();
                return string.Join("/", parts);
            }

            public string InstanceDocOf(string strippedTransform)
            {
                if (!Docs.TryGetValue(strippedTransform, out var d)) return null;
                var m = InstanceRef.Match(d.Body);
                return m.Success ? m.Groups[1].Value : null;
            }

            public string ParentOfInstance(string strippedTransform)
            {
                string inst = InstanceDocOf(strippedTransform);
                if (inst == null || !Docs.TryGetValue(inst, out var doc)) return null;
                var p = TransformParent.Match(doc.Body);
                return p.Success && p.Groups[1].Value != "0" ? p.Groups[1].Value : null;
            }

            public string InstanceName(string strippedTransform)
            {
                string inst = InstanceDocOf(strippedTransform);
                return inst != null && Docs.TryGetValue(inst, out var doc) ? NameOfInstance(doc) : "?";
            }

            public string NameOfInstance(Doc instance)
            {
                foreach (Match m in Modification.Matches(instance.Body))
                    if (m.Groups[1].Value == "m_Name") return m.Groups[2].Value.Trim();
                var src = SourcePrefab.Match(instance.Body);
                string name = src.Success ? NameOf(src.Groups[1].Value) : null;
                return name ?? "(prefab " + instance.Id + ")";
            }

            /// <summary>Where a nested prefab sits: the path of its parent object plus its own name.</summary>
            public string PathOfInstance(Doc instance)
            {
                string name = NameOfInstance(instance);
                var p = TransformParent.Match(instance.Body);
                if (p.Success && GoOfTransform.TryGetValue(p.Groups[1].Value, out var parentGo)) return PathOf(parentGo) + "/" + name;
                return name;
            }
        }

        /// <summary>The changes from <paramref name="before"/> to <paramref name="after"/>.</summary>
        internal static List<AssetChange> Diff(string before, string after)
        {
            // git may check a file out with CRLF while Unity saves LF: compare content, not line endings.
            var a = Parse((before ?? "").Replace("\r\n", "\n"));
            var b = Parse((after ?? "").Replace("\r\n", "\n"));
            var changes = new List<AssetChange>();
            void Add(string kind, string path, string detail = null) => changes.Add(new AssetChange { Kind = kind, Path = path, Detail = detail });

            var added = new HashSet<string>(b.GoName.Keys.Where(k => !a.GoName.ContainsKey(k)));
            var removed = new HashSet<string>(a.GoName.Keys.Where(k => !b.GoName.ContainsKey(k)));
            foreach (var g in added) if (!Under(b, g, added)) Add("added", b.PathOf(g));
            foreach (var g in removed) if (!Under(a, g, removed)) Add("removed", a.PathOf(g));

            foreach (var g in b.GoName.Keys.Where(a.GoName.ContainsKey))
            {
                if (a.GoName[g] != b.GoName[g]) Add("renamed", b.PathOf(g), "from " + a.GoName[g]);
                var fa = Fields(a.Docs[g].Body);
                var fb = Fields(b.Docs[g].Body);
                if (fa.TryGetValue("m_IsActive", out var x) && fb.TryGetValue("m_IsActive", out var y) && x != y)
                    Add("changed", b.PathOf(g), y.Contains(": 1") ? "turned on" : "turned off");
            }

            foreach (var db in b.Docs.Values)
            {
                if (db.Cls == 1 || db.Cls == 1001 || db.Stripped || !b.OwnerGo.TryGetValue(db.Id, out var owner) || added.Contains(owner)) continue;
                if (!a.Docs.TryGetValue(db.Id, out var da))
                {
                    Add("component added", b.PathOf(owner), ClassName(db));
                    continue;
                }

                var fa = Fields(da.Body);
                var fb = Fields(db.Body);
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
                if (edited.Count > 0) Add("changed", b.PathOf(owner), ClassName(db) + ": " + string.Join(", ", edited));
                // Fields a script gained since the file was last saved: Unity writes them on save, nobody edited them.
                if (introduced.Count > 0) Add("unity", b.PathOf(owner), ClassName(db) + " fields written by Unity: " + string.Join(", ", introduced));
            }

            foreach (var da in a.Docs.Values)
            {
                if (da.Cls == 1 || da.Cls == 1001 || da.Stripped || b.Docs.ContainsKey(da.Id)) continue;
                if (!a.OwnerGo.TryGetValue(da.Id, out var owner) || removed.Contains(owner)) continue;
                Add("component removed", a.PathOf(owner), ClassName(da));
            }

            foreach (var db in b.Docs.Values.Where(d => d.Cls == 1001))
            {
                if (!a.Docs.TryGetValue(db.Id, out var da))
                {
                    Add("added", b.PathOfInstance(db), "prefab");
                    continue;
                }

                if (da.Body == db.Body) continue;
                var old = new HashSet<string>(Modification.Matches(da.Body).Cast<Match>().Select(m => m.Value));
                var paths = Modification.Matches(db.Body).Cast<Match>().Where(m => !old.Contains(m.Value))
                    .Select(m => m.Groups[1].Value).Distinct().ToList();
                Add("override", b.PathOfInstance(db), paths.Count > 0 ? string.Join(", ", paths) : "overrides removed");
            }

            foreach (var da in a.Docs.Values.Where(d => d.Cls == 1001 && !b.Docs.ContainsKey(d.Id)))
                Add("removed", a.PathOfInstance(da), "prefab");

            return changes;
        }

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

        private static Model Parse(string text)
        {
            var m = new Model();
            var heads = Header.Matches(text);
            for (int i = 0; i < heads.Count; i++)
            {
                int start = heads[i].Index + heads[i].Length;
                int end = i + 1 < heads.Count ? heads[i + 1].Index : text.Length;
                var d = new Doc
                {
                    Cls = int.Parse(heads[i].Groups[1].Value),
                    Id = heads[i].Groups[2].Value,
                    Stripped = heads[i].Groups[3].Success,
                    Body = text.Substring(start, end - start)
                };
                m.Docs[d.Id] = d;
            }

            foreach (var d in m.Docs.Values)
            {
                if (d.Cls == 1)
                {
                    var n = NameField.Match(d.Body);
                    m.GoName[d.Id] = n.Success ? n.Groups[1].Value.Trim() : "";
                    continue;
                }

                var go = GameObjectRef.Match(d.Body);
                if (go.Success && go.Groups[1].Value != "0") m.OwnerGo[d.Id] = go.Groups[1].Value;
                if (d.Cls != 4 && d.Cls != 224) continue;
                if (go.Success)
                {
                    m.GoOfTransform[d.Id] = go.Groups[1].Value;
                    m.TransformOfGo[go.Groups[1].Value] = d.Id;
                }

                var f = FatherRef.Match(d.Body);
                if (f.Success) m.Father[d.Id] = f.Groups[1].Value;
            }

            return m;
        }

        private static bool Under(Model m, string go, HashSet<string> set)
        {
            for (int guard = 0; guard < 500; guard++)
            {
                if (!m.TransformOfGo.TryGetValue(go, out var tr) || !m.Father.TryGetValue(tr, out var f) || f == "0" ||
                    !m.GoOfTransform.TryGetValue(f, out var parent)) return false;
                if (set.Contains(parent)) return true;
                go = parent;
            }

            return false;
        }

        private static string ParentPath(Model m, Doc transform)
        {
            var f = FatherRef.Match(transform.Body);
            if (!f.Success || f.Groups[1].Value == "0") return "(root)";
            return m.GoOfTransform.TryGetValue(f.Groups[1].Value, out var parent) ? m.PathOf(parent) : m.InstanceName(f.Groups[1].Value);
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

        private static string ClassName(Doc d)
        {
            if (d.Cls == 114)
            {
                var g = ScriptGuid.Match(d.Body);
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

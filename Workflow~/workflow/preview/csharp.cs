// Turns a plain C# file into JavaScript for a preview page, so that a screen's logic is written once and is the same in Unity.
// Built and run by build.py with the C# compiler that comes with every Unity. It knows the types (from the compiler itself), so whole numbers divide, round and
// overflow as in C#. What it can't turn exactly is an error with file and line, never a guess.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

static class Program
{
    static int Main(string[] files)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        var options = new CSharpParseOptions(LanguageVersion.CSharp9, preprocessorSymbols: new[] { "PREVIEW_PAGE" });
        var trees = files.Select(f => CSharpSyntaxTree.ParseText(File.ReadAllText(f), options, f)).ToList();
        string runtime = Path.GetDirectoryName(typeof(object).Assembly.Location);
        var known = new[] { "System.Private.CoreLib", "System.Runtime", "System.Collections", "System.Linq", "System.Console", "netstandard" }.Select(n => MetadataReference.CreateFromFile(Path.Combine(runtime, n + ".dll")));
        // The page's side of IScreen. The same as Runtime/IScreen.cs of the package; a test compares them.
        trees.Insert(0, CSharpSyntaxTree.ParseText("using System; namespace UtilityTools.Motion { public interface IScreen { event Action<string> Clicked; void Show(string state, string moment = null, Action done = null); " +
            "void Play(string moment, Action done = null); void SetText(string part, string text); void SetNumber(string part, float from, float to); } }", options));
        var compilation = CSharpCompilation.Create("logic", trees, known, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var problems = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => Place(d.Location) + d.GetMessage(CultureInfo.InvariantCulture) + Hint(d)).ToList();
        var writer = new Writer(compilation, problems);
        string code = problems.Count == 0 ? writer.All(trees.Skip(1)) : "";
        foreach (string problem in problems.Distinct().Take(20)) Console.Error.WriteLine(problem);
        if (problems.Count > 0) return 1;
        Console.Write(code);
        return 0;
    }

    static string Hint(Diagnostic d) => d.GetMessage(CultureInfo.InvariantCulture).Contains("Unity") ? ". Logic for a page knows nothing of Unity: only plain C#, IScreen and your own interfaces" : "";

    internal static string Place(Location at)
    {
        var p = at.GetLineSpan();
        return p.IsValid ? $"{Path.GetFileName(p.Path)}:{p.StartLinePosition.Line + 1}: " : "";
    }
}

sealed class Writer
{
    readonly Compilation m_All;
    readonly List<string> m_Problems;
    SemanticModel m_Model;
    Stack<List<string>> m_Declare = new Stack<List<string>>();
    int m_Temp;

    // What the page's helpers (csharp.js) have for lists, arrays and sequences.
    static readonly HashSet<string> s_Sequence = new HashSet<string>
    {
        "Add", "AddRange", "Insert", "Remove", "RemoveAt", "RemoveAll", "Clear", "Contains", "IndexOf", "Find", "FindAll", "FindIndex", "Exists", "ForEach", "Reverse", "ToArray", "ToList", "Any", "All", "Where", "Select", "SelectMany",
        "Sum", "Min", "Max", "Count", "First", "FirstOrDefault", "Last", "LastOrDefault", "Take", "Skip", "Distinct", "Concat", "OrderBy", "OrderByDescending", "ThenBy", "ThenByDescending", "Enqueue", "Dequeue", "Peek", "Push", "Pop",
        "SequenceEqual", "GetRange", "Sort", "Average", "Range", "Repeat"
    };

    public Writer(Compilation all, List<string> problems) => (m_All, m_Problems) = (all, problems);

    string No(SyntaxNode at, string why)
    {
        m_Problems.Add(Program.Place(at.GetLocation()) + why);
        return "null";
    }

    ITypeSymbol Type(ExpressionSyntax e) => m_Model.GetTypeInfo(e).Type ?? m_Model.GetTypeInfo(e).ConvertedType;
    static bool Is(ITypeSymbol t, params SpecialType[] any) => t != null && any.Contains(t.SpecialType);
    static bool IsWhole(ITypeSymbol t) => Is(t, SpecialType.System_Int32, SpecialType.System_Int64);
    static bool IsEnum(ITypeSymbol t) => t?.TypeKind == TypeKind.Enum;
    static bool IsMap(ITypeSymbol t) => t?.OriginalDefinition.ToDisplayString().StartsWith("System.Collections.Generic.Dictionary<") == true || t?.OriginalDefinition.ToDisplayString().StartsWith("System.Collections.Generic.IReadOnlyDictionary<") == true;
    static bool IsSet(ITypeSymbol t) => t?.OriginalDefinition.ToDisplayString().StartsWith("System.Collections.Generic.HashSet<") == true;
    static bool IsHere(ISymbol s) => s != null && s.Locations.Any(l => l.IsInSource);

    static string ClassName(ITypeSymbol t) => t.ContainingType != null ? ClassName(t.ContainingType) + "_" + t.Name : t.Name;

    static readonly HashSet<string> s_Reserved = new HashSet<string> { "arguments", "await", "debugger", "delete", "eval", "export", "extends", "function", "import", "instanceof", "let", "package", "super", "typeof", "undefined", "var", "with", "yield", "window", "document" };
    static string Name(string n) => (n = n.TrimStart('@')) is var x && s_Reserved.Contains(x) ? x + "_" : x;
    static string Quote(string s) => System.Text.Json.JsonSerializer.Serialize(s);

    // ---------------------------------------------------------------- types
    public string All(IEnumerable<SyntaxTree> trees)
    {
        var types = trees.SelectMany(t => t.GetRoot().DescendantNodes().OfType<BaseTypeDeclarationSyntax>()).ToList();
        var made = new List<(INamedTypeSymbol symbol, string code)>();
        foreach (var type in types)
        {
            m_Model = m_All.GetSemanticModel(type.SyntaxTree);
            var symbol = (INamedTypeSymbol)m_Model.GetDeclaredSymbol(type);
            switch (type)
            {
                case EnumDeclarationSyntax _: made.Add((symbol, $"const {ClassName(symbol)} = {{ {string.Join(", ", symbol.GetMembers().OfType<IFieldSymbol>().Where(f => f.HasConstantValue).Select(f => $"{f.ConstantValue}: {Quote(f.Name)}"))} }};")); break;
                case InterfaceDeclarationSyntax _: break;
                case ClassDeclarationSyntax c:
                    if (c.Modifiers.Any(SyntaxKind.PartialKeyword)) No(c, "partial classes can't be used on a page: keep the class in one piece");
                    made.Add((symbol, Class(c, symbol)));
                    break;
                case StructDeclarationSyntax s when s.Modifiers.Any(SyntaxKind.ReadOnlyKeyword): made.Add((symbol, Class(s, symbol))); break;
                default: No(type, $"{type.Identifier}: a struct is copied when it is given away, which JavaScript can't. Make it a class or a readonly struct"); break;
            }
        }

        // A class comes after the one it is made from.
        int Depth(INamedTypeSymbol t) => t.BaseType != null && IsHere(t.BaseType) ? 1 + Depth(t.BaseType) : 0;
        var names = made.Where(m => m.symbol.TypeKind != TypeKind.Enum).Select(m => ClassName(m.symbol));
        return string.Join("\n", made.OrderBy(m => m.symbol.TypeKind == TypeKind.Enum ? -1 : Depth(m.symbol)).Select(m => m.code)) + $"\nreturn {{ {string.Join(", ", names)} }};\n";
    }

    string Class(TypeDeclarationSyntax c, INamedTypeSymbol symbol)
    {
        var text = new StringBuilder();
        var from = symbol.BaseType != null && IsHere(symbol.BaseType) ? symbol.BaseType : null;
        text.Append($"class {ClassName(symbol)}{(from != null ? " extends " + ClassName(from) : "")} {{\n");
        var seen = new HashSet<string>();
        bool hasConstructor = false;
        foreach (var member in c.Members)
        {
            switch (member)
            {
                case BaseTypeDeclarationSyntax _:
                case DelegateDeclarationSyntax _: break;
                case FieldDeclarationSyntax f:
                    foreach (var v in f.Declaration.Variables) Field(f.Modifiers, v.Identifier.Text, v.Initializer?.Value, (m_Model.GetDeclaredSymbol(v) as IFieldSymbol)?.Type);
                    break;
                case EventFieldDeclarationSyntax e:
                    foreach (var v in e.Declaration.Variables)
                    {
                        string n = v.Identifier.Text;
                        text.Append($"  {n} = null;\n  add_{n}(f) {{ this.{n} = $add(this.{n}, f); }}\n  remove_{n}(f) {{ this.{n} = $remove(this.{n}, f); }}\n");
                    }

                    break;
                case PropertyDeclarationSyntax p: Property(p); break;
                case MethodDeclarationSyntax m:
                    if (m.Modifiers.Any(SyntaxKind.AbstractKeyword)) break;
                    if (!seen.Add(m.Identifier.Text)) No(m, $"{m.Identifier}: two methods of one name. Give them different names");
                    text.Append($"  {(m.Modifiers.Any(SyntaxKind.StaticKeyword) ? "static " : "")}{m.Identifier.Text}({Parameters(m.ParameterList)}) {Body(m.Body, m.ExpressionBody, !m.ReturnType.ToString().Equals("void"))}\n");
                    if (m.Modifiers.Any(SyntaxKind.AsyncKeyword)) No(m, "async can't be used on a page. Give a callback instead");
                    if (m.DescendantNodes().OfType<YieldStatementSyntax>().Any()) No(m, "yield can't be used on a page. Return a list");
                    break;
                case ConstructorDeclarationSyntax k:
                    if (k.Modifiers.Any(SyntaxKind.StaticKeyword)) { No(k, "a static constructor can't be used on a page. Set the fields where they are declared"); break; }
                    if (hasConstructor) No(k, "two constructors. Use one with optional values");
                    hasConstructor = true;
                    if (k.Initializer?.ThisOrBaseKeyword.IsKind(SyntaxKind.ThisKeyword) == true) No(k, ": this(…) can't be used on a page. Use one constructor with optional values");
                    string super = from == null ? "" : $"super({(k.Initializer != null ? Arguments(k.Initializer.ArgumentList, m_Model.GetSymbolInfo(k.Initializer).Symbol as IMethodSymbol) : "")}); ";
                    string body = Body(k.Body, k.ExpressionBody, false);
                    text.Append($"  constructor({Parameters(k.ParameterList)}) {{ {super}{body.Substring(1)}\n");
                    break;
                default: No(member, "this kind of member can't be used on a page: " + member.ToString().Split('\n')[0].Trim()); break;
            }
        }

        return text.Append("}").ToString();

        void Field(SyntaxTokenList how, string name, ExpressionSyntax value, ITypeSymbol type)
        {
            bool isStatic = how.Any(SyntaxKind.StaticKeyword) || how.Any(SyntaxKind.ConstKeyword);
            text.Append($"  {(isStatic ? "static " : "")}{name} = {(value != null ? Expression(value) : Default(type))};\n");
        }

        void Property(PropertyDeclarationSyntax p)
        {
            string name = p.Identifier.Text, isStatic = p.Modifiers.Any(SyntaxKind.StaticKeyword) ? "static " : "";
            if (p.Modifiers.Any(SyntaxKind.AbstractKeyword)) return;
            if (p.ExpressionBody != null) { text.Append($"  {isStatic}get {name}() {Body(null, p.ExpressionBody, true)}\n"); return; }
            if (p.AccessorList.Accessors.All(a => a.Body == null && a.ExpressionBody == null)) { Field(p.Modifiers, name, p.Initializer?.Value, m_Model.GetTypeInfo(p.Type).Type); return; }
            foreach (var a in p.AccessorList.Accessors)
                text.Append(a.IsKind(SyntaxKind.GetAccessorDeclaration) ? $"  {isStatic}get {name}() {Body(a.Body, a.ExpressionBody, true)}\n" : $"  {isStatic}set {name}(value) {Body(a.Body, a.ExpressionBody, false)}\n");
        }
    }

    static string Default(ITypeSymbol t)
    {
        if (t == null || t.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T) return "null";
        if (t.SpecialType == SpecialType.System_Boolean) return "false";
        if (t.SpecialType == SpecialType.System_Char) return "\"\\0\"";
        return t.IsValueType && !t.IsTupleType ? "0" : "null";
    }

    string Parameters(BaseParameterListSyntax list) => string.Join(", ", list.Parameters.Select(p =>
    {
        if (p.Modifiers.Any(m => m.IsKind(SyntaxKind.RefKeyword) || m.IsKind(SyntaxKind.OutKeyword) || m.IsKind(SyntaxKind.ParamsKeyword))) No(p, "ref, out and params can't be used on a page. Return what is needed, or give a list");
        return Name(p.Identifier.Text) + (p.Default != null ? " = " + Expression(p.Default.Value) : "");
    }));

    string Body(BlockSyntax block, ArrowExpressionClauseSyntax arrow, bool returns)
    {
        if (block != null) return Statement(block);
        return Hoisted(() => arrow == null ? "" : returns ? $"return {Expression(arrow.Expression)};" : Expression(arrow.Expression) + ";");
    }

    /// <summary>C# can declare a variable inside an expression (out var x, is T x). JavaScript needs it before the statement.</summary>
    string Hoisted(Func<string> make)
    {
        m_Declare.Push(new List<string>());
        string code = make();
        var names = m_Declare.Pop().Distinct().ToList();
        return names.Count > 0 ? $"{{ let {string.Join(", ", names)}; {code} }}" : $"{{ {code} }}";
    }

    // ---------------------------------------------------------------- statements
    string Statement(StatementSyntax s)
    {
        if (s is BlockSyntax block) return "{\n" + string.Join("\n", block.Statements.OrderBy(x => x is LocalFunctionStatementSyntax ? 0 : 1).Select(Statement)) + "\n}"; // a function inside can be used before it is written;
        m_Declare.Push(new List<string>());
        string code = Plain(s);
        var names = m_Declare.Pop().Distinct().ToList();
        return names.Count > 0 ? $"let {string.Join(", ", names)}; {code}" : code;
    }

    string Plain(StatementSyntax s)
    {
        switch (s)
        {
            case ExpressionStatementSyntax e: return Effect(e.Expression) + ";";
            case LocalDeclarationStatementSyntax d: return Declaration(d.Declaration) + ";";
            case ReturnStatementSyntax r: return r.Expression == null ? "return;" : $"return {Expression(r.Expression)};";
            case IfStatementSyntax i: return $"if ({Expression(i.Condition)}) {Braced(i.Statement)}{(i.Else != null ? " else " + (i.Else.Statement is IfStatementSyntax ? Statement(i.Else.Statement) : Braced(i.Else.Statement)) : "")}";
            case WhileStatementSyntax w: return $"while ({Expression(w.Condition)}) {Braced(w.Statement)}";
            case DoStatementSyntax d: return $"do {Braced(d.Statement)} while ({Expression(d.Condition)});";
            case ForStatementSyntax f: return $"for ({(f.Declaration != null ? Declaration(f.Declaration) : string.Join(", ", f.Initializers.Select(Effect)))}; {(f.Condition != null ? Expression(f.Condition) : "")}; {string.Join(", ", f.Incrementors.Select(Effect))}) {Braced(f.Statement)}";
            case ForEachStatementSyntax f: return $"for (const {Name(f.Identifier.Text)} of $each({Expression(f.Expression)})) {Braced(f.Statement)}";
            case ForEachVariableStatementSyntax f: return $"for (const {Expression(f.Variable)} of $each({Expression(f.Expression)})) {Braced(f.Statement)}";
            case BreakStatementSyntax _: return "break;";
            case ContinueStatementSyntax _: return "continue;";
            case EmptyStatementSyntax _: return ";";
            case ThrowStatementSyntax t: return t.Expression == null ? No(s, "throw needs an exception here") : $"throw {Expression(t.Expression)};";
            case TryStatementSyntax t:
                if (t.Catches.Count > 1 || t.Catches.Any(c => c.Filter != null)) No(s, "one catch without a condition is all a page can do");
                string caught = t.Catches.Count == 0 ? "" : $" catch{(t.Catches[0].Declaration?.Identifier.Text is string n && n.Length > 0 ? $" ({Name(n)})" : "")} {Statement(t.Catches[0].Block)}";
                return $"try {Statement(t.Block)}{caught}{(t.Finally != null ? " finally " + Statement(t.Finally.Block) : "")}";
            case SwitchStatementSyntax w: return Switch(w);
            case LocalFunctionStatementSyntax l: return $"const {Name(l.Identifier.Text)} = ({Parameters(l.ParameterList)}) => {Body(l.Body, l.ExpressionBody, l.ReturnType.ToString() != "void")};";
            default: return No(s, "this can't be used on a page: " + s.ToString().Split('\n')[0].Trim());
        }
    }

    string Braced(StatementSyntax s) => s is BlockSyntax ? Statement(s) : "{ " + Statement(s) + " }";

    string Declaration(VariableDeclarationSyntax d) => "let " + string.Join(", ", d.Variables.Select(v => Name(v.Identifier.Text) + (v.Initializer != null ? " = " + Expression(v.Initializer.Value) : "")));

    string Switch(SwitchStatementSyntax w)
    {
        // Written as if / else, so every kind of case works. A break that leaves the switch leaves its label.
        string value = "$s" + m_Temp++, text = $"const {value} = {Expression(w.Expression)};\n{value}_: ", tail = "";
        var type = Type(w.Expression);
        var sections = w.Sections.OrderBy(s => s.Labels.Any(l => l is DefaultSwitchLabelSyntax) ? 1 : 0).ToList();
        for (int i = 0; i < sections.Count; i++)
        {
            var section = sections[i];
            string test = section.Labels.Any(l => l is DefaultSwitchLabelSyntax) ? "true" : string.Join(" || ", section.Labels.Select(l =>
                l is CaseSwitchLabelSyntax c ? $"{value} === {Expression(c.Value)}" : l is CasePatternSwitchLabelSyntax p ? $"({Pattern(p.Pattern, value, type)}{(p.WhenClause != null ? " && " + Expression(p.WhenClause.Condition) : "")})" : No(l, "this case can't be used on a page")));
            var body = section.Statements.Select(s => s is BlockSyntax b ? string.Join("\n", b.Statements.Select(Statement)) : Statement(s));
            text += $"{tail}if ({test}) {{\n{LeaveSwitch(section, string.Join("\n", body), value)}\n}}";
            tail = " else ";
        }

        return "{ " + text + " }";
    }

    // "break" directly in a switch would leave the loop around it, once the switch is an if.
    string LeaveSwitch(SwitchSectionSyntax section, string code, string value)
    {
        bool inLoop = section.DescendantNodes(n => !(n is ForStatementSyntax || n is ForEachStatementSyntax || n is WhileStatementSyntax || n is DoStatementSyntax || n is SwitchStatementSyntax && n != section)).OfType<BreakStatementSyntax>().Any();
        if (!inLoop) return code;
        var own = section.DescendantNodes().OfType<BreakStatementSyntax>().Where(b => b.Ancestors().First(a => a is ForStatementSyntax || a is ForEachStatementSyntax || a is WhileStatementSyntax || a is DoStatementSyntax || a is SwitchStatementSyntax) == section.Parent).ToList();
        int nested = section.DescendantNodes().OfType<BreakStatementSyntax>().Count() - own.Count;
        if (nested > 0) No(section, "a loop with break inside a case that also has its own break: put the loop into a method");
        return code.Replace("break;", $"break {value}_;");
    }

    // ---------------------------------------------------------------- expressions
    string Arguments(BaseArgumentListSyntax list, IMethodSymbol method)
    {
        if (list == null) return "";
        if (!list.Arguments.Any(a => a.NameColon != null) || method == null) return string.Join(", ", list.Arguments.Select(a => Expression(a.Expression)));
        var places = new string[method.Parameters.Length];
        for (int i = 0; i < list.Arguments.Count; i++)
        {
            var a = list.Arguments[i];
            int at = a.NameColon == null ? i : method.Parameters.ToList().FindIndex(p => p.Name == a.NameColon.Name.Identifier.Text);
            places[at] = Expression(a.Expression);
        }

        return string.Join(", ", places.Select(p => p ?? "undefined").Reverse().SkipWhile(p => p == "undefined").Reverse());
    }

    /// <summary>An expression whose value nobody uses.</summary>
    string Effect(ExpressionSyntax e)
    {
        if (e is PostfixUnaryExpressionSyntax p && (p.IsKind(SyntaxKind.PostIncrementExpression) || p.IsKind(SyntaxKind.PostDecrementExpression))) return Step(p.Operand, p.IsKind(SyntaxKind.PostIncrementExpression) ? "+" : "-");
        return Expression(e);
    }

    string Step(ExpressionSyntax target, string sign) => Assign(target, Number(Type(target), Expression(target), sign, "1", target));

    string Expression(ExpressionSyntax e)
    {
        var constant = m_Model.GetConstantValue(e);
        if (constant.HasValue && !(e is LiteralExpressionSyntax) && !IsEnum(Type(e)) && (constant.Value is int || constant.Value is float || constant.Value is double || constant.Value is long || constant.Value is string || constant.Value is bool)) return Literal(constant.Value, e);
        string code = Raw(e);
        // A whole number that becomes text, or a char that becomes a number, needs to be changed where C# does it silently.
        var info = m_Model.GetTypeInfo(e);
        if (info.Type?.SpecialType == SpecialType.System_Char && info.ConvertedType != null && IsWhole(info.ConvertedType)) return $"{code}.charCodeAt(0)";
        if (info.Type?.SpecialType == SpecialType.System_Int32 && info.ConvertedType?.SpecialType == SpecialType.System_Single) return $"Math.fround({code})";
        return code;
    }

    string Literal(object value, SyntaxNode at)
    {
        switch (value)
        {
            case null: return "null";
            case bool b: return b ? "true" : "false";
            case string s: return Quote(s);
            case char c: return Quote(c.ToString());
            case float f: return float.IsInfinity(f) || float.IsNaN(f) ? No(at, "endless numbers can't be used on a page") : ((double)f).ToString("R", CultureInfo.InvariantCulture);
            case double d: return d.ToString("R", CultureInfo.InvariantCulture);
            case int _:
            case long _: return Convert.ToString(value, CultureInfo.InvariantCulture);
            default: return No(at, $"numbers of the type {value.GetType().Name} can't be used on a page. Use int, long, float or double");
        }
    }

    string Raw(ExpressionSyntax e)
    {
        switch (e)
        {
            case LiteralExpressionSyntax l: return l.IsKind(SyntaxKind.DefaultLiteralExpression) ? Default(m_Model.GetTypeInfo(l).ConvertedType) : Literal(l.Token.Value, l);
            case DefaultExpressionSyntax d: return Default(m_Model.GetTypeInfo(d).Type);
            case ParenthesizedExpressionSyntax p: return $"({Expression(p.Expression)})";
            case CheckedExpressionSyntax u when u.IsKind(SyntaxKind.UncheckedExpression): return Expression(u.Expression);
            case ThisExpressionSyntax _: return "this";
            case BaseExpressionSyntax _: return "super";
            case IdentifierNameSyntax _:
            case GenericNameSyntax _: return Identifier((SimpleNameSyntax)e);
            case MemberAccessExpressionSyntax m: return Member(m);
            case InvocationExpressionSyntax i: return Call(i);
            case ElementAccessExpressionSyntax a: return Element(a.Expression, a.ArgumentList, Expression(a.Expression));
            case AssignmentExpressionSyntax a: return Assignment(a);
            case BinaryExpressionSyntax b: return Binary(b);
            case PrefixUnaryExpressionSyntax p: return Prefix(p);
            case PostfixUnaryExpressionSyntax p:
                if (p.IsKind(SyntaxKind.SuppressNullableWarningExpression)) return Expression(p.Operand);
                string before = "$b" + m_Temp++;
                m_Declare.Peek().Add(before);
                return $"({before} = {Expression(p.Operand)}, {Step(p.Operand, p.IsKind(SyntaxKind.PostIncrementExpression) ? "+" : "-")}, {before})";
            case ConditionalExpressionSyntax c: return $"({Expression(c.Condition)} ? {Expression(c.WhenTrue)} : {Expression(c.WhenFalse)})";
            case CastExpressionSyntax c: return Cast(c);
            case InterpolatedStringExpressionSyntax s:
                return "(" + string.Join(" + ", new[] { "\"\"" }.Concat(s.Contents.Select(c => c is InterpolatedStringTextSyntax t ? Quote(t.TextToken.ValueText) : Hole((InterpolationSyntax)c)))) + ")";
            case ObjectCreationExpressionSyntax o: return Create(o, o.ArgumentList, o.Initializer);
            case ImplicitObjectCreationExpressionSyntax o: return Create(o, o.ArgumentList, o.Initializer);
            case ArrayCreationExpressionSyntax a: return Array(a);
            case ImplicitArrayCreationExpressionSyntax a: return $"[{string.Join(", ", a.Initializer.Expressions.Select(Expression))}]";
            case InitializerExpressionSyntax i: return $"[{string.Join(", ", i.Expressions.Select(Expression))}]";
            case SimpleLambdaExpressionSyntax l: return $"(({Name(l.Parameter.Identifier.Text)}) => {Lambda(l)})";
            case ParenthesizedLambdaExpressionSyntax l: return $"(({Parameters(l.ParameterList)}) => {Lambda(l)})";
            case ConditionalAccessExpressionSyntax c: return Maybe(c);
            case TupleExpressionSyntax t: return t.Arguments.All(a => a.Expression is DeclarationExpressionSyntax || a.Expression is IdentifierNameSyntax) && t.Parent is AssignmentExpressionSyntax p2 && p2.Left == t ? $"[{string.Join(", ", t.Arguments.Select(a => Expression(a.Expression)))}]" : $"[{string.Join(", ", t.Arguments.Select(a => Expression(a.Expression)))}]";
            case DeclarationExpressionSyntax d: return Designation(d.Designation);
            case IsPatternExpressionSyntax i: return $"({Pattern(i.Pattern, Expression(i.Expression), Type(i.Expression))})";
            case SwitchExpressionSyntax w: return SwitchExpression(w);
            case ThrowExpressionSyntax t: return $"$throw({Expression(t.Expression)})";
            case TypeOfExpressionSyntax _: return No(e, "typeof can't be used on a page");
            default: return No(e, "this can't be used on a page: " + e);
        }
    }

    string Lambda(LambdaExpressionSyntax l)
    {
        if (l.Block != null) return Statement(l.Block);
        return Hoisted(() => l.ExpressionBody is AssignmentExpressionSyntax || l.ExpressionBody is PostfixUnaryExpressionSyntax ? Effect(l.ExpressionBody) + ";" : $"return {Expression(l.ExpressionBody)};");
    }

    string Designation(VariableDesignationSyntax d)
    {
        switch (d)
        {
            case SingleVariableDesignationSyntax s:
                bool declares = !(d.Ancestors().OfType<ForEachVariableStatementSyntax>().FirstOrDefault()?.Variable.Span.Contains(d.Span) ?? false);
                if (declares) m_Declare.Peek().Add(Name(s.Identifier.Text));
                return Name(s.Identifier.Text);
            case DiscardDesignationSyntax _: return "";
            case ParenthesizedVariableDesignationSyntax p: return $"[{string.Join(", ", p.Variables.Select(Designation))}]";
            default: return No(d, "this can't be used on a page");
        }
    }

    string Identifier(SimpleNameSyntax n)
    {
        var symbol = m_Model.GetSymbolInfo(n).Symbol;
        switch (symbol)
        {
            case ILocalSymbol _:
            case IParameterSymbol _: return Name(n.Identifier.Text);
            case IMethodSymbol m when m.MethodKind == MethodKind.LocalFunction: return Name(m.Name);
            case IMethodSymbol m: return n.Parent is InvocationExpressionSyntax i && i.Expression == n ? Owner(m) + m.Name : m.IsStatic ? Owner(m) + m.Name : $"$bound(this, {Quote(m.Name)})";
            case IFieldSymbol f when IsEnum(f.ContainingType): return Convert.ToString(f.ConstantValue, CultureInfo.InvariantCulture);
            case IFieldSymbol _:
            case IPropertySymbol _:
            case IEventSymbol _: return Owner(symbol) + symbol.Name;
            case INamedTypeSymbol t: return IsHere(t) ? ClassName(t) : t.Name;
            case IDiscardSymbol _: return "$_";
            default: return No(n, $"{n} can't be used on a page");
        }
    }

    static string Owner(ISymbol s) => s.IsStatic ? ClassName(s.ContainingType) + "." : "this.";

    string Member(MemberAccessExpressionSyntax m)
    {
        var symbol = m_Model.GetSymbolInfo(m).Symbol;
        if (symbol == null) return No(m, $"{m} can't be used on a page");
        if (symbol is IFieldSymbol f && IsEnum(f.ContainingType)) return Convert.ToString(f.ConstantValue, CultureInfo.InvariantCulture);
        if (symbol is IFieldSymbol tuple && tuple.ContainingType.IsTupleType) return $"{Expression(m.Expression)}[{tuple.ContainingType.TupleElements.ToList().FindIndex(t => t.Name == tuple.Name || t.CorrespondingTupleField?.Name == tuple.Name)}]";
        if (IsHere(symbol))
        {
            if (symbol is IMethodSymbol method && !(m.Parent is InvocationExpressionSyntax i && i.Expression == m)) return method.IsStatic ? $"{ClassName(method.ContainingType)}.{method.Name}" : $"$bound({Expression(m.Expression)}, {Quote(method.Name)})";
            return $"{Expression(m.Expression)}.{symbol.Name}";
        }

        string of = symbol.ContainingType.OriginalDefinition.ToDisplayString(), name = symbol.Name;
        if (symbol is IPropertySymbol)
        {
            string value = symbol.IsStatic ? "" : Expression(m.Expression);
            if (name == "Count" && (IsMap(Type(m.Expression)) || IsSet(Type(m.Expression)))) return value + ".size";
            if (name == "Count" || name == "Length") return of == "System.Array" && (Type(m.Expression) as IArrayTypeSymbol)?.Rank > 1 ? value + ".d.length" : value + ".length";
            if (name == "Keys" || name == "Values") return $"[...{value}.{name.ToLowerInvariant()}()]";
            if (name == "HasValue") return $"({value} !== null)";
            if (name == "Value" && of.StartsWith("System.Nullable") || of == "T?") return $"$value({value})";
            if (of.StartsWith("System.Collections.Generic.KeyValuePair")) return value + (name == "Key" ? "[0]" : "[1]");
            if (name == "Message" && of == "System.Exception") return value + ".message";
        }

        if (symbol is IFieldSymbol && of == "string" && name == "Empty") return "\"\"";
        if (symbol is IFieldSymbol && of == "System.Math" && name == "PI") return "Math.PI";
        return No(m, Unknown(of, name));
    }

    static string Unknown(string of, string name) => $"{of}.{name} can't be used on a page." + (of.StartsWith("System.DateTime") || of.StartsWith("System.TimeSpan") ? " Give the logic the time as a number (seconds)" : of == "System.Random" ? " Give the logic a Func<int, int> that draws a number, so that Unity and the page can each bring their own" : of.StartsWith("UnityEngine") ? " Logic knows nothing of Unity" : " Write it out, or keep it in the game's own script");

    string Call(InvocationExpressionSyntax i)
    {
        if (i.Expression is IdentifierNameSyntax word && word.Identifier.Text == "nameof" && m_Model.GetConstantValue(i).HasValue) return Quote((string)m_Model.GetConstantValue(i).Value);
        if (!(m_Model.GetSymbolInfo(i).Symbol is IMethodSymbol method)) return No(i, $"{i.Expression} can't be used on a page");
        string arguments = Arguments(i.ArgumentList, method);
        if (method.MethodKind == MethodKind.DelegateInvoke) return $"$call({string.Join(", ", new[] { Expression(i.Expression is MemberAccessExpressionSyntax d && d.Name.Identifier.Text == "Invoke" ? d.Expression : i.Expression), arguments }.Where(a => a != ""))})";
        if (IsHere(method.OriginalDefinition) || method.MethodKind == MethodKind.LocalFunction)
        {
            if (method.IsExtensionMethod && method.ReducedFrom != null) return $"{ClassName(method.ContainingType)}.{method.Name}({string.Join(", ", new[] { Expression(((MemberAccessExpressionSyntax)i.Expression).Expression), arguments }.Where(a => a != ""))})";
            return i.Expression is SimpleNameSyntax ? $"{Raw(i.Expression)}({arguments})" : $"{Expression(((MemberAccessExpressionSyntax)i.Expression).Expression)}.{method.Name}({arguments})";
        }

        var access = i.Expression as MemberAccessExpressionSyntax;
        return Known(i, method, access != null && !method.IsStatic || access != null && method.ReducedFrom != null ? Expression(access.Expression) : null, access == null ? null : Type(access.Expression), i.ArgumentList, arguments);
    }

    /// <summary>A method of .NET that the page has too.</summary>
    string Known(SyntaxNode at, IMethodSymbol method, string on, ITypeSymbol onType, ArgumentListSyntax list, string arguments)
    {
        string of = method.ContainingType.OriginalDefinition.ToDisplayString(), name = method.Name;
        var first = list.Arguments.Count > 0 ? list.Arguments[0].Expression : null;
        string More(string helper) => $"{helper}({string.Join(", ", new[] { on, arguments }.Where(a => !string.IsNullOrEmpty(a)))})";
        if (of == "System.Math")
        {
            bool whole = IsWhole(method.ReturnType);
            switch (name)
            {
                case "Min": case "Max": case "Abs": case "Sqrt": case "Sin": case "Cos": case "Tan": case "Atan2": case "Floor": case "Exp": case "Log": case "Sign": return $"Math.{name.ToLowerInvariant()}({arguments})";
                case "Ceiling": return $"Math.ceil({arguments})";
                case "Truncate": return $"Math.trunc({arguments})";
                case "Pow": return $"Math.pow({arguments})";
                case "Round" when list.Arguments.Count == 1: return $"$round({arguments})";
                case "Clamp": return $"$clamp({arguments})";
            }
        }

        if (of == "string")
        {
            switch (name)
            {
                case "IsNullOrEmpty": return $"(!{Expression(first)})";
                case "IsNullOrWhiteSpace": return $"(!({Expression(first)} || \"\").trim())";
                case "Join": return $"$join({arguments})";
                case "Contains": return $"{on}.includes({arguments})";
                case "StartsWith": case "EndsWith": case "IndexOf": case "Trim" when list.Arguments.Count == 0:
                    if (list.Arguments.Count > 1) break;
                    return $"{on}.{char.ToLowerInvariant(name[0]) + name.Substring(1)}({arguments})";
                case "Substring": return $"$substring({on}, {arguments})";
                case "ToUpperInvariant": case "ToUpper": return $"{on}.toUpperCase()";
                case "ToLowerInvariant": case "ToLower": return $"{on}.toLowerCase()";
                case "Replace": return $"{on}.split({Expression(first)}).join({Expression(list.Arguments[1].Expression)})";
                case "Split" when list.Arguments.Count == 1 && Is(Type(first), SpecialType.System_Char): return $"{on}.split({arguments})";
                case "ToString": return on;
                case "Equals": return $"({on} === {Expression(first)})";
            }
        }

        if (name == "ToString" && on != null) return Text(on, onType, first != null && m_Model.GetConstantValue(first).Value is string format ? format : first != null && Is(Type(first), SpecialType.System_String) ? No(at, "the format must be written out here") : null, at);
        if (name == "Equals" && on != null && onType != null && (onType.IsValueType && !onType.IsTupleType)) return $"({on} === {Expression(first)})";
        if ((of == "int" || of == "float") && name == "Parse") return of == "int" ? $"$int({arguments})" : $"$float({arguments})";
        if (IsMap(onType))
        {
            switch (name)
            {
                case "ContainsKey": return $"{on}.has({arguments})";
                case "Add": return $"$put({on}, {arguments}, true)";
                case "Remove" when list.Arguments.Count == 1: return $"{on}.delete({arguments})";
                case "Clear": return $"{on}.clear()";
                case "TryGetValue": return $"({Expression(list.Arguments[1].Expression)} = {on}.get({Expression(first)}) ?? {Default(((INamedTypeSymbol)onType).TypeArguments[1])}, {on}.has({Expression(first)}))";
            }
        }

        if (IsSet(onType))
        {
            switch (name)
            {
                case "Contains": return $"{on}.has({arguments})";
                case "Add": return $"$addNew({on}, {arguments})";
                case "Remove": return $"{on}.delete({arguments})";
                case "Clear": return $"{on}.clear()";
            }
        }

        if (of == "System.Array")
        {
            if (name == "GetLength") return $"$size({on}, {arguments})";
            if (name == "Clone") return $"$clone({on})";
            if (name == "IndexOf") return $"$l.IndexOf({arguments})";
            if (name == "Empty") return "[]";
        }

        if ((of.StartsWith("System.Collections.Generic.") || of == "System.Linq.Enumerable") && s_Sequence.Contains(name))
        {
            if (name == "Sort") return No(at, "Sort may order equal things differently in Unity. Use OrderBy(…).ToList(), which is the same everywhere");
            if (name == "Sum" || name == "Average" || name == "Min" || name == "Max") if (Is(method.ReturnType, SpecialType.System_Single)) return $"Math.fround({More("$l." + name)})";
            if (name.EndsWith("OrDefault")) return $"({More("$l." + name)} ?? {Default(method.ReturnType)})";
            return More("$l." + name);
        }

        return No(at, Unknown(of, name));
    }

    string Create(ExpressionSyntax at, ArgumentListSyntax list, InitializerExpressionSyntax initializer)
    {
        var type = Type(at);
        string arguments = Arguments(list, m_Model.GetSymbolInfo(at).Symbol as IMethodSymbol), of = type.OriginalDefinition.ToDisplayString();
        if (IsHere(type))
        {
            string made = $"new {ClassName(type)}({arguments})";
            return initializer == null ? made : $"Object.assign({made}, {{ {string.Join(", ", initializer.Expressions.Select(x => x is AssignmentExpressionSyntax a && a.Left is IdentifierNameSyntax n ? $"{n.Identifier.Text}: {Expression(a.Right)}" : No(x, "this can't be set here on a page")))} }})";
        }

        if (IsMap(type) || IsSet(type))
        {
            var key = ((INamedTypeSymbol)type).TypeArguments[0];
            if (!(key.SpecialType == SpecialType.System_String || IsWhole(key) || IsEnum(key) || Is(key, SpecialType.System_Char, SpecialType.System_Boolean) || key.IsReferenceType && IsHere(key))) No(at, $"{key} can't be a key on a page: use an int, a string or an enum, such as x + y * width");
            if (IsSet(type)) return $"new Set({(initializer != null ? Expression(initializer) : arguments == "" ? "" : arguments)})";
            if (arguments != "") return No(at, "copy a dictionary entry by entry on a page");
            return initializer == null ? "new Map()" : "new Map([" + string.Join(", ", initializer.Expressions.Select(x => x is AssignmentExpressionSyntax a && a.Left is ImplicitElementAccessSyntax k ? $"[{Expression(k.ArgumentList.Arguments[0].Expression)}, {Expression(a.Right)}]" : x is InitializerExpressionSyntax pair ? Expression(pair) : No(x, "this can't be used on a page"))) + "])";
        }

        if (of.StartsWith("System.Collections.Generic.List<") || of.StartsWith("System.Collections.Generic.Queue<") || of.StartsWith("System.Collections.Generic.Stack<"))
        {
            if (initializer != null) return Expression(initializer);
            bool isSize = list?.Arguments.Count == 1 && IsWhole(Type(list.Arguments[0].Expression));
            return arguments == "" || isSize ? "[]" : of.Contains("Stack<") ? No(at, "fill a stack one by one on a page") : $"[...$each({arguments})]";
        }

        for (var b = type; b != null; b = b.BaseType)
            if (b.ToDisplayString() == "System.Exception") return $"new Error({(list?.Arguments.Count > 0 ? Expression(list.Arguments[0].Expression) : Quote(type.Name))})";
        return No(at, Unknown(of, "new"));
    }

    string Array(ArrayCreationExpressionSyntax a)
    {
        if (a.Initializer != null && a.Type.RankSpecifiers[0].Rank == 1) return Expression(a.Initializer);
        var element = ((IArrayTypeSymbol)Type(a)).ElementType;
        var sizes = a.Type.RankSpecifiers[0].Sizes;
        if (a.Initializer != null || sizes.Any(s => s is OmittedArraySizeExpressionSyntax)) return No(a, "fill an array of two dimensions one by one on a page");
        return sizes.Count == 1 ? $"$array({Expression(sizes[0])}, {Default(element)})" : $"$grid([{string.Join(", ", sizes.Select(Expression))}], {Default(element)})";
    }

    string Element(ExpressionSyntax on, BracketedArgumentListSyntax list, string value)
    {
        var type = Type(on);
        string at = string.Join(", ", list.Arguments.Select(x => Expression(x.Expression)));
        if (IsMap(type)) return $"$key({value}, {at})";
        if (type is IArrayTypeSymbol { Rank: > 1 }) return $"$cell({value}, {at})";
        if (type.SpecialType == SpecialType.System_String || type is IArrayTypeSymbol || type.AllInterfaces.Any(t => t.Name == "IReadOnlyList" || t.Name == "IList") || type.Name == "IReadOnlyList" || type.Name == "IList")
            return list.Arguments[0].Expression is PrefixUnaryExpressionSyntax p && p.IsKind(SyntaxKind.IndexExpression) ? No(on, "[^1] can't be used on a page. Write [list.Count - 1]") : $"$at({value}, {at})";
        return No(on, $"[…] on {type} can't be used on a page");
    }

    string Assign(ExpressionSyntax target, string value)
    {
        while (target is ParenthesizedExpressionSyntax p) target = p.Expression;
        if (target is ElementAccessExpressionSyntax e)
        {
            string on = Expression(e.Expression), at = string.Join(", ", e.ArgumentList.Arguments.Select(x => Expression(x.Expression)));
            var type = Type(e.Expression);
            return IsMap(type) ? $"$put({on}, {at}, {value})" : type is IArrayTypeSymbol { Rank: > 1 } ? $"$setCell({on}, [{at}], {value})" : $"$set({on}, {at}, {value})";
        }

        if (target is MemberAccessExpressionSyntax m && m_Model.GetSymbolInfo(m).Symbol is IFieldSymbol f && f.ContainingType.IsTupleType) return No(target, "a value of (a, b) can't be changed on a page. Make a new pair");
        return $"{Expression(target)} = {value}";
    }

    string Assignment(AssignmentExpressionSyntax a)
    {
        if (m_Model.GetSymbolInfo(a.Left).Symbol is IEventSymbol happens)
        {
            string on = a.Left is MemberAccessExpressionSyntax m ? Expression(m.Expression) : "this";
            return $"{on}.{(a.IsKind(SyntaxKind.AddAssignmentExpression) ? "add" : "remove")}_{happens.Name}({Expression(a.Right)})";
        }

        if (a.IsKind(SyntaxKind.SimpleAssignmentExpression))
        {
            if (a.Left is TupleExpressionSyntax || a.Left is DeclarationExpressionSyntax)
            {
                if (a.Left is TupleExpressionSyntax t && t.Arguments.Any(x => x.Expression is ElementAccessExpressionSyntax)) return No(a, "swap things of a list with a third variable on a page");
                return $"({Expression(a.Left)} = {Expression(a.Right)})";
            }

            return Assign(a.Left, Expression(a.Right));
        }

        if (a.IsKind(SyntaxKind.CoalesceAssignmentExpression)) return Assign(a.Left, $"{Expression(a.Left)} ?? {Expression(a.Right)}");
        if (Type(a.Left)?.TypeKind == TypeKind.Delegate) return Assign(a.Left, $"{(a.IsKind(SyntaxKind.AddAssignmentExpression) ? "$add" : "$remove")}({Expression(a.Left)}, {Expression(a.Right)})");
        if (a.Left.DescendantNodes().Any(n => n is InvocationExpressionSyntax || n is PostfixUnaryExpressionSyntax || n is AssignmentExpressionSyntax)) No(a, "keep the place in a variable first: it would be worked out twice on a page");
        string sign = a.OperatorToken.Text.TrimEnd('=');
        var type = Type(a.Left);
        if (sign == "+" && type.SpecialType == SpecialType.System_String) return Assign(a.Left, $"$text({Expression(a.Left)}) + {Text(Expression(a.Right), Type(a.Right), null, a.Right)}");
        // int += float is worked out as float and then cut to the type of the left side.
        var right = Type(a.Right);
        var wide = Is(type, SpecialType.System_Double) || Is(right, SpecialType.System_Double) ? m_All.GetSpecialType(SpecialType.System_Double) : Is(type, SpecialType.System_Single) || Is(right, SpecialType.System_Single) ? m_All.GetSpecialType(SpecialType.System_Single) : type;
        if (IsWhole(type) && Is(wide, SpecialType.System_Single)) return No(a, Unsure);
        string value = Number(wide, Expression(a.Left), sign, Expression(a.Right), a);
        return Assign(a.Left, IsWhole(type) && !IsWhole(wide) ? $"$cut({value})" : Is(type, SpecialType.System_Single) && Is(wide, SpecialType.System_Double) ? $"Math.fround({value})" : value);
    }

    string Number(ITypeSymbol type, string left, string sign, string right, SyntaxNode at)
    {
        if (type?.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T) return No(at, "numbers that can be missing (int?) can't be calculated with on a page. Use .Value");
        switch (type?.SpecialType)
        {
            case SpecialType.System_Int32:
                if (sign == "*") return $"Math.imul({left}, {right})";
                if (sign == "/") return $"$divide({left}, {right})";
                if (sign == "%") return $"$rest({left}, {right})";
                return $"({left} {sign} {right} | 0)";
            case SpecialType.System_Int64:
                if (sign == "/") return $"$divideLong({left}, {right})";
                if (sign == "%") return $"$rest({left}, {right})";
                if ("+-*".Contains(sign)) return $"$long({left} {sign} {right})";
                return No(at, $"{sign} on a long can't be used on a page");
            case SpecialType.System_Single: return $"Math.fround({left} {sign} {right})";
            case SpecialType.System_Double: return $"({left} {sign} {right})";
            case SpecialType.System_Boolean: return sign == "&" ? $"!!({left} & {right})" : sign == "|" ? $"!!({left} | {right})" : $"({left} !== {right})";
            default: return IsEnum(type) && "&|^".Contains(sign) ? $"({left} {sign} {right})" : No(at, $"{type} can't be calculated with on a page. Use int, long, float or double");
        }
    }

    string Binary(BinaryExpressionSyntax b)
    {
        string sign = b.OperatorToken.Text;
        if (b.IsKind(SyntaxKind.IsExpression)) return Pattern(null, Expression(b.Left), Type(b.Left), (TypeSyntax)b.Right);
        if (b.IsKind(SyntaxKind.AsExpression)) return $"$as({Expression(b.Left)}, {Expression(b.Right)})";
        string left = Expression(b.Left), right = Expression(b.Right);
        var (a, c) = (Type(b.Left), Type(b.Right));
        switch (sign)
        {
            case "&&": case "||": return $"({left} {sign} {right})";
            case "??": return $"({left} ?? {right})";
            case "==": case "!=":
                if (a?.IsTupleType == true) return No(b, "pairs can't be compared on a page. Compare their values");
                if (m_Model.GetSymbolInfo(b).Symbol is IMethodSymbol { MethodKind: MethodKind.UserDefinedOperator } own && IsHere(own)) return No(b, "own operators can't be used on a page");
                return $"({left} {sign}= {right})";
            case "<": case ">": case "<=": case ">=": return $"({left} {sign} {right})";
        }

        var type = Type(b);
        if (sign == "+" && type.SpecialType == SpecialType.System_String) return $"({Text(left, a, null, b.Left)} + {Text(right, c, null, b.Right)})";
        if (m_Model.GetSymbolInfo(b).Symbol is IMethodSymbol { MethodKind: MethodKind.UserDefinedOperator } mine && IsHere(mine)) return No(b, "own operators can't be used on a page");
        return Number(type, left, sign, right, b);
    }

    string Prefix(PrefixUnaryExpressionSyntax p)
    {
        switch (p.Kind())
        {
            case SyntaxKind.LogicalNotExpression: return $"!{Expression(p.Operand)}";
            case SyntaxKind.UnaryMinusExpression: return Is(Type(p), SpecialType.System_Int32) ? $"(-{Expression(p.Operand)} | 0)" : $"(-{Expression(p.Operand)})";
            case SyntaxKind.UnaryPlusExpression: return Expression(p.Operand);
            case SyntaxKind.BitwiseNotExpression: return $"(~{Expression(p.Operand)})";
            case SyntaxKind.PreIncrementExpression: return $"({Step(p.Operand, "+")})";
            case SyntaxKind.PreDecrementExpression: return $"({Step(p.Operand, "-")})";
            default: return No(p, "this can't be used on a page: " + p);
        }
    }

    // Unity's Editor works floats out more exactly than a phone does, so 100 * 1.15f is cut to 114 in one and to 115 in the other.
    const string Unsure = "a float that was just worked out is cut to a whole number, which can give one more or less on a phone than in the Editor. Use whole numbers (score * 115 / 100), a double, or Math.Round first";
    bool IsWorkedOut(ExpressionSyntax e) => !m_Model.GetConstantValue(e).HasValue && e.DescendantNodesAndSelf().Any(n => n is BinaryExpressionSyntax b && Is(Type(b), SpecialType.System_Single) && !m_Model.GetConstantValue(b).HasValue);

    string Cast(CastExpressionSyntax c)
    {
        var (to, from) = (m_Model.GetTypeInfo(c).Type, m_Model.GetTypeInfo(c.Expression).Type);
        string value = Raw(c.Expression);
        if (IsEnum(to) || IsEnum(from) && IsWhole(to)) return value;
        if (from?.SpecialType == SpecialType.System_Char && IsWhole(to)) return $"{value}.charCodeAt(0)";
        if (to?.SpecialType == SpecialType.System_Char && IsWhole(from)) return $"String.fromCharCode({value})";
        if (IsWhole(to) && Is(from, SpecialType.System_Single) && IsWorkedOut(c.Expression)) return No(c, Unsure);
        if (to?.SpecialType == SpecialType.System_Int32) return from?.SpecialType == SpecialType.System_Int32 ? value : $"$cut({value})";
        if (to?.SpecialType == SpecialType.System_Int64) return IsWhole(from) ? value : $"$long(Math.trunc({value}))";
        if (to?.SpecialType == SpecialType.System_Single) return $"Math.fround({value})";
        if (to?.SpecialType == SpecialType.System_Double || to?.IsReferenceType == true || to?.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T) return value;
        return No(c, $"({to}) can't be used on a page");
    }

    // ---------------------------------------------------------------- text
    string Hole(InterpolationSyntax h)
    {
        if (h.AlignmentClause != null) No(h, "a width inside a text can't be used on a page");
        return Text(Expression(h.Expression), Type(h.Expression), h.FormatClause?.FormatStringToken.ValueText, h);
    }

    string Text(string value, ITypeSymbol type, string format, SyntaxNode at)
    {
        if (type == null) return "\"\"";
        if (IsEnum(type)) return IsHere(type) ? $"$name({ClassName(type)}, {value})" : No(at, "the name of this enum isn't known on a page");
        if (type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T) return $"({value} === null ? \"\" : {Text(value, ((INamedTypeSymbol)type).TypeArguments[0], format, at)})";
        if (Is(type, SpecialType.System_String, SpecialType.System_Char)) return $"$text({value})";
        if (Is(type, SpecialType.System_Boolean)) return $"({value} ? \"True\" : \"False\")";
        bool number = IsWhole(type) || Is(type, SpecialType.System_Single, SpecialType.System_Double);
        if (!number) return No(at, $"{type} has no text on a page. Write out what to show");
        if (format == null) return IsWhole(type) ? $"$text({value})" : $"$number({value}, {(Is(type, SpecialType.System_Single) ? 7 : 15)})";
        if (System.Text.RegularExpressions.Regex.IsMatch(format, @"^([NnFf]\d*|[Dd]\d*|#,0(\.0+)?|#,##0(\.0+)?|0+(\.0+)?|0?\.?#*)$")) return $"$format({value}, {Quote(format)}, {(IsWhole(type) ? 0 : Is(type, SpecialType.System_Single) ? 7 : 15)})";
        return No(at, $"the format \"{format}\" can't be used on a page. Possible: N0, F1, D2, #,0, 00, 0.0");
    }

    // ---------------------------------------------------------------- patterns
    string Pattern(PatternSyntax p, string value, ITypeSymbol type, TypeSyntax only = null)
    {
        if (only != null) return Kind(only, value);
        switch (p)
        {
            case ConstantPatternSyntax c: return m_Model.GetSymbolInfo(c.Expression).Symbol is INamedTypeSymbol ? Kind(c.Expression, value) : $"{value} === {Expression(c.Expression)}";
            case DiscardPatternSyntax _: return "true";
            case VarPatternSyntax v: return $"(({Designation(v.Designation)} = {value}), true)";
            case DeclarationPatternSyntax d: return d.Designation is DiscardDesignationSyntax ? Kind(d.Type, value) : $"({Kind(d.Type, value)} && (({Designation(d.Designation)} = {value}), true))";
            case ParenthesizedPatternSyntax n: return $"({Pattern(n.Pattern, value, type)})";
            case RelationalPatternSyntax r: return $"{value} {r.OperatorToken.Text} {Expression(r.Expression)}";
            case UnaryPatternSyntax u: return $"!({Pattern(u.Pattern, value, type)})";
            case BinaryPatternSyntax b: return $"({Pattern(b.Left, value, type)} {(b.IsKind(SyntaxKind.AndPattern) ? "&&" : "||")} {Pattern(b.Right, value, type)})";
            case RecursivePatternSyntax r when r.PositionalPatternClause != null && r.Type == null: return "(" + string.Join(" && ", r.PositionalPatternClause.Subpatterns.Select((s, i) => Pattern(s.Pattern, $"{value}[{i}]", null))) + ")";
            default: return No(p, "this pattern can't be used on a page: " + p);
        }
    }

    string Kind(ExpressionSyntax type, string value)
    {
        var t = m_Model.GetTypeInfo(type).Type ?? m_Model.GetSymbolInfo(type).Symbol as ITypeSymbol;
        if (t != null && IsHere(t) && t.TypeKind == TypeKind.Class) return $"{value} instanceof {ClassName(t)}";
        if (t?.IsValueType == true || t?.SpecialType == SpecialType.System_String) return $"{value} !== null";
        return No(type, $"is {type} can't be used on a page");
    }

    string SwitchExpression(SwitchExpressionSyntax w)
    {
        string value = "$v" + m_Temp++;
        m_Declare.Peek().Add(value);
        var type = Type(w.GoverningExpression);
        return $"({value} = {Expression(w.GoverningExpression)}, " + string.Join(" : ", w.Arms.Select(a => $"{Pattern(a.Pattern, value, type)}{(a.WhenClause != null ? " && " + Expression(a.WhenClause.Condition) : "")} ? {Expression(a.Expression)}")) + " : $throw(new Error(\"no case fits\")))";
    }

    string Maybe(ConditionalAccessExpressionSyntax c)
    {
        string on = "$c" + m_Temp++;
        m_Declare.Peek().Add(on);
        var type = Type(c.Expression);
        string start = Expression(c.Expression);
        if (c.WhenNotNull is InvocationExpressionSyntax i && i.Expression is MemberBindingExpressionSyntax b && m_Model.GetSymbolInfo(i).Symbol is IMethodSymbol m)
        {
            string arguments = Arguments(i.ArgumentList, m);
            if (m.MethodKind == MethodKind.DelegateInvoke) return $"$call({string.Join(", ", new[] { start, arguments }.Where(a => a != ""))})";
            string call = IsHere(m.OriginalDefinition) ? $"{on}.{b.Name.Identifier.Text}({arguments})" : Known(i, m, on, type, i.ArgumentList, arguments);
            return $"(({on} = {start}) === null ? null : {call})";
        }

        if (c.WhenNotNull is MemberBindingExpressionSyntax property && m_Model.GetSymbolInfo(property).Symbol is ISymbol s)
        {
            if (IsHere(s)) return $"(({on} = {start}) === null ? null : {on}.{s.Name})";
            if (s.Name == "Count" || s.Name == "Length") return $"(({on} = {start}) === null ? null : {on}.{(IsMap(type) || IsSet(type) ? "size" : "length")})";
        }

        return No(c, "?. can be used on a page only for one member or call at a time");
    }
}

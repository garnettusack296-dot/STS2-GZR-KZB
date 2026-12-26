using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

// Only source locations and short, inspectable facts. No game assemblies are loaded.
internal sealed record Mark(string Role, int Line, string Text);
internal sealed record Link(string Target, string Role, int Line, string Member, string Called);
internal sealed record Def(string Name, string Kind, string Base, int Line, int End, string[] Tags,
    Mark[] Marks, Link[] Links, Dictionary<string, int> Methods, string? Cost, string? CardType);

internal static class Source
{
    public static string Id(string kind, string name) =>
        $"GZR_KZB_{kind.ToUpperInvariant()}_{Regex.Replace(name, "(?<!^)(?=[A-Z])", "_").ToUpperInvariant()}";

    static int Line(SyntaxNode n) => n.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
    static string Short(SyntaxNode n) => Text.Clip(Regex.Replace(n.ToString(), @"\s+", " "), 145);
    static string TypeName(TypeSyntax? type) => type switch
    {
        SimpleNameSyntax s => s.Identifier.ValueText,
        QualifiedNameSyntax q => q.Right.Identifier.ValueText,
        _ => ""
    };

    public static void Parse(string path, string text, Part part)
    {
        var variants = text.Contains("#if MY_GUZHENREN") || text.Contains("#if !MY_GUZHENREN") ? 2 : 1;
        for (int i = 0; i < variants; i++)
        {
            string[] flags = i == 0 ? ["COMBAT_CHECK"] : ["COMBAT_CHECK", "MY_GUZHENREN"];
            var tree = CSharpSyntaxTree.ParseText(text, new CSharpParseOptions(LanguageVersion.CSharp13, preprocessorSymbols: flags));
            if (tree.GetDiagnostics().FirstOrDefault(d => d.Severity == DiagnosticSeverity.Error) is { } error)
                throw new InvalidDataException(error.ToString());
            var root = tree.GetRoot();
            if (path.EndsWith("/ModSettingsPage.cs"))
                foreach (var tuple in root.DescendantNodes().OfType<TupleExpressionSyntax>())
                    // A runtime-only path may read FieldInfo.GetValue; that is not a tag name.
                    if (tuple.Arguments.Count == 4 && tuple.Arguments[1].Expression is LiteralExpressionSyntax zh &&
                        tuple.Arguments[3].Expression.DescendantNodes().OfType<MemberAccessExpressionSyntax>()
                            .FirstOrDefault(m => m.Expression is IdentifierNameSyntax { Identifier.ValueText: "GuZhenRenTags" or "ExpansionDaoTags" }) is { } tag)
                    {
                        part.Paths[tag.Name.Identifier.ValueText] = zh.Token.ValueText;
                        // A BranchGu carries its original path as a constructor key.
                        if (tuple.Arguments[0].Expression is LiteralExpressionSyntax id)
                            part.Paths["path:" + id.Token.ValueText] = zh.Token.ValueText;
                    }

            foreach (var cls in root.DescendantNodes().OfType<ClassDeclarationSyntax>())
            {
                var def = Describe(cls, path.EndsWith("Check.cs") && path.StartsWith("src/Core/"));
                int prior = i == 0 ? -1 : part.Defs.FindIndex(d => d.Name == def.Name && d.Line == def.Line);
                if (prior < 0) part.Defs.Add(def);
                else
                {
                    var first = part.Defs[prior];
                    part.Defs[prior] = first with { Links = first.Links.Union(def.Links).ToArray(),
                        Marks = first.Marks.Union(def.Marks).ToArray(), Tags = first.Tags.Union(def.Tags).ToArray() };
                }
            }
        }
    }

    static Def Describe(ClassDeclarationSyntax cls, bool tests)
    {
        var name = cls.Identifier.ValueText;
        var attr = cls.AttributeLists.SelectMany(a => a.Attributes)
            .Select(a => TypeName(a.Name)).FirstOrDefault(a => a is "RegisterCard" or "RegisterPower" or "RegisterRelic");
        var kind = attr?[8..].ToLowerInvariant() ?? "";
        var baseType = cls.BaseList?.Types.FirstOrDefault();
        var parent = TypeName(baseType?.Type);
        var tags = new HashSet<string>();
        var marks = new List<Mark>();
        var methods = new Dictionary<string, int>();
        var links = new List<Link>();
        string? cost = null, type = null;
        var args = (baseType as PrimaryConstructorBaseTypeSyntax)?.ArgumentList ?? cls.Members
            .OfType<ConstructorDeclarationSyntax>().Select(c => c.Initializer?.ArgumentList).FirstOrDefault(a => a != null);
        if (args != null && kind == "card")
        {
            marks.Add(new("构造", Line(args), Short(args)));
            if (parent == "BranchGu" && args.Arguments.FirstOrDefault()?.Expression is LiteralExpressionSyntax pathKey)
            {
                tags.Add("path:" + pathKey.Token.ValueText);
                tags.Add("LianDao");
            }
            if (args.Arguments.ElementAtOrDefault(parent == "BranchGu" ? 1 : 0)?.Expression is LiteralExpressionSyntax value && value.IsKind(SyntaxKind.NumericLiteralExpression))
                cost = value.ToString();
            type = args.Arguments.Select(a => a.Expression).OfType<MemberAccessExpressionSyntax>()
                .FirstOrDefault(m => m.Expression.ToString() is "CardType" or "T")?.Name.Identifier.ValueText;
            if (parent is "OpeningCard" or "OpeningRoll" && args.Arguments.Count == 4 &&
                args.Arguments[1].Expression is MemberAccessExpressionSyntax role)
            {
                var slot = role.Name.Identifier.ValueText;
                cost = slot is "Support" or "Trick" ? "0" : "1";
                type = slot == "Attack" ? "Attack" : "Skill";
                var printed = args.Arguments[2].Expression.ToString();
                var step = args.Arguments[3].Expression.ToString();
                var stat = slot == "Attack" ? "每段伤害" : name == "StartBrew" ? "活力" : "格挡";
                marks.Add(new("基础", Line(args), printed == "0" ? "起式效果见牌面" : stat + printed));
                marks.Add(new("升级", Line(args), step == "0" ? "保留" : $"{stat}+{step}"));
            }
        }
        if (baseType?.Type is GenericNameSyntax gen && parent == "PathRecipe")
        {
            var types = gen.TypeArgumentList.Arguments;
            for (int i = 0; i < types.Count; i++)
                links.Add(new(TypeName(types[i]), i == 0 ? "产物" : "核心候选", Line(types[i]), "", ""));
        }
        foreach (var member in cls.Members)
        {
            if (member is TypeDeclarationSyntax) continue;
            string key = member switch
            {
                MethodDeclarationSyntax method => method.Identifier.ValueText,
                PropertyDeclarationSyntax prop => prop.Identifier.ValueText,
                FieldDeclarationSyntax field => field.Declaration.Variables.First().Identifier.ValueText,
                _ => ""
            };
            if (key.Length > 0) methods.TryAdd(key, Line(member));
            if (member is PropertyDeclarationSyntax p)
            {
                SyntaxNode expr = (SyntaxNode?)p.ExpressionBody?.Expression ?? p;
                if (key == "Tags" && expr is InvocationExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.ValueText: "EnslavementTags" } })
                    tags.Add("NuDao");
                if (key is "Tags" or "PathTag")
                    foreach (var access in expr.DescendantNodesAndSelf().OfType<MemberAccessExpressionSyntax>())
                        if (access.Name.Identifier.ValueText.EndsWith("Dao")) tags.Add(access.Name.Identifier.ValueText);
                var label = key switch { "CanonicalVars" => "基础", "Rank" => "转数", "CanonicalKeywords" => "关键词",
                    "CombatLimit" => "上限", "Tags" or "PathTag" => "标签", _ => "" };
                if (label.Length > 0) marks.Add(new(label, Line(expr), Short(expr)));
            }
            if (key is "OnUpgrade" or "OnPlay" or "Resolve" or "Qualifies")
            {
                var content = member is MethodDeclarationSyntax m ? (SyntaxNode?)m.ExpressionBody?.Expression ?? (SyntaxNode?)m.Body ?? member : member;
                marks.Add(new(key == "OnUpgrade" ? "升级" : "结算", Line(member), Short(content)));
                if (content.DescendantNodesAndSelf().FirstOrDefault(n => n is IfStatementSyntax or ConditionalExpressionSyntax or SwitchExpressionSyntax) is { } cond)
                    marks.Add(new("条件", Line(cond), Short(cond is IfStatementSyntax iff ? iff.Condition : cond)));
            }

            if (kind != "" && key is "OnPlay" or "OnUpgrade" or "Resolve")
                foreach (var call in member.DescendantNodes().OfType<InvocationExpressionSyntax>())
                    if (call.Expression is SimpleNameSyntax method)
                        links.Add(new("$base", "继承调用", Line(call), key, method.Identifier.ValueText));

            // Restrict references to actual identifiers, never comments, strings or substring matches.
            foreach (var id in member.DescendantNodes().OfType<IdentifierNameSyntax>())
            {
                var target = id.Identifier.ValueText;
                if (target.Length < 2 || !char.IsUpper(target[0]) || target == name) continue;
                var access = id.Parent as MemberAccessExpressionSyntax;
                if (access?.Name == id || id.Parent is QualifiedNameSyntax { Left: var left } && left == id) continue;
                var called = access?.Expression == id ? access.Name.Identifier.ValueText : "";
                var role = tests ? "测试" : key switch
                {
                    "RewardCard" => "产物", "Required" or "Materials" or "Ingredients" => "材料线索",
                    "AdditionalHoverTips" => "提示", _ when called != "" => "调用线索",
                    _ when id.Ancestors().OfType<GenericNameSyntax>().Any(g => g.Identifier.ValueText == "CreateCard") => "生成",
                    _ => "引用"
                };
                links.Add(new(target, role, Line(id), key, called));
            }
        }
        var span = cls.GetLocation().GetLineSpan();
        return new(name, kind, parent, cls.Identifier.GetLocation().GetLineSpan().StartLinePosition.Line + 1,
            span.EndLinePosition.Line + 1, [.. tags], [.. marks], [.. links.Distinct()], methods, cost, type);
    }
}

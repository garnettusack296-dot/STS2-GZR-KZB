internal sealed record NoteAt(string Path, Evidence Data)
{
    public string At => $"{Path}:{Data.Line}";
}

internal sealed record LabelAt(string Path, Label Data)
{
    public string At => $"{Path}:{Data.Line}";
}

internal sealed class Item(string path, Def code)
{
    public string Path => path;
    public Def Code => code;
    public string Id { get; } = code.Kind == "" ? "" : Source.Id(code.Kind, code.Name);
    public string At => $"{Path}:{Code.Line}-{Code.End}";
    public string Role => Code.Kind switch
    {
        "power" => "能力", "relic" when Path.StartsWith("src/Recipes/") => "蛊方", "relic" => "遗物",
        "card" when Path.StartsWith("src/Shazhao/") => "合炼杀招",
        "card" when Code.Base == "RetiredKillCard" => "仅旧档",
        "card" when Code.Name == "SpentGuMaterial" => "炼蛊诅咒",
        "card" when Code.Base == "PilgrimageChoice" => "选择预览",
        "card" when Chain.Any(d => d.Code.Base is "PathVitalGu" or "AbstractBenMingGuCard") => "本命",
        "card" when Code.Name.EndsWith("Token") || Code.Base is "SoulOrder" or "SoulDestiny" or "StolenMove"
            || First("构造")?.Contains("CardRarity.Token", StringComparison.Ordinal) == true => "衍生",
        "card" when Chain.Any(d => d.Code.Base == "RefinedGu") => "升炼专属",
        "card" when Code.Base is "OpeningCard" or "OpeningRoll" => "开局基础牌",
        "card" => "常规牌", _ => "代码"
    };
    public IEnumerable<Item> Chain
    {
        get
        {
            var seen = new HashSet<Item>();
            for (Item? d = this; d != null && seen.Add(d); d = d.Parent) yield return d;
        }
    }
    public Item? Parent;
    public LabelAt? Chinese, English, Description;
    public NoteAt? Canon, Review;
    public string Name => Chinese?.Data.Value ?? Code.Name;
    public string[] Tags = [];
    public string Dao => Tags.Length > 0 ? string.Join('/', Tags) : "未标道";
    public string[] Aliases => Canon?.Data.Aliases ?? [];
    public List<(Item Owner, Link Link)> From { get; } = [];
    public List<(Item To, Link Link)> To { get; } = [];
    public IEnumerable<(Item Owner, Link Link)> Tests => From.Where(r => r.Link.Role == "测试");
    public string? First(string role) => Code.Marks.FirstOrDefault(m => m.Role == role)?.Text;
    public string Specs => $"{(Code.Cost == null ? "费用见构造" : Code.Cost + "费")} {Code.CardType ?? Code.Base} {First("基础") ?? First("结算") ?? "见实现"}";
}

internal sealed class Catalog
{
    public List<Item> All { get; } = [];
    public List<Item> Items { get; } = [];
    public Dictionary<string, Item> Types { get; } = [];
    public List<NoteAt> Tips { get; } = [];
    public List<string> Errors { get; } = [];
    public List<string> Gaps { get; } = [];
    // Miscellaneous Gu no longer have a settings row, but old materials must
    // remain discoverable independently of the Human Path.
    public Dictionary<string, string> Paths { get; } = new()
    {
        ["LianDao"] = "炼道", ["RenDao"] = "人道", ["GuChongDao"] = "杂项蛊", ["蛊虫组"] = "杂项蛊"
    };

    public Catalog(Index index)
    {
        var labels = new Dictionary<(string, string), LabelAt>();
        var notes = new Dictionary<(string, string), NoteAt>();
        foreach (var (file, part) in index.Files)
        {
            foreach (var (tag, name) in part.Paths) Paths[tag] = name;
            foreach (var d in part.Defs)
            {
                var item = new Item(file, d);
                All.Add(item);
                if (d.Kind != "") Items.Add(item);
                if (d.Line < 1 || d.End > part.Lines || d.Line > d.End) Errors.Add($"定义行失效 {item.At}");
            }
            foreach (var label in part.Labels)
            {
                var lang = file.Split('/')[1];
                if (!labels.TryAdd((lang, label.Key), new(file, label))) Errors.Add($"重复键 {label.Key} {file}:{label.Line}");
                if (label.Line > part.Lines) Errors.Add($"文本行失效 {file}:{label.Line}");
            }
            foreach (var n in part.Notes)
            {
                if (n.Kind == "tip") Tips.Add(new(file, n));
                else if (!notes.TryAdd((n.Kind, n.Name), new(file, n))) Errors.Add($"校勘重名 {n.Name} {file}:{n.Line}");
                if (n.Line > part.Lines) Errors.Add($"证据行失效 {file}:{n.Line}");
            }
        }
        foreach (var group in All.GroupBy(i => i.Code.Name))
        {
            if (group.Count() == 1) Types[group.Key] = group.Single();
            else if (group.Any(i => i.Code.Kind != "")) Errors.Add($"类名歧义 {group.Key}：{string.Join('、', group.Select(i => i.At))}");
        }
        foreach (var item in All) item.Parent = Types.GetValueOrDefault(item.Code.Base);
        foreach (var item in All)
        {
            foreach (var link in item.Code.Links)
            {
                var dest = link.Target == "$base" ? item.Chain.FirstOrDefault(t => t.Code.Methods.ContainsKey(link.Called))
                    : Types.GetValueOrDefault(link.Target);
                if (dest == null || dest == item) continue;
                dest.From.Add((item, link));
                item.To.Add((dest, link));
            }
        }
        var keys = new HashSet<string>();
        foreach (var item in Items)
        {
            var key = item.Id + ".title";
            if (!keys.Add(key)) Errors.Add($"重复 ID {item.Id} {item.At}");
            item.Chinese = labels.GetValueOrDefault(("zhs", key));
            item.English = labels.GetValueOrDefault(("eng", key));
            item.Description = labels.GetValueOrDefault(("zhs", item.Id + ".description"));
            if (string.IsNullOrWhiteSpace(item.Chinese?.Data.Value)) Errors.Add($"缺中文 {key} {item.At}");
            if (item.English == null) Gaps.Add($"英文回退 {item.Role} {item.Name} {item.Id} {item.At}");
            var source = item.Chain.FirstOrDefault(i => i.Code.Tags.Length > 0);
            item.Tags = source?.Code.Tags.Select(t => Paths.GetValueOrDefault(t, t)).ToArray() ?? [];
            if (item.Code.Kind == "card")
            {
                if (item.Role is not ("仅旧档" or "炼蛊诅咒" or "选择预览") &&
                    (item.Tags.Length == 0 || item.Tags.Any(t => t.EndsWith("Dao")))) Gaps.Add($"标签待核 {item.Name} {item.At}");
                item.Review = notes.GetValueOrDefault(("review", item.Name));
                item.Canon = notes.GetValueOrDefault(("canon", item.Name));
                if (item.Review == null) Errors.Add($"缺逐卡校勘 {item.Name} {item.At}");
                if (item.Role != "合炼杀招" && item.Canon == null) Errors.Add($"缺对照 {item.Name} {item.At}");
                if (item.Canon is { Data.Url: null }) Gaps.Add($"原著缺来源链接 {item.Name} {item.Canon.At}");
            }
        }
        foreach (var item in Items.Where(i => i.Role == "蛊方"))
        {
            var reward = item.Code.Links.FirstOrDefault(l => l.Role == "产物" && Types.ContainsKey(l.Target));
            if (reward != null) item.Tags = Types[reward.Target].Tags;
            else Gaps.Add($"产物待核 {item.Name} {item.At}");
        }
        foreach (var ((lang, key), at) in labels)
            if (key.EndsWith(".title") && !keys.Contains(key)) Errors.Add($"无对应注册 {lang} {key} {at.At}");
        foreach (var n in notes.Values.Where(n => !Items.Any(i => i.Code.Kind == "card" && i.Name == n.Data.Name)))
            Errors.Add($"校勘未关联 {n.Data.Name} {n.At}");
        foreach (var group in Items.GroupBy(i => i.Name).Where(g => g.Count() > 1))
            Gaps.Add($"同名 {group.Key}：{string.Join('、', group.Select(i => i.Code.Name))}");
        foreach (var item in Items.Where(i => !i.Tests.Any())) Gaps.Add($"未见点名测试（可能有批量检查） {item.Role} {item.Name} {item.At}");
        if (Items.Count == 0 || Tips.Count == 0) Errors.Add("注册或经验表为空，请核实输入范围");
    }

    public List<Item> Match(string query)
    {
        string q = Text.Fold(query);
        var scores = new List<(int Score, Item Item)>();
        foreach (var item in Items)
        {
            string[] names = [item.Name, item.Code.Name, item.Id, item.English?.Data.Value ?? "", .. item.Aliases];
            int score = names.Any(n => Text.Fold(n) == q) ? 0 : names.Any(n => Text.Fold(n).Contains(q)) ? 1 :
                names.Any(n => Text.Stem(n) == Text.Stem(q)) ? 2 : 3;
            if (score < 3) scores.Add((score, item));
        }
        bool exact = scores.Any(t => t.Score == 0);
        return scores.Where(s => !exact || s.Score == 0).OrderBy(s => s.Score).Select(s => s.Item).ToList();
    }

    // A reference is a lead, not a tag: for example 食道 → Nourishment.Strike → 食道底蕴.
    public static IEnumerable<(Item Item, string Via)> Related(IEnumerable<Item> cards)
    {
        var seen = new HashSet<Item>();
        foreach (var card in cards.Where(i => i.Code.Kind == "card"))
            foreach (var (next, call) in card.To.Where(r => r.Link.Role != "提示"))
            {
                if (next.Tags.Length == 0 && next.Role is "遗物" or "能力" && seen.Add(next))
                    yield return (next, $"{card.Name} {card.Path}:{call.Line}");
                if (next.Code.Kind != "" || call.Called == "" || call.Role == "继承调用") continue;
                foreach (var (dest, reference) in next.To.Where(r => r.Link.Member == call.Called))
                    if (dest.Tags.Length == 0 && dest.Role is "遗物" or "能力" && seen.Add(dest))
                        yield return (dest, $"{next.Name}.{call.Called} {next.Path}:{reference.Line}");
            }
    }
}

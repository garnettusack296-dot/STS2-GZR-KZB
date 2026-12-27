internal sealed class Views(Catalog db, Index index)
{
    public List<string> Rows { get; } = [];
    string Packs => string.Join("；", index.Packs.Select(p => $"{p.Name} {p.Version} 卡/遗/能=" +
        string.Join('/', new[] { "card", "relic", "power" }.Select(k => p.Titles.Count(t => t.Kind == k)))));

    public string Query(string cmd, string q)
    {
        if (cmd == "check")
        {
            Rows.AddRange(index.Problems.Concat(db.Errors).Concat(db.Gaps.OrderBy(g => g.StartsWith("英文回退") ? 1 : g.StartsWith("未见点名测试") ? 2 : 0)));
            var cards = db.Items.Where(i => i.Code.Kind == "card").ToList();
            var summary = string.Join("，", new[] { "card", "relic", "power" }.Select(k =>
            {
                var all = db.Items.Where(i => i.Code.Kind == k).ToList();
                return $"{k} {all.Count}/{all.Count(i => i.Chinese != null)}/{all.Count(i => i.English != null)}";
            }));
            return $"注册/中文/英文：{summary}；逐卡 {cards.Count(i => i.Review != null)}，原效表 {cards.Count(i => i.Canon != null)}；错误 {db.Errors.Count + index.Problems.Count}，同名组 {db.Items.GroupBy(i => i.Name).Count(g => g.Count() > 1)}，未见点名测试 {db.Items.Count(i => !i.Tests.Any())}，标签待核 {db.Gaps.Count(g => g.StartsWith("标签待核"))}，仅旧档 {cards.Count(i => i.Role == "仅旧档")}。{Packs}";
        }
        if (cmd == "clash") return Clash(q);
        if (q == "")
        {
            foreach (var group in db.Items.Where(i => i.Code.Kind == "card").SelectMany(i => i.Tags.Select(t => (Tag: t, Item: i))).GroupBy(x => x.Tag).OrderByDescending(g => g.Count()))
            {
                var sample = group.Select(x => x.Item).OrderBy(x => x.Canon?.Data.Grade == "未核实" ? 0 : 1).First();
                Rows.Add($"{group.Key} {group.Count()} 张，{(cmd == "canon" ? $"原效未核实 {group.Count(x => x.Item.Canon?.Data.Grade == "未核实")}" : $"未见点名测试 {group.Count(x => !x.Item.Tests.Any())}")}；示例 {sample.Name} {sample.At}");
            }
            return "按实装标签分组（双道分列）；加流派或牌名查看具体证据，不按静态数字判强弱。";
        }
        var dao = db.Paths.GetValueOrDefault(q, q);
        var isPath = db.Paths.ContainsValue(dao);
        var items = isPath ? db.Items.Where(i => i.Tags.Contains(dao)).ToList() : db.Match(q);
        var tips = db.Tips.Where(t => t.Data.Name.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        if (!isPath && cmd == "find" && tips.Count > 0 && !items.Any(i => i.Name == q)) Mechanisms(tips);
        if (!isPath && items.Count == 1) return Detail(cmd, items[0]);
        if (items.Count > 0)
        {
            var related = isPath ? Catalog.Related(items).ToList() : [];
            foreach (var i in items.OrderBy(x => cmd == "canon" && x.Canon?.Data.Grade == "未核实" ? 0 : 1).ThenBy(x => x.Role).ThenBy(x => x.Name, StringComparer.Ordinal))
            {
                var evidence = i.Canon ?? i.Review;
                var hint = cmd switch
                {
                    "canon" when i.Canon != null => $"{evidence!.At} {i.Canon.Data.Grade} {i.Canon.Data.Dao} {evidence.Data.Summary}",
                    "canon" when i.Review != null => $"{i.Review.At} 仅逐卡校勘 {i.Review.Data.Summary}",
                    "balance" when i.Code.Kind == "card" => Text.Clip(i.Specs, 90) + " 升级:" + Text.Clip(i.First("升级") ?? "见基类", 68),
                    _ => i.Code.Name
                };
                Rows.Add($"{i.Name}｜{i.Role} {i.Dao} {i.At} {hint}");
            }
            foreach (var (dest, via) in related) Rows.Add($"关联线索（非标签）{dest.Name} {dest.At} ← {via}");
            return isPath ? $"{dao}｜按源码标签（含继承和双道），蛊方随产物。{string.Join("，", items.GroupBy(i => i.Role).Select(g => g.Key + g.Count()))}。另有关联线索 {related.Count}：{string.Join('、', related.Take(4).Select(r => r.Item.Name))}。" : $"{q} 命中多个对象，请用完整 ID 或类名消歧";
        }
        if (isPath && tips.Count > 0)
        {
            Mechanisms(tips);
            return $"{dao}｜扩展没有此标签的卡牌或遗物，以下为项目记录；本体牌用 clash 查询。";
        }
        if (cmd != "find") Mechanisms(tips);
        var parts = q.Split('.', 2);
        if (db.Types.TryGetValue(parts[0], out var helper))
        {
            if (parts.Length == 2 && helper.Code.Methods.TryGetValue(parts[1], out var line)) Rows.Add($"定义 {q} {helper.Path}:{line}");
            else if (parts.Length == 2) Rows.Add($"未定位成员 {parts[1]}，请核实拼写或基类");
            foreach (var (owner, use) in helper.From.Where(r => parts.Length == 1 || r.Link.Called == parts[1]).DistinctBy(r => (r.Owner, r.Link.Called)))
                Rows.Add($"{use.Role} {owner.Name} → {helper.Name}.{use.Called} {owner.Path}:{use.Line}");
            return $"{helper.Name} {helper.At}｜{q} 的静态引用线索";
        }
        foreach (var symbol in db.All.Where(i => i.Code.Name.Contains(q, StringComparison.OrdinalIgnoreCase)))
            Rows.Add($"定义 {symbol.Code.Name} {symbol.At}；引用线索 {symbol.From.Count} 处");
        return Rows.Count > 0 ? $"{q}｜机制与经验入口" : $"{q}｜未命中扩展标题、别名、类名、ID、流派或经验词。换简称，查本体用 clash。";
    }

    void Mechanisms(List<NoteAt> tips)
    {
        foreach (var tip in tips) Rows.Add($"{tip.At} {tip.Data.Name}：{tip.Data.Summary}");
        foreach (var group in db.All.GroupBy(i => i.Path))
        {
            var notes = tips.Where(t => t.Data.Summary.Contains(group.Key)).ToList();
            if (notes.Count == 0) continue;
            var methods = group.SelectMany(i => i.Code.Methods).Where(m => m.Key.Length > 3 &&
                notes.Any(n => n.Data.Summary.Contains(m.Key))).Distinct().ToList();
            if (methods.Count == 0)
            {
                var entry = group.FirstOrDefault(i => i.Code.Name == Path.GetFileNameWithoutExtension(group.Key)) ?? group.First();
                Rows.Add($"入口 {entry.Code.Name} {entry.At}");
            }
            else foreach (var method in methods) Rows.Add($"方法线索 {method.Key} {group.Key}:{method.Value}");
        }
    }

    string Detail(string cmd, Item item)
    {
        if (cmd == "canon") Lore(item);
        if (item.Chinese != null) Rows.Add($"中文 {item.Chinese.At} 说明 :{item.Description?.Data.Line} {item.Description?.Data.Value}");
        foreach (var m in item.Code.Marks.Where(m => m.Role is "构造" or "基础" or "升级" or "结算" or "条件" or "上限"))
            Rows.Add($"{m.Role} {item.Path}:{m.Line} {m.Text}");
        var origin = item.Chain.Skip(1).FirstOrDefault(i => i.Code.Tags.Length > 0);
        if (item.Code.Tags.Length == 0 && origin != null) Rows.Add($"继承标签 {origin.Code.Name} {origin.At}");
        foreach (var (dest, link) in item.To.Where(r => r.Link.Role != "提示").DistinctBy(r => (r.To, r.Link.Called)))
        {
            var at = dest.Code.Methods.TryGetValue(link.Called, out var line) ? $"{dest.Path}:{line}" : dest.At;
            var also = link.Called == "" ? [] : dest.From.Where(r => r.Owner != item && r.Owner.Code.Kind != "" && r.Link.Called == link.Called)
                .Select(r => r.Owner.Name).Distinct().ToList();
            var shared = also.Count == 0 ? "" : $"（另有 {also.Count} 项共用：{string.Join('、', also.Take(4))}）";
            Rows.Add($"{link.Role} :{link.Line} → {dest.Name}{(link.Called == "" ? "" : "." + link.Called)} {at}{shared}");
        }
        if (cmd == "balance" && item.Code.Cost != null && item.Code.CardType != null)
        {
            var peers = db.Items.Where(i => i != item && i.Code.Cost == item.Code.Cost && i.Code.CardType == item.Code.CardType)
                .OrderByDescending(i => i.Tags.Intersect(item.Tags).Any()).ThenByDescending(i => i.Role == item.Role).ToList();
            if (peers.Count > 0) Rows.Add($"同费同类参照（{peers.Count} 选 {Math.Min(2, peers.Count)}） " + string.Join("；", peers.Take(2).Select(i => $"{i.Name} {i.At} {Text.Clip(i.Specs, 52)}")));
        }
        foreach (var (test, link) in item.Tests.DistinctBy(t => (t.Owner, t.Link.Member)).OrderBy(t => t.Owner.Code.Name == "LineageSmokeCheck"))
            Rows.Add($"测试 {test.Path}:{link.Line} {link.Member} {Filter(test, link)}");
        if (!item.Tests.Any()) Rows.Add("未见点名测试；批量检查不等于本牌已实打。");
        foreach (var (caller, link) in item.From.Where(x => x.Link.Role is not ("测试" or "提示")).DistinctBy(x => (x.Owner, x.Link.Role)))
            Rows.Add($"由 {caller.Name} {link.Role} {caller.Path}:{link.Line}");
        if (cmd != "canon") Lore(item);
        if (item.English != null) Rows.Add($"英文 {item.English.At} {item.English.Data.Value}");
        return $"{item.Name}｜{item.Role} {item.Dao}｜{item.Id} {item.Code.Name} {item.At}";
    }

    void Lore(Item item)
    {
        if (item.Canon is { Data: var e } entry)
        {
            Rows.Add($"原著 {entry.At} {e.Grade} {e.Dao} {e.Summary}");
            if (e.Url != null) Rows.Add($"出处线索 {e.Url}");
        }
        if (item.Review != null) Rows.Add($"逐卡 {item.Review.At} {item.Review.Data.Summary}");
    }

    static string Filter(Item test, Link link) => (test.Code.Name, link.Member) switch
    {
        ("OpeningDeckCheck", _) => "-Feature opening", ("OpeningPlayCheck", _) => "-Feature openplay",
        ("OpeningRoadCheck", _) => "-Feature openroad",
        ("RefinementCheck" or "RefinePickerCheck", _) => "-Feature refinecamp",
        ("RefineVitalCheck", _) => "-Feature refine", ("RefineRoadCheck", _) => "-Feature refineroad",
        ("RefinePoolCheck", _) => "-Feature refinepool", ("RefineMovesCheck", _) => "-Feature refinemoves",
        ("RefinePathsCheck", _) => "-Feature refinepaths", ("RefinementEventCheck", _) => "-Feature refineevents",
        ("SoulSmokeCheck" or "WolfSmokeCheck", _) => "-CombatOnly soul",
        ("SoulArtsSmokeCheck", _) => "-CombatOnly arts", ("SoulMovesSmokeCheck", _) => "-CombatOnly moves",
        ("SoulBeastSmokeCheck", _) => "-CombatOnly court", ("RealmSmokeCheck", _) => "-CombatOnly realm",
        ("ComfortSmokeCheck", "Capstone") => "-CombatOnly crown,seal",
        ("ComfortSmokeCheck", "Road" or "Fight" or "TakeReward") => "-CombatOnly road,tempo,wolves",
        ("ComfortSmokeCheck", _) => "-CombatOnly comfort",
        ("FoodWoodSmokeCheck", "Feast") => "-CombatOnly feast", ("FoodWoodSmokeCheck", "Renewal") => "-CombatOnly renewal",
        ("CanonSmokeCheck", _) => "-CombatOnly canon", ("BalanceSmokeCheck", _) => "-CombatOnly balance（仅首回合）",
        ("CombatSmokeCheck", "CheckDaoHen") => "-CombatOnly marks",
        ("CombatSmokeCheck", "CheckExhaust" or "CheckRecipeRow" or "CheckCampfire") => "-CombatOnly exhaust",
        ("LineageSmokeCheck", _) => "check_compat.ps1 卡面/联动", _ => "按测试方法核对分组"
    };

    string Clash(string q)
    {
        var mine = q == "" ? db.Items : db.Match(q);
        var results = new List<(int Rank, string Message)>();
        foreach (var pack in index.Packs)
        {
            string source = pack.Name == "GuZhenRen" ? "原版" : pack.Name;
            var targets = pack.Titles.Select(t => (T: t, Full: Text.Fold(t.Title), Stem: Text.Stem(t.Title), Key: Suffix(t.Id, t.Kind))).ToArray();
            foreach (var i in mine)
            {
                var name = Text.Fold(i.Name);
                var stem = Text.Stem(i.Name);
                var aliases = i.Aliases.Select(Text.Fold).ToHashSet();
                var suffix = Suffix(i.Id, i.Code.Kind);
                foreach (var (title, full, other, key) in targets)
                {
                    int rank = title.Id == i.Id ? 0 : name == full ? (title.Kind == i.Code.Kind ? 1 : 2) : aliases.Contains(full) ? 3 :
                        key == suffix && i.Code.Kind == title.Kind ? 4 : stem.Length > 0 && stem == other ? 5 : -1;
                    if (rank < 0) continue;
                    var label = new[] { "完整 ID", "同名", "跨类同名", "别名", "ID 尾段相同", "近名" }[rank];
                    results.Add((rank, $"{label}｜{i.Name} {i.Role} {i.At} ↔ {source} {title.Title} {title.Id}"));
                }
            }
            if (q != "")
                foreach (var t in pack.Titles.Where(t => Text.Fold(t.Title).Contains(Text.Fold(q)) || Text.Stem(t.Title) == Text.Stem(q) || Text.Fold(t.Id).Contains(Text.Fold(q))))
                    results.Add((6, $"本体标题｜{source} {t.Title} {t.Id}"));
        }
        Rows.AddRange(results.OrderBy(r => r.Rank).Select(r => r.Message));
        return $"扩展范围 {mine.Count} 项；{Packs}。标题与 ID 候选，非入池或效果判定；异名同效另核。";
    }

    static string Suffix(string id, string kind) => id.Split($"_{kind.ToUpperInvariant()}_", 2).Last();
}

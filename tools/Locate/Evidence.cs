using System.Text.RegularExpressions;

internal sealed record Evidence(string Kind, string Name, int Line, string Summary,
    string[] Aliases, string? Dao, string? Grade, string? Url);

internal static class Notes
{
    private static readonly Regex Url = new(@"https?://[^\s)>]+", RegexOptions.IgnoreCase);

    public static List<Evidence> Parse(string path, string text)
    {
        List<Evidence> entries = [];
        using var reader = new StringReader(text);
        int number = 0;
        while (reader.ReadLine() is { } raw)
        {
            number++;
            string line = raw.TrimStart('\uFEFF').Trim();
            if (path == "docs/项目经验.md")
            {
                int colon = line.IndexOf('：');
                if (line.StartsWith("- ", StringComparison.Ordinal) && colon > 2)
                {
                    string name = line[2..colon].Trim();
                    string[] keys = name.Split(['/', '／'], StringSplitOptions.TrimEntries)
                        .Where(key => Regex.IsMatch(key, @"[\u4e00-\u9fff]")).Distinct().ToArray();
                    entries.Add(new("tip", name, number, Clip(Plain(line[(colon + 1)..])), keys, null, null, null));
                }
                continue;
            }

            if (line.Length < 3 || !line.StartsWith('|') || !line.EndsWith('|')) continue;
            string[] cells = line[1..^1].Split('|', StringSplitOptions.TrimEntries);
            if (cells[0] == "牌名" || cells[0].Trim('-', ':').Length == 0) continue;
            if (path == "逐卡校勘.md" && cells.Length == 3)
                entries.Add(new("review", cells[0], number, Clip(Plain($"{cells[1]}｜{cells[2]}")), [], null, null, null));
            else if (path == "docs/蛊虫原著对照.md" && cells.Length is 8 or 5)
                entries.Add(Canon(cells, number));
        }
        return entries;
    }

    private static Evidence Canon(string[] cells, int line)
    {
        // 两种表的末四列都是证据、原效与来源、旧卡、处理。旧卡不是现行效果。
        bool boundary = cells.Length == 5;
        string title = boundary ? "边界项" : Clip(Plain($"原著名：{cells[1]}｜{cells[2]}"), 48);
        string source = cells[^3];
        var url = Url.Match(source);
        int budget = 160 - title.Length - "｜原效：｜处理：".Length;
        string decision = Clip(Plain(cells[^1]), budget / 2);
        string effect = Clip(Plain(source), budget - decision.Length);
        string summary = $"{title}｜原效：{effect}｜处理：{decision}";
        return new("canon", cells[0], line, summary, boundary ? [] : Aliases(cells[0], cells[1]),
            boundary ? null : cells[3], cells[^4], url.Success ? url.Value : null);
    }

    private static string[] Aliases(string name, string original)
    {
        // 只认原著名列；系列中的具体一只不是整个系列的别名。
        if (original.Contains("系列") || original.Contains("未核实")) return [];
        return original.Split(['/', '／'], StringSplitOptions.TrimEntries)
            .Select(part => part.Split('（')[0].Trim())
            .Where(part => part != name && Regex.IsMatch(part, @"^(?:[\u4e00-\u9fff]+蛊|仙蛊「[\u4e00-\u9fff]+」)$"))
            .Distinct().ToArray();
    }

    private static string Plain(string value) => Url.Replace(value, "").Replace("]()", "]")
        .Replace("**", "").Replace("`", "").Trim();

    private static string Clip(string value, int limit = 160) =>
        value.Length <= limit ? value : value[..(limit - 1)] + "…";
}

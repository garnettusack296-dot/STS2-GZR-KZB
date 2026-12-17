using System.Text;

internal static class Program
{
    const string Usage = "用法：定位工具 find 名称/流派/机制 | balance [牌名或流派] | canon [牌名或流派] | clash [名称] | check [--parents]；可加 --page N --stats --refresh --no-write --root 仓库 --workshop 工坊目录";
    public static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        try
        {
            if (args.Length == 0 || args[0] is "--help" or "-h") { Console.WriteLine(Usage); return 0; }
            var cmd = args[0];
            string? root = null, workshop = null;
            var words = new List<string>();
            bool parents = cmd == "clash", refresh = false, stats = false, noWrite = false;
            int page = 1;
            for (int i = 1; i < args.Length; i++)
            {
                string Value() => ++i < args.Length ? args[i] : throw new ArgumentException(Usage);
                switch (args[i])
                {
                    case "--page": page = int.Parse(Value()); break;
                    case "--stats": stats = true; break;
                    case "--refresh": refresh = true; break;
                    case "--parents" when cmd == "check": parents = true; break;
                    case "--root": root = Value(); break;
                    case "--workshop": workshop = Path.GetFullPath(Value()); break;
                    case "--no-write": noWrite = true; break;
                    default:
                        if (args[i].StartsWith('-')) throw new ArgumentException(Usage);
                        words.Add(args[i]); break;
                }
            }
            var q = string.Join(' ', words).Trim();
            if (cmd is not ("find" or "balance" or "canon" or "clash" or "check") || page is < 1 or > 100000 ||
                (cmd == "find" && Text.Fold(q).Length == 0) || (cmd == "check" && q != "")) throw new ArgumentException(Usage);
            root = Path.GetFullPath(root ?? (File.Exists("GZR_KZB.csproj") ? "." : "my-mod"));
            if (!File.Exists(Path.Combine(root, "GZR_KZB.csproj"))) throw new DirectoryNotFoundException("请在工作区或 my-mod 中运行，或指定 --root");
            var index = new Index(root, workshop, parents, refresh, noWrite);
            var catalog = new Catalog(index);
            var result = new Views(catalog, index);
            string header = result.Query(cmd, q);
            var errors = index.Problems.Concat(catalog.Errors).ToList();
            if (errors.Count > 0) Console.WriteLine(Text.Clip($"⚠ 覆盖不完整（{errors.Count} 项，详见 check）：{errors[0]}"));
            foreach (var notice in index.Notices.Take(2)) Console.WriteLine(Text.Clip(notice));
            int count = result.Rows.Count, pages = Math.Max(1, (count + 9) / 10);
            if (page > pages) throw new ArgumentException($"只有 {pages} 页");
            var rows = result.Rows.Skip(10 * (page - 1)).Take(10).ToList();
            Console.WriteLine(Text.Clip(header, 280));
            foreach (var row in rows) Console.WriteLine(Text.Clip(row, 260));
            Console.WriteLine($"共 {count} 条｜本页 {rows.Count} 条｜省略 {count - rows.Count} 条｜{page}/{pages}" + (page < pages ? $" → --page {page + 1}" : ""));
            if (stats) Console.WriteLine(index.Stats);
            return errors.Count == 0 ? 0 : 2;
        }
        catch (Exception e) { Console.Error.WriteLine(Text.Clip(e.Message, 300)); return 1; }
    }
}

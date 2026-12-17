using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

internal static class Text
{
    public static string Clip(string s, int length = 200)
    {
        s = s.Replace('\r', ' ').Replace('\n', ' ').Trim();
        return s.Length <= length ? s : s[..(length - 1)] + "…";
    }
    public static string Fold(string s) => Regex.Replace(s.Normalize(NormalizationForm.FormKC), @"[\s_·•-]+", "").ToUpperInvariant();
    public static string Stem(string s) => Regex.Replace(Fold(s), @"(?<=.)仙?蛊$", "");
}

internal sealed record Label(string Key, string Value, int Line);
internal sealed class Part
{
    public long Length { get; set; }
    public long Time { get; set; }
    public string Digest { get; set; } = "";
    public int Lines { get; set; }
    public List<Def> Defs { get; set; } = [];
    public Dictionary<string, string> Paths { get; set; } = [];
    public List<Label> Labels { get; set; } = [];
    public List<Evidence> Notes { get; set; } = [];
}

internal sealed record PackData(string Name, string Version, string File, long Length, long Time,
    string Fingerprint, List<ParentTitle> Titles);
internal sealed class Cache
{
    public Guid Build { get; set; } = typeof(Cache).Module.ModuleVersionId;
    public Dictionary<string, Part> Files { get; set; } = [];
    public Dictionary<string, PackData> Packages { get; set; } = [];
}

internal sealed class Index
{
    public SortedDictionary<string, Part> Files { get; } = new(StringComparer.Ordinal);
    public List<PackData> Packs { get; } = [];
    public List<string> Problems { get; } = [];
    public List<string> Notices { get; } = [];
    int parsed, read, reused, packsRead;
    public string Stats => $"源码/本地化/文档：文件读取={read} 源码解析={parsed} 文件复用={reused}；本体包重读={packsRead}（不含缓存、配置及版本清单）";

    static IEnumerable<string> Inputs(string root)
    {
        foreach (var path in Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories))
            yield return Path.GetRelativePath(root, path).Replace('\\', '/');
        foreach (var lang in new[] { "zhs", "eng" })
            foreach (var table in new[] { "cards", "relics", "powers" })
                yield return $"localization/{lang}/{table}.json";
        yield return "逐卡校勘.md";
        yield return "docs/蛊虫原著对照.md";
        yield return "docs/项目经验.md";
    }

    // Flat localization tables: preserve duplicate keys and the line of each key, not just its value.
    static void Labels(string text, Part part)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        var reader = new Utf8JsonReader(bytes);
        int line = 1, pos = 0;
        while (reader.Read())
        {
            if (reader.TokenType != JsonTokenType.PropertyName) continue;
            while (pos < reader.TokenStartIndex) if (bytes[pos++] == '\n') line++;
            string key = reader.GetString()!;
            if (!reader.Read() || reader.TokenType != JsonTokenType.String) throw new InvalidDataException($"{key} 不是字符串");
            if (key.EndsWith(".title") || key.EndsWith(".description"))
                part.Labels.Add(new(key, reader.GetString()!, line));
        }
    }

    Cache Load(string path)
    {
        if (!File.Exists(path)) return new();
        try
        {
            byte[] bytes = File.ReadAllBytes(path);
            if (bytes.Length <= 32 || !SHA256.HashData(bytes.AsSpan(32)).AsSpan().SequenceEqual(bytes.AsSpan(0, 32)))
                throw new InvalidDataException("校验和不符");
            var cache = JsonSerializer.Deserialize<Cache>(bytes.AsSpan(32))!;
            if (cache.Build == typeof(Cache).Module.ModuleVersionId) return cache;
            Notices.Add("工具版本已变，重建索引");
        }
        catch (Exception ex) { Notices.Add("缓存不可用，重新读取：" + ex.Message); }
        return new();
    }

    void Save(string path, Cache cache)
    {
        var temp = path + $".{Guid.NewGuid():N}.tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var payload = JsonSerializer.SerializeToUtf8Bytes(cache);
            using (var file = new FileStream(temp, FileMode.CreateNew))
            {
                file.Write(SHA256.HashData(payload));
                file.Write(payload);
            }
            File.Move(temp, path, true);
        }
        catch (IOException ex) { Notices.Add("无法保存缓存：" + ex.Message); }
        catch (UnauthorizedAccessException ex) { Notices.Add("只读，未保存缓存：" + ex.Message); }
    }

    public Index(string root, string? workshop, bool withParents, bool refresh, bool noWrite)
    {
        var path = Path.Combine(root, "obj", "locate", "index.bin");
        var cache = Load(path);
        bool dirty = false;
        foreach (var rel in Inputs(root))
        {
            try
            {
                var file = new FileInfo(Path.Combine(root, rel));
                var time = file.LastWriteTimeUtc.Ticks;
                var size = file.Length;
                cache.Files.TryGetValue(rel, out var old);
                if (!refresh && old != null && old.Length == size && old.Time == time)
                {
                    Files.Add(rel, old);
                    reused++;
                    continue;
                }
                var data = File.ReadAllBytes(file.FullName);
                read++;
                var hash = Convert.ToHexString(SHA256.HashData(data));
                var part = new Part { Digest = hash, Length = size, Time = time };
                if (!refresh && old?.Digest == hash) { part = old; part.Time = time; reused++; }
                else
                {
                    var text = new UTF8Encoding(false, true).GetString(data).TrimStart('\uFEFF');
                    part.Lines = text.Count(c => c == '\n') + 1;
                    if (rel.EndsWith(".cs")) { parsed++; Source.Parse(rel, text, part); }
                    else if (rel.EndsWith(".json")) Labels(text, part);
                    else part.Notes = Notes.Parse(rel, text);
                }
                file.Refresh();
                if (!file.Exists || file.Length != size || file.LastWriteTimeUtc.Ticks != time)
                    throw new IOException("读取期间文件发生变化，请重查");
                Files.Add(rel, part);
                dirty = true;
            }
            catch (Exception ex) { Problems.Add($"{rel}：{ex.Message}"); }
        }
        if (Files.Count != cache.Files.Count) dirty = true;
        cache.Files = new(Files);
        if (withParents)
        {
            try
            {
                foreach (var spec in Parents.Discover(root, workshop))
                {
                    try
                    {
                        var file = new FileInfo(spec.Pack);
                        var size = file.Length;
                        var time = file.LastWriteTimeUtc.Ticks;
                        var version = Parents.Version(spec.Manifest);
                        if (!refresh && cache.Packages.TryGetValue(spec.Name, out var pack) &&
                            pack.File == spec.Pack && pack.Length == size && pack.Time == time && pack.Version == version)
                        {
                            Packs.Add(pack);
                            continue;
                        }
                        packsRead++;
                        var titles = Parents.Read(spec.Pack);
                        var digest = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(titles)));
                        file.Refresh();
                        if (file.Length != size || file.LastWriteTimeUtc.Ticks != time) throw new IOException("包读取时变动，请重查");
                        pack = new(spec.Name, version, spec.Pack, size, time, digest, titles);
                        Packs.Add(pack);
                        cache.Packages[spec.Name] = pack;
                        dirty = true;
                    }
                    catch (Exception ex) { Problems.Add($"{spec.Name} 未核实：{ex.Message}"); }
                }
            }
            catch (Exception ex) { Problems.Add("工坊路径未核实：" + ex.Message); }
            if (Packs.Count != 2 && Problems.Count == 0) Problems.Add("缺少本体，双版本未完整核对");
        }
        if (dirty && !noWrite && Problems.Count == 0) Save(path, cache);
    }
}

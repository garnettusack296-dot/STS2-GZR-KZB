using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;

internal sealed record ParentSpec(string Name, string Manifest, string Pack);
internal sealed record ParentTitle(string Kind, string Id, string Title);

internal static class Parents
{
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private static readonly JsonDocumentOptions Strict = new() { AllowDuplicateProperties = false };

    public static IEnumerable<ParentSpec> Discover(string root, string? workshop)
    {
        var project = XDocument.Load(Path.Combine(root, "GZR_KZB.csproj"));
        string Property(string key) => project.Root!.Elements("PropertyGroup").Elements(key)
            .SingleOrDefault()?.Value.Trim() is { Length: > 0 } value
            ? value : throw new InvalidDataException($"GZR_KZB.csproj 缺少 {key}");

        var baseDir = string.IsNullOrWhiteSpace(workshop) ? Property("WorkshopDir") : workshop;
        foreach (var name in new[] { "GuZhenRen", "MyGuZhenRen" })
        {
            var dir = Property(name + "WorkshopDir").Replace("$(WorkshopDir)", baseDir)
                .Replace('\\', Path.DirectorySeparatorChar);
            if (dir.Contains("$(")) throw new InvalidDataException($"无法解析 {name}WorkshopDir：{dir}");
            dir = Path.GetFullPath(dir, root);
            yield return new(name, Path.Combine(dir, name + ".json"), Path.Combine(dir, name + ".pck"));
        }
    }

    public static string Version(string manifest)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(manifest, Utf8), Strict);
        if (doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("version", out var v)
            && v.ValueKind == JsonValueKind.String && v.GetString()?.Trim() is { Length: > 0 } version)
            return version;
        throw new InvalidDataException($"{manifest} 缺少有效的 version");
    }

    public static List<ParentTitle> Read(string pack)
    {
        using var file = File.OpenRead(pack);
        using var reader = new BinaryReader(file);
        // 仅接受两种实装本体的独立 PCK v3：Godot 4.5.1，未加密，偏移相对数据区。
        const ulong data = 112;
        if (file.Length < 112 || !reader.ReadBytes(4).AsSpan().SequenceEqual("GDPC"u8)
            || reader.ReadUInt32() != 3 || reader.ReadUInt32() != 4 || reader.ReadUInt32() != 5
            || reader.ReadUInt32() != 1 || reader.ReadUInt32() != 2 || reader.ReadUInt64() != data)
            throw new InvalidDataException($"不支持的 PCK 头：{pack}");

        var directory = reader.ReadUInt64();
        if (directory < data || directory > (ulong)file.Length - 4)
            throw new InvalidDataException($"PCK 目录越界：{pack}");
        file.Position = (long)directory;
        var count = reader.ReadUInt32();
        if (count > (file.Length - file.Position) / 44)
            throw new InvalidDataException($"PCK 目录条目数越界：{count}");
        var entries = new Dictionary<string, (long Start, ulong Size, byte[] Digest)>(StringComparer.Ordinal);
        for (var i = 0; i < count; i++)
        {
            var length = reader.ReadUInt32();
            if (length is 0 or > 4096 || length + 36 > file.Length - file.Position)
                throw new InvalidDataException($"PCK 目录第 {i + 1} 项长度越界");
            var path = Utf8.GetString(reader.ReadBytes((int)length)).TrimEnd('\0');
            var offset = reader.ReadUInt64();
            var size = reader.ReadUInt64();
            var digest = reader.ReadBytes(16);
            if (reader.ReadUInt32() != 0 || path.Length == 0 || path.Contains('\0'))
                throw new InvalidDataException($"不支持的 PCK 目录项：{path}");
            if (offset > directory - data || size > directory - data - offset)
                throw new InvalidDataException($"PCK 文件越界：{path}");
            if (!entries.TryAdd(path, ((long)(data + offset), size, digest)))
                throw new InvalidDataException($"PCK 重复路径：{path}");
        }
        if (file.Position != file.Length) throw new InvalidDataException($"PCK 目录长度不符：{pack}");

        var titles = new List<ParentTitle>();
        foreach (var kind in new[] { "card", "relic", "power" })
        {
            var path = $"{Path.GetFileNameWithoutExtension(pack)}/localization/zhs/{kind}s.json";
            if (!entries.TryGetValue(path, out var entry)) throw new InvalidDataException($"PCK 缺表：{path}");
            if (entry.Size is 0 or > 8 * 1024 * 1024) throw new InvalidDataException($"表大小异常：{path}");
            file.Position = entry.Start;
            var bytes = reader.ReadBytes((int)entry.Size);
            if (!MD5.HashData(bytes).AsSpan().SequenceEqual(entry.Digest))
                throw new InvalidDataException($"PCK 表摘要不符：{path}");
            using var doc = JsonDocument.Parse(Utf8.GetString(bytes).TrimStart('\uFEFF'), Strict);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) throw new InvalidDataException($"不是键值表：{path}");
            int before = titles.Count;
            foreach (var item in doc.RootElement.EnumerateObject())
            {
                if (!item.Name.EndsWith(".title", StringComparison.Ordinal)) continue;
                var id = item.Name[..^6];
                var title = item.Value.ValueKind == JsonValueKind.String ? item.Value.GetString() : null;
                if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(title))
                    throw new InvalidDataException($"标题无效：{path} / {item.Name}");
                titles.Add(new(kind, id, title));
            }
            if (titles.Count == before) throw new InvalidDataException($"表中没有标题：{path}");
        }
        return titles;
    }
}

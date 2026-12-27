using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace PCL.Core.Minecraft.Verified;

/// <summary>rust-mc 验证过兼容的文件清单（rust-mc 仓库的 <c>compat/verified.json</c>）。</summary>
public sealed class VerifiedCatalog
{
    public const int SupportedFormat = 1;

    private readonly Dictionary<string, List<VerifiedItem>> _byProject = new(StringComparer.Ordinal);
    private readonly Dictionary<string, VerifiedItem> _bySha512 =
        new(StringComparer.OrdinalIgnoreCase);

    private VerifiedCatalog(string gameVersion, IReadOnlyList<VerifiedItem> items)
    {
        GameVersion = gameVersion;
        Items = items;
        foreach (var item in items)
        {
            if (!_bySha512.TryAdd(item.Sha512, item))
                throw new InvalidDataException($"兼容清单里有重复的文件：{item.FileName}");
            _AddProject(item.ModrinthProject, item);
            if (item.CurseForgeProject is { } project)
                _AddProject(project, item);
        }
    }

    public string GameVersion { get; }

    public IReadOnlyList<VerifiedItem> Items { get; }

    /// <summary>解析清单。未知的类别和支持方式会被跳过，其他任何错误都使整份清单无效。</summary>
    /// <exception cref="InvalidDataException">清单的格式版本不受支持，或内容不完整。</exception>
    public static VerifiedCatalog Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            var format = root.GetProperty("format").GetInt32();
            if (format != SupportedFormat)
                throw new InvalidDataException($"不支持的兼容清单格式：{format}");
            var items = root
                .GetProperty("items")
                .EnumerateArray()
                .Select(_ParseItem)
                .OfType<VerifiedItem>()
                .ToList();
            return new VerifiedCatalog(_Text(root, "game"), items);
        }
        catch (Exception ex) when (ex
                                       is JsonException
                                       or KeyNotFoundException
                                       or InvalidOperationException
                                       or FormatException)
        {
            throw new InvalidDataException("兼容清单无法解析", ex);
        }
    }

    /// <summary>某个类别的工程编号，按清单里的顺序，不重复。</summary>
    public IReadOnlyList<string> GetProjectIds(VerifiedKind kind, bool curseForge)
    {
        return
        [
            .. Items
                .Where(item => item.Kind == kind)
                .Select(item => curseForge ? item.CurseForgeProject : item.ModrinthProject)
                .OfType<string>()
                .Distinct()
        ];
    }

    /// <summary>工程在清单里的类别。来源网站可能把数据包标成模组，因此以清单为准。</summary>
    public VerifiedKind? GetProjectKind(string projectId)
    {
        return _byProject.TryGetValue(projectId, out var items) ? items[0].Kind : null;
    }

    /// <summary>按来源网站的工程编号、文件编号和 SHA-1 查找，三者都一致才算验证过。</summary>
    public VerifiedItem? FindRemoteFile(string projectId, string fileId, string sha1)
    {
        return _byProject.TryGetValue(projectId, out var items)
            ? items.FirstOrDefault(item =>
                fileId == (projectId == item.ModrinthProject
                    ? item.ModrinthVersion
                    : item.CurseForgeFile)
                && string.Equals(item.Sha1, sha1, StringComparison.OrdinalIgnoreCase))
            : null;
    }

    /// <summary>按内容查找本机文件，与文件名无关。</summary>
    public VerifiedItem? FindBySha512(string sha512)
    {
        return _bySha512.GetValueOrDefault(sha512);
    }

    private void _AddProject(string id, VerifiedItem item)
    {
        if (!_byProject.TryGetValue(id, out var items))
            _byProject[id] = items = [];
        else if (items[0].Kind != item.Kind)
            throw new InvalidDataException($"兼容清单里工程 {id} 有两种类别");
        items.Add(item);
    }

    private static VerifiedItem? _ParseItem(JsonElement element)
    {
        VerifiedKind? kind = _Text(element, "kind") switch
        {
            "mod" => VerifiedKind.Mod,
            "datapack" => VerifiedKind.DataPack,
            "resourcepack" => VerifiedKind.ResourcePack,
            "shader" => VerifiedKind.Shader,
            _ => null
        };
        VerifiedSupport? support = _Text(element, "support") switch
        {
            "native" => VerifiedSupport.Native,
            "bridge" => VerifiedSupport.Bridge,
            "data" => VerifiedSupport.Data,
            _ => null
        };
        if (kind is null || support is null) return null;

        var modrinth = element.GetProperty("modrinth");
        var file = element.GetProperty("file");
        var install = element.GetProperty("install");
        var curseForge = element.TryGetProperty("curseforge", out var value)
            ? value
            : (JsonElement?)null;

        var directory = _Text(install, "dir");
        if (directory != _DirectoryOf(kind.Value))
            throw new InvalidDataException($"兼容清单里的安装目录不对：{directory}");

        return new VerifiedItem
        {
            Kind = kind.Value,
            Name = _Text(element, "name"),
            ModrinthProject = _Text(modrinth, "project"),
            ModrinthVersion = _Text(modrinth, "version"),
            VersionNumber = _Text(modrinth, "number"),
            CurseForgeProject = curseForge?.GetProperty("project").GetInt64().ToString(),
            CurseForgeFile = curseForge?.GetProperty("file").GetInt64().ToString(),
            FileName = _FileName(file),
            Size = file.GetProperty("size").GetInt64(),
            Sha1 = _Hash(file, "sha1", 40),
            Sha512 = _Hash(file, "sha512", 128),
            InstallDirectory = directory,
            InstallName = _FileName(install),
            Support = support.Value,
            PortedModId = element.TryGetProperty("mod", out var mod) ? _ModId(mod.GetString()) : null
        };
    }

    // 要写进启动参数，用逗号分隔
    private static string _ModId(string? id)
    {
        return !string.IsNullOrEmpty(id)
            && id.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '_')
                ? id
                : throw new InvalidDataException($"兼容清单里的模组 id 不能用：{id}");
    }

    private static string _DirectoryOf(VerifiedKind kind)
    {
        return kind switch
        {
            VerifiedKind.Mod => "mods",
            VerifiedKind.DataPack => "datapacks",
            VerifiedKind.ResourcePack => "resourcepacks",
            VerifiedKind.Shader => "shaderpacks",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
        };
    }

    private static string _Text(JsonElement element, string name)
    {
        var text = element.GetProperty(name).GetString();
        return string.IsNullOrWhiteSpace(text)
            ? throw new InvalidDataException($"兼容清单里的 {name} 是空的")
            : text;
    }

    // 清单会从网络刷新，文件名要拼进安装路径，不能带目录
    private static string _FileName(JsonElement element)
    {
        var name = _Text(element, "name");
        return name is "." or ".." || name.AsSpan().IndexOfAny("/\\:*?\"<>|") >= 0
            ? throw new InvalidDataException($"兼容清单里的文件名不能用：{name}")
            : name;
    }

    private static string _Hash(JsonElement element, string name, int length)
    {
        var hash = _Text(element, name);
        return hash.Length == length && hash.All(char.IsAsciiHexDigit)
            ? hash
            : throw new InvalidDataException($"兼容清单里的 {name} 不对：{hash}");
    }
}

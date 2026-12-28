using System.Linq;

namespace PCL.Core.Minecraft.Verified;

public enum VerifiedKind
{
    Mod,
    DataPack,
    ResourcePack,
    Shader
}

public enum VerifiedSupport
{
    /// <summary>游戏里有 Rust 移植版。</summary>
    Native,

    /// <summary>走兼容桥，需要 Java 25。</summary>
    Bridge,

    /// <summary>只有数据。</summary>
    Data
}

/// <summary>一个验证过兼容的确切文件。</summary>
public sealed record VerifiedItem
{
    public required VerifiedKind Kind { get; init; }
    public required string Name { get; init; }
    public required string ModrinthProject { get; init; }
    public required string ModrinthVersion { get; init; }

    /// <summary>只用于显示，来源网站上的写法可能和文件名不一致。</summary>
    public required string VersionNumber { get; init; }

    public string? CurseForgeProject { get; init; }
    public string? CurseForgeFile { get; init; }
    public required string FileName { get; init; }
    public required long Size { get; init; }
    public required string Sha1 { get; init; }
    public required string Sha512 { get; init; }

    /// <summary>安装到哪个目录：数据包在世界存档里，其余在游戏目录里。</summary>
    public required string InstallDirectory { get; init; }

    /// <summary>安装后的文件名，可能和下载的文件名不同。</summary>
    public required string InstallName { get; init; }

    public required VerifiedSupport Support { get; init; }

    /// <summary>移植版的模组编号，它的文件叫 <c>&lt;编号&gt;.dll</c>。</summary>
    public string? NativeId { get; init; }

    /// <summary>编号要拼进文件名，只能是小写字母、数字、下划线和横线。</summary>
    public static bool IsValidNativeId(string? id)
    {
        return !string.IsNullOrEmpty(id)
            && id.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c is '_' or '-');
    }
}

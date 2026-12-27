using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace PCL.Core.Minecraft.RustMc;

/// <summary>rust-mc 客户端的启动参数。</summary>
/// <param name="GameDirectory">存档、设置、模组等所在的目录。</param>
/// <param name="ClientJar">官方客户端 jar；客户端从它往上三层找 <c>assets</c>。</param>
/// <param name="LogFile">客户端把输出写到这里。不用管道接：启动器先关掉时，断开的管道会让客户端崩溃。</param>
public sealed record RustMcCommandLine(string GameDirectory, string ClientJar, string LogFile)
{
    /// <summary>启动后直接进的存档。</summary>
    public string? World { get; init; }

    /// <summary>要启用的移植版模组。用户自己填了 <c>--mods</c> 时以用户的为准。</summary>
    public IReadOnlyList<string> Mods { get; init; } = [];

    /// <summary>用户自己填的参数，原样接在最后。</summary>
    public string? ExtraArguments { get; init; }

    public override string ToString()
    {
        var builder = new StringBuilder();
        _Append(builder, "--game-dir", Path.TrimEndingDirectorySeparator(GameDirectory));
        _Append(builder, "--jar", ClientJar);
        _Append(builder, "--log", LogFile);
        if (Mods.Count > 0 && !_HasOption(ExtraArguments, "--mods"))
            _Append(builder, "--mods", string.Join(',', Mods));
        if (!string.IsNullOrEmpty(World))
            _Append(builder, "--world", World);
        if (!string.IsNullOrWhiteSpace(ExtraArguments))
            builder.Append(' ').Append(ExtraArguments.Trim());
        return builder.ToString();
    }

    private static bool _HasOption(string? arguments, string name)
    {
        return arguments is not null
            && arguments
                .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                .Contains(name);
    }

    private static void _Append(StringBuilder builder, string name, string value)
    {
        // 末尾的反斜杠会把后面的引号转义掉
        if (value.Contains('"') || value.EndsWith('\\'))
            throw new ArgumentException($"{name} 的值不能含引号或以反斜杠结尾：{value}");
        if (builder.Length > 0) builder.Append(' ');
        builder.Append(name).Append(" \"").Append(value).Append('"');
    }
}

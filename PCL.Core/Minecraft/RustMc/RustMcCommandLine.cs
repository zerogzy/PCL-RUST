using System;
using System.IO;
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

    /// <summary>这次是谁在玩；null 是不告诉客户端。0.1.1 和更早的客户端会把令牌打印进日志，不能给。</summary>
    public RustMcPlayer? Player { get; init; }

    /// <summary>用户自己填的参数，原样接在最后。</summary>
    public string? ExtraArguments { get; init; }

    /// <summary>可以写进日志的写法，令牌换成了星号。要启动进程用 <see cref="ToArguments" />。</summary>
    public override string ToString()
    {
        return _Build(false);
    }

    /// <summary>完整的启动参数。有令牌，不能写进日志。</summary>
    public string ToArguments()
    {
        return _Build(true);
    }

    private string _Build(bool includeToken)
    {
        var builder = new StringBuilder();
        _Append(builder, "--game-dir", Path.TrimEndingDirectorySeparator(GameDirectory));
        _Append(builder, "--jar", ClientJar);
        _Append(builder, "--log", LogFile);
        if (!string.IsNullOrEmpty(World))
            _Append(builder, "--world", World);
        if (Player is not null)
        {
            _AppendEscaped(builder, "--username", Player.Name);
            _AppendEscaped(builder, "--uuid", Player.Uuid);
            if (Player is { AccountRoot: { } root, AccessToken: { } token })
            {
                _AppendEscaped(builder, "--yggdrasilRoot", root);
                _AppendEscaped(builder, "--accessToken", includeToken ? token : "***");
            }
        }

        if (!string.IsNullOrWhiteSpace(ExtraArguments))
            builder.Append(' ').Append(ExtraArguments.Trim());
        return builder.ToString();
    }

    private static void _Append(StringBuilder builder, string name, string value)
    {
        // 末尾的反斜杠会把后面的引号转义掉
        if (value.Contains('"') || value.EndsWith('\\'))
            throw new ArgumentException($"{name} 的值不能含引号或以反斜杠结尾：{value}");
        if (builder.Length > 0) builder.Append(' ');
        builder.Append(name).Append(" \"").Append(value).Append('"');
    }

    /// <summary>
    /// 名字之类由别处给的值，什么字都可能有，照 Windows 的规矩转义。
    /// 用等号连着，值以 <c>--</c> 开头也不会当成别的参数。
    /// </summary>
    private static void _AppendEscaped(StringBuilder builder, string name, string value)
    {
        if (builder.Length > 0) builder.Append(' ');
        builder.Append(name).Append("=\"");
        var backslashes = 0;
        foreach (var c in value)
        {
            // 引号前面和末尾的反斜杠要写两遍，别处的照写
            if (c == '"')
                builder.Append('\\', backslashes + 1);
            backslashes = c == '\\' ? backslashes + 1 : 0;
            builder.Append(c);
        }

        builder.Append('\\', backslashes).Append('"');
    }
}

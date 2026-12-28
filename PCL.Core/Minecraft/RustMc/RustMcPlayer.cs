using System;
using System.Globalization;
using System.Linq;
using System.Text;
using PCL.Core.Minecraft.Profile.Models;

namespace PCL.Core.Minecraft.RustMc;

/// <summary>交给 rust-mc 的玩家身份。</summary>
/// <param name="AccountRoot">账号服务器的接口根地址；离线的是 null。</param>
/// <param name="AccessToken">账号的令牌；离线的是 null。令牌是明文，不能写进日志。</param>
public sealed record RustMcPlayer(
    string Name,
    string Uuid,
    string? AccountRoot = null,
    string? AccessToken = null)
{
    private const int MaxNameLength = 16;

    /// <summary>会弄乱选择器、引号或文件名的符号。</summary>
    private const string ForbiddenSymbols = "@\"'\\/:*?<>|§";

    private const string AuthServerSuffix = "/authserver";

    /// <summary>rust-mc 能验证的账号：第三方（Yggdrasil）。离线和微软账号只用名字和 UUID。</summary>
    public static bool HasSupportedAccount(McProfile? profile)
    {
        return profile is { ProfileType: ProfileType.Authlib or ProfileType.YggdrasilConnect }
            && !string.IsNullOrEmpty(profile.Server);
    }

    public static RustMcPlayer FromProfile(McProfile profile)
    {
        return HasSupportedAccount(profile)
            ? new RustMcPlayer(
                profile.UserName,
                profile.Uuid,
                GetAccountRoot(profile),
                profile.AccessToken)
            : new RustMcPlayer(profile.UserName, profile.Uuid);
    }

    /// <summary>档案的账号服务器接口根地址，末尾没有斜杠。</summary>
    public static string GetAccountRoot(McProfile profile)
    {
        var server = profile.Server!.TrimEnd('/');
        return server.EndsWith(AuthServerSuffix, StringComparison.OrdinalIgnoreCase)
            ? server[..^AuthServerSuffix.Length]
            : server;
    }

    /// <summary>
    /// 名字能不能用：1 到 16 个字，可以是中文，不能有空白、看不见的字符和几个符号。
    /// 和客户端的规矩一样，不能用的名字它不启动。
    /// </summary>
    public static bool IsValidName(string? name)
    {
        return name is { Length: >= 1 and <= MaxNameLength }
            && name.AsSpan().IndexOfAny(ForbiddenSymbols) < 0
            && name.EnumerateRunes().All(rune =>
                rune != Rune.ReplacementChar
                && Rune.GetUnicodeCategory(rune) is not (
                    UnicodeCategory.Control
                    or UnicodeCategory.Format
                    or UnicodeCategory.Surrogate
                    or UnicodeCategory.PrivateUse
                    or UnicodeCategory.OtherNotAssigned
                    or UnicodeCategory.SpaceSeparator
                    or UnicodeCategory.LineSeparator
                    or UnicodeCategory.ParagraphSeparator));
    }

    // 记录类型默认的 ToString 会带上令牌
    public override string ToString()
    {
        return $"{Name} ({Uuid}{(AccountRoot is null ? "" : $", {AccountRoot}")})";
    }
}

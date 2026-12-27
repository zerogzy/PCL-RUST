using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using PCL.Core.Minecraft.Profile.Models;

namespace PCL.Core.Minecraft.RustMc;

/// <summary>
/// 游戏目录里的 <c>account.json</c>：启动器把登录好的第三方账号交给 rust-mc，格式由客户端定。
/// 客户端会刷新令牌并写回，所以下次启动前要先把新令牌读回来。令牌是明文，不能写进日志。
/// </summary>
public static class RustMcAccountFile
{
    public const string FileName = "account.json";

    private const string AuthServerSuffix = "/authserver";

    private static readonly JsonSerializerOptions _WriteOptions = new() { WriteIndented = true };

    /// <summary>rust-mc 能用的账号：第三方（Yggdrasil）。离线和微软账号按没登录启动。</summary>
    public static bool IsSupported(McProfile? profile)
    {
        return profile is { ProfileType: ProfileType.Authlib or ProfileType.YggdrasilConnect }
            && !string.IsNullOrEmpty(profile.Server);
    }

    /// <summary>读取账号文件；没有文件或内容不是 JSON 对象时返回 null，和客户端一样当作没登录。</summary>
    public static JsonObject? Read(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            return JsonNode.Parse(File.ReadAllText(path)) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>文件里的登录是不是这个档案的。玩家在游戏里自己登录的不算。</summary>
    public static bool IsFor(JsonObject account, McProfile profile)
    {
        return IsSupported(profile)
            && string.Equals(
                _GetString(account, "server")?.TrimEnd('/'),
                _GetRoot(profile),
                StringComparison.OrdinalIgnoreCase)
            && _GetString(account, "clientToken") == profile.ClientToken
            && Guid.TryParse(_GetString(account["profile"] as JsonObject, "id"), out var id)
            && Guid.TryParse(profile.Uuid, out var profileId)
            && id == profileId;
    }

    /// <summary>
    /// 客户端刷新过令牌时，把新的收进档案。
    /// </summary>
    /// <param name="account">账号文件的内容。</param>
    /// <param name="profile">要更新的档案。</param>
    /// <param name="knownTokenHash">上次写进或读过这个文件的令牌的 <see cref="GetTokenHash" />。</param>
    /// <returns>档案是否更新了。</returns>
    public static bool TryAdoptToken(JsonObject account, McProfile profile, string knownTokenHash)
    {
        var token = _GetString(account, "accessToken");
        if (string.IsNullOrEmpty(token)
            || !IsFor(account, profile)
            || GetTokenHash(token) == knownTokenHash
            || token == profile.AccessToken)
            return false;
        profile.AccessToken = token;
        return true;
    }

    /// <summary>写账号文件。原来就是这个档案的时，留着客户端存的皮肤等内容。</summary>
    public static void Write(string path, McProfile profile)
    {
        if (!IsSupported(profile))
            throw new ArgumentException("rust-mc 不支持这种账号", nameof(profile));

        var account = Read(path) is { } existing && IsFor(existing, profile) ? existing : [];
        var root = _GetRoot(profile);
        account["server"] = root;
        account["serverName"] = string.IsNullOrEmpty(profile.ServerName) ? root : profile.ServerName;
        account["username"] = string.IsNullOrEmpty(profile.LoginName)
            ? profile.UserName
            : profile.LoginName;
        account["accessToken"] = profile.AccessToken;
        account["clientToken"] = profile.ClientToken;
        account["skinDomains"] ??= new JsonArray();
        if (account["profile"] is not JsonObject role)
            account["profile"] = role = [];
        role["id"] = profile.Uuid;
        role["name"] = profile.UserName;

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, account.ToJsonString(_WriteOptions));
        File.Move(temp, path, true);
    }

    /// <summary>用来记住令牌而不另存一份明文。</summary>
    public static string GetTokenHash(string token)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }

    private static string _GetRoot(McProfile profile)
    {
        var server = profile.Server!.TrimEnd('/');
        return server.EndsWith(AuthServerSuffix, StringComparison.OrdinalIgnoreCase)
            ? server[..^AuthServerSuffix.Length]
            : server;
    }

    private static string? _GetString(JsonObject? json, string key)
    {
        return json?[key] is JsonValue value && value.TryGetValue(out string? text) ? text : null;
    }
}

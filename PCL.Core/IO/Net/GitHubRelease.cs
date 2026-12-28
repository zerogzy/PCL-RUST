using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace PCL.Core.IO.Net;

/// <summary>发行版里的一个文件。</summary>
/// <param name="Sha256">GitHub 算好的校验值，小写十六进制；早期上传的文件没有。</param>
public sealed record GitHubAsset(string Name, string Url, long Size, string? Sha256);

/// <summary>GitHub 仓库的一个发行版。</summary>
public sealed record GitHubRelease(string Tag, string Notes, IReadOnlyList<GitHubAsset> Assets)
{
    private const string DigestPrefix = "sha256:";

    /// <summary>取最新的正式版，草稿和预发布版不算；一个都没有发过时返回 null。</summary>
    /// <param name="repository"><c>所有者/仓库名</c>。</param>
    public static Task<GitHubRelease?> GetLatestAsync(
        string repository,
        CancellationToken cancellationToken)
    {
        return _GetAsync($"{repository}/releases/latest", cancellationToken);
    }

    /// <summary>取某个标签的发行版；没有时返回 null。</summary>
    /// <param name="repository"><c>所有者/仓库名</c>。</param>
    public static Task<GitHubRelease?> GetByTagAsync(
        string repository,
        string tag,
        CancellationToken cancellationToken)
    {
        return _GetAsync(
            $"{repository}/releases/tags/{Uri.EscapeDataString(tag)}",
            cancellationToken);
    }

    private static async Task<GitHubRelease?> _GetAsync(
        string path,
        CancellationToken cancellationToken)
    {
        using var client = NetworkService.GetClient();
        using var response = await client
            .GetAsync(
                $"https://api.github.com/repos/{path}",
                cancellationToken)
            .ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;
        response.EnsureSuccessStatusCode();
        return Parse(
            await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
    }

    public static GitHubRelease Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            var assets = new List<GitHubAsset>();
            foreach (var asset in root.GetProperty("assets").EnumerateArray())
                assets.Add(
                    new GitHubAsset(
                        _GetString(asset, "name"),
                        _GetString(asset, "browser_download_url"),
                        asset.GetProperty("size").GetInt64(),
                        _GetSha256(asset)));
            return new GitHubRelease(
                _GetString(root, "tag_name"),
                root.TryGetProperty("body", out var body) ? body.GetString() ?? "" : "",
                assets);
        }
        catch (Exception ex) when (ex
                                       is JsonException
                                       or KeyNotFoundException
                                       or InvalidOperationException
                                       or FormatException)
        {
            throw new InvalidDataException("GitHub 返回的发行版信息读不懂", ex);
        }
    }

    private static string _GetString(JsonElement element, string name)
    {
        return element.GetProperty(name).GetString() ?? throw new FormatException($"缺少 {name}");
    }

    private static string? _GetSha256(JsonElement asset)
    {
        return asset.TryGetProperty("digest", out var digest)
            && digest.GetString() is { } value
            && value.StartsWith(DigestPrefix, StringComparison.OrdinalIgnoreCase)
                ? value[DigestPrefix.Length..].ToLowerInvariant()
                : null;
    }
}

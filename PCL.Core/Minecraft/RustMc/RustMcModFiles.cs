using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using PCL.Core.IO;
using PCL.Core.IO.Net;
using PCL.Core.Logging;
using PCL.Core.Minecraft.Verified;

namespace PCL.Core.Minecraft.RustMc;

/// <summary>
/// 让 <c>mods</c> 里移植版模组的 <c>&lt;id&gt;.dll</c> 和客户端是同一个版本。
/// 客户端不装别的版本的 dll，也不会报错退出，存档里这些模组的东西就丢了，所以启动前一定要配齐。
/// </summary>
/// <param name="gameDirectory">游戏目录。</param>
/// <param name="cacheDirectory">存放下载好的 dll 的目录，每个客户端版本一个。</param>
public sealed class RustMcModFiles(string gameDirectory, string cacheDirectory)
{
    /// <summary>记着哪些 dll 是跟着 jar 放进来的，jar 拿走以后一起拿走。玩家自己放的不在里面。</summary>
    public const string ManifestName = "launcher-mods.json";

    private const string Extension = ".dll";

    private string ModsDirectory => Path.Combine(gameDirectory, "mods");

    private string ManifestPath => Path.Combine(gameDirectory, ManifestName);

    /// <summary>这个游戏目录要哪些模组的 dll：放了验证过的 jar 的移植版，和已经放在里面的 dll。</summary>
    /// <param name="catalog">兼容清单。</param>
    /// <param name="getSha512">算文件的 SHA-512。</param>
    public RustMcModPlan CreatePlan(VerifiedCatalog catalog, Func<string, string> getSha512)
    {
        if (!Directory.Exists(ModsDirectory))
            return new RustMcModPlan([], []);

        var fromJars = Directory
            .EnumerateFiles(ModsDirectory, "*.jar")
            .Select(file => catalog.FindBySha512(getSha512(file)))
            .Where(item => item?.Support == VerifiedSupport.Native)
            .Select(item => item!.NativeId)
            .OfType<string>()
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var orphans = _ReadManifest().Where(id => !fromJars.Contains(id)).ToList();
        var present = GetPresent().Except(orphans, StringComparer.OrdinalIgnoreCase);
        return new RustMcModPlan(
            [.. fromJars.Union(present, StringComparer.OrdinalIgnoreCase).Order(StringComparer.Ordinal)],
            orphans);
    }

    /// <summary>从发行版的文件里找出要装或要换的 dll。发行版里没有的不管，可能是玩家自己的模组。</summary>
    public IReadOnlyList<GitHubAsset> FindOutdated(
        RustMcModPlan plan,
        IReadOnlyList<GitHubAsset> releaseFiles)
    {
        return
        [
            .. plan
                .Wanted
                .Select(id => FindFile(releaseFiles, id))
                .OfType<GitHubAsset>()
                .Where(asset => !_Matches(Path.Combine(ModsDirectory, asset.Name), asset))
        ];
    }

    /// <summary>某个模组在发行版里的 dll；没有校验值的不要。</summary>
    public static GitHubAsset? FindFile(IReadOnlyList<GitHubAsset> releaseFiles, string id)
    {
        return releaseFiles.FirstOrDefault(asset =>
            asset.Sha256 is not null
            && string.Equals(asset.Name, id + Extension, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>下载到哪里。</summary>
    public string GetCachePath(GitHubAsset asset)
    {
        return Path.Combine(cacheDirectory, asset.Name);
    }

    /// <summary>把下载好的 dll 放进 <c>mods</c>，再拿走 jar 已经不在的。</summary>
    public void Apply(RustMcModPlan plan, IReadOnlyList<GitHubAsset> outdated)
    {
        var managed = _ReadManifest().ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var asset in outdated)
        {
            if (!File.Exists(Path.Combine(ModsDirectory, asset.Name))
                && managed.Add(Path.GetFileNameWithoutExtension(asset.Name)))
                // 先记下来：中途退出也不会留下没人管的 dll
                _WriteManifest(managed);
            _Put(asset);
        }

        foreach (var id in plan.Orphans)
            try
            {
                File.Delete(Path.Combine(ModsDirectory, id + Extension));
                managed.Remove(id);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                LogWrapper.Warn(ex, "RustMc", $"模组文件还在用，下次再删：{id}{Extension}");
            }

        _WriteManifest(managed);
    }

    /// <summary><c>mods</c> 里已经有 dll 的模组。</summary>
    public IReadOnlyList<string> GetPresent()
    {
        return Directory.Exists(ModsDirectory)
            ?
            [
                .. Directory
                    .EnumerateFiles(ModsDirectory, $"*{Extension}")
                    .Select(file => Path.GetFileNameWithoutExtension(file))
            ]
            : [];
    }

    /// <summary>按玩家的意思装上下载好的 dll。以后跟着客户端换版本，但不会自动拿走。</summary>
    public void Install(IReadOnlyList<GitHubAsset> assets)
    {
        Directory.CreateDirectory(ModsDirectory);
        foreach (var asset in assets)
            _Put(asset);
    }

    /// <summary>按顺序删掉这些模组的 dll。</summary>
    public void Remove(IReadOnlyList<string> ids)
    {
        foreach (var id in ids)
            File.Delete(Path.Combine(ModsDirectory, id + Extension));
    }

    private void _Put(GitHubAsset asset)
    {
        var source = GetCachePath(asset);
        if (!_Matches(source, asset))
            throw new InvalidDataException($"模组文件 {asset.Name} 的 SHA256 不是 {asset.Sha256}");
        var target = Path.Combine(ModsDirectory, asset.Name);
        var temporary = target + ".tmp";
        File.Copy(source, temporary, true);
        File.Move(temporary, target, true);
    }

    private static bool _Matches(string path, GitHubAsset asset)
    {
        return File.Exists(path)
            && new FileInfo(path).Length == asset.Size
            && string.Equals(
                Files.GetFileSha256(path),
                asset.Sha256,
                StringComparison.OrdinalIgnoreCase);
    }

    private IReadOnlyList<string> _ReadManifest()
    {
        if (!File.Exists(ManifestPath))
            return [];
        try
        {
            // 要拼进路径再删，不能带目录
            return
            [
                .. (JsonSerializer.Deserialize<string[]>(File.ReadAllText(ManifestPath)) ?? [])
                .Where(VerifiedItem.IsValidNativeId)
            ];
        }
        catch (JsonException ex)
        {
            LogWrapper.Warn(ex, "RustMc", $"读不懂 {ManifestPath}，当作没有");
            return [];
        }
    }

    private void _WriteManifest(IReadOnlyCollection<string> ids)
    {
        if (ids.Count == 0)
            File.Delete(ManifestPath);
        else
            File.WriteAllText(
                ManifestPath,
                JsonSerializer.Serialize(ids.Order(StringComparer.Ordinal)));
    }
}

/// <param name="Wanted">要有 dll 的模组编号。</param>
/// <param name="Orphans">以前跟着 jar 放进来、现在 jar 不在了的，要拿走。</param>
public sealed record RustMcModPlan(IReadOnlyList<string> Wanted, IReadOnlyList<string> Orphans);

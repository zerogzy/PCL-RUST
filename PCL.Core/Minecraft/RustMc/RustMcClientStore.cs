using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using PCL.Core.IO;
using PCL.Core.IO.Net;
using PCL.Core.Logging;
using PCL.Core.Utils;

namespace PCL.Core.Minecraft.RustMc;

/// <summary>装好的一份 rust-mc 客户端。</summary>
public sealed record RustMcClient(SemVer Version, string Directory)
{
    private const string ReleaseFilesName = "release-files.json";

    /// <summary>最后一个自己管登录、从 <c>account.json</c> 读账号的版本。</summary>
    private static readonly SemVer _LastWithOwnLogin = new(0, 1, 1);

    public string ExecutablePath => Path.Combine(Directory, RustMcClientStore.ExecutableName);

    /// <summary>更新的版本从启动参数拿账号，移植版模组也从 exe 里拆成了单独的 dll。</summary>
    public bool IsModern => Version.CompareTo(_LastWithOwnLogin) > 0;

    /// <summary>下载好的模组 dll，跟着这个版本一起删。</summary>
    public string ModCacheDirectory => Path.Combine(Directory, "launcher-mods");

    /// <summary>记下来的发行版文件清单，不用每次启动都问 GitHub；没记过时返回 null。</summary>
    public IReadOnlyList<GitHubAsset>? ReadReleaseFiles()
    {
        var path = Path.Combine(Directory, ReleaseFilesName);
        try
        {
            return File.Exists(path)
                ? JsonSerializer.Deserialize<GitHubAsset[]>(File.ReadAllText(path))
                : null;
        }
        catch (JsonException ex)
        {
            LogWrapper.Warn(ex, "RustMc", $"读不懂 {path}，重新取");
            return null;
        }
    }

    public void WriteReleaseFiles(IReadOnlyList<GitHubAsset> files)
    {
        File.WriteAllText(
            Path.Combine(Directory, ReleaseFilesName),
            JsonSerializer.Serialize(files));
    }
}

/// <summary>管理从官方发行版下载的客户端：每个版本一个文件夹，名字就是版本号。</summary>
public sealed class RustMcClientStore(string root)
{
    public const string Repository = "zerogzy/rust-mc";
    public const string ExecutableName = "client.exe";

    private const string PackageSuffix = "-windows-x64.zip";

    /// <summary>正在装的和等着删的都用这个开头，不会当成装好的版本。</summary>
    private const string TemporaryPrefix = ".tmp-";

    /// <summary>从发行版里挑出 Windows 的压缩包。没有校验值的不要，没法确认下载得对不对。</summary>
    public static GitHubAsset? FindPackage(GitHubRelease release)
    {
        return release.Assets.FirstOrDefault(asset =>
            asset.Sha256 is not null
            && asset.Name.EndsWith(PackageSuffix, StringComparison.OrdinalIgnoreCase));
    }

    public RustMcClient? GetInstalled()
    {
        return !Directory.Exists(root)
            ? null
            : Directory
                .EnumerateDirectories(root)
                .Select(directory =>
                    SemVer.TryParse(Path.GetFileName(directory), out var version)
                        ? new RustMcClient(version!, directory)
                        : null)
                .OfType<RustMcClient>()
                .Where(client => File.Exists(client.ExecutablePath))
                .MaxBy(client => client.Version);
    }

    /// <summary>
    /// 校验并解压客户端，装好后删掉别的版本。先解压到临时文件夹再改名，中途退出不会留下半份。
    /// </summary>
    public RustMcClient Install(string packagePath, SemVer version, string sha256)
    {
        var actual = Files.GetFileSha256(packagePath);
        if (!string.Equals(actual, sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"客户端压缩包的 SHA256 应为 {sha256}，实际为 {actual}");

        Directory.CreateDirectory(root);
        foreach (var leftover in Directory.EnumerateDirectories(root, $"{TemporaryPrefix}*"))
            _TryDelete(leftover);

        var temporary = Path.Combine(root, $"{TemporaryPrefix}{Guid.NewGuid():N}");
        var client = new RustMcClient(version, Path.Combine(root, version.ToString()));
        try
        {
            ZipFile.ExtractToDirectory(packagePath, temporary);
            if (!File.Exists(Path.Combine(temporary, ExecutableName)))
                throw new InvalidDataException($"客户端压缩包里没有 {ExecutableName}");
            if (Directory.Exists(client.Directory))
                _Retire(client.Directory);
            Directory.Move(temporary, client.Directory);
        }
        catch
        {
            _TryDelete(temporary);
            throw;
        }

        foreach (var other in Directory.EnumerateDirectories(root))
            if (other != client.Directory
                && SemVer.TryParse(Path.GetFileName(other), out _))
                try
                {
                    _Retire(other);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    LogWrapper.Info("RustMc", $"旧版客户端还在用，下次再删：{other}");
                }

        return client;
    }

    /// <summary>把客户端自带的光影预设补进游戏目录，已有的同名文件不动。</summary>
    public static void CopyPresets(RustMcClient client, string gameDirectory)
    {
        var source = Path.Combine(client.Directory, "run", "presets");
        if (!Directory.Exists(source))
            return;
        var target = Directory.CreateDirectory(Path.Combine(gameDirectory, "presets")).FullName;
        foreach (var file in Directory.EnumerateFiles(source, "*.json"))
        {
            var copy = Path.Combine(target, Path.GetFileName(file));
            if (!File.Exists(copy))
                File.Copy(file, copy);
        }
    }

    /// <summary>先改名再删：客户端正在运行时改名会失败，不会删掉它还要用的文件。</summary>
    private void _Retire(string directory)
    {
        var retired = Path.Combine(root, $"{TemporaryPrefix}{Guid.NewGuid():N}");
        Directory.Move(directory, retired);
        _TryDelete(retired);
    }

    private static void _TryDelete(string directory)
    {
        try
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogWrapper.Warn(ex, "RustMc", $"删除临时文件夹失败：{directory}");
        }
    }
}

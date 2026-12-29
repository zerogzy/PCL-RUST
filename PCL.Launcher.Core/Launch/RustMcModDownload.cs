using System.Net.Http;
using PCL.Core.App;
using PCL.Core.App.Localization;
using PCL.Core.IO.Net;
using PCL.Core.Minecraft.RustMc;
using PCL.Core.Minecraft.Verified;
using PCL.Core.Utils;
using PCL.Network;
using PCL.Network.Loaders;

namespace PCL;

/// <summary>从客户端同一个发行版里下载移植版模组的 dll：启动前配齐，或者按玩家的意思单独装。</summary>
public static class RustMcModDownload
{
    private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(20);

    public static Loading.LoaderBase CreateLoader(string identifier)
    {
        Work? work = null;
        return new Loading.LoaderCombo<string>(
            Lang.Text("Minecraft.Launch.Stage.GetRustMcMods"),
            [
                new Loading.LoaderTask<int, List<DownloadFile>>(
                    Lang.Text("Minecraft.Launch.Stage.GetRustMcMods"),
                    task =>
                    {
                        work = _FindWork(InstanceList.McMcInstanceSelected!);
                        task.output = work is null
                            ? []
                            :
                            _GetDownloads(work.Files, work.Outdated);
                    }) { ProgressWeight = 1d },
                new LoaderDownload(Lang.Text("Minecraft.Launch.Stage.GetRustMcMods"), [])
                    { ProgressWeight = 5d },
                new Loading.LoaderTask<int, int>(
                    Lang.Text("Minecraft.Launch.Stage.GetRustMcMods"),
                    _ => work?.Files.Apply(work.Plan, work.Outdated)) { ProgressWeight = 1d }
            ])
        {
            ProgressWeight = 3d,
            show = false,
            Identifier = identifier,
            DisplayNameFactory = () => Lang.Text("Minecraft.Launch.Stage.GetRustMcMods")
        };
    }

    /// <summary>
    /// 和装着的客户端同一个版本的发行版；还没下载过客户端时是最新的那个，第一次启动会装它。
    /// 装着的客户端太旧、不认 dll 时返回 null。会联网，不要在界面线程上调用。
    /// </summary>
    public static RustMcModRelease? GetRelease()
    {
        if (RustMcClientDownload.Store.GetInstalled() is { } client)
            return client.IsModern
                ? new RustMcModRelease(
                    client.Version,
                    _FetchReleaseFiles(client, client.ReadReleaseFiles()),
                    client.ModCacheDirectory)
                : null;

        using var timeout = new CancellationTokenSource(_Timeout);
        var release = GitHubRelease
            .GetLatestAsync(RustMcClientStore.Repository, timeout.Token)
            .GetAwaiter()
            .GetResult();
        return release is not null && SemVer.TryParse(release.Tag, out var version)
            ? new RustMcModRelease(
                version!,
                release.Assets,
                Path.Combine(LauncherPaths.Temp, "RustMcMods"))
            : throw new InvalidDataException("没有找到 rust-mc 的发行版");
    }

    /// <summary>下载这些模组的 dll 并装上，已经是这个版本的跳过。</summary>
    public static Loading.LoaderCombo<string> CreateInstallLoader(
        string name,
        RustMcModFiles files,
        RustMcModRelease release,
        IReadOnlyList<string> ids)
    {
        var outdated = files.FindOutdated(new RustMcModPlan(ids, []), release.Files);
        Directory.CreateDirectory(release.CacheDirectory);
        return new Loading.LoaderCombo<string>(
            name,
            [
                new LoaderDownload(name, _GetDownloads(files, outdated)) { ProgressWeight = 10d },
                new Loading.LoaderTask<int, int>(name, _ => files.Install(outdated))
                    { ProgressWeight = 1d }
            ]);
    }

    private static List<DownloadFile> _GetDownloads(
        RustMcModFiles files,
        IReadOnlyList<GitHubAsset> assets)
    {
        return
        [
            .. assets.Select(asset => new DownloadFile(
                [asset.Url],
                files.GetCachePath(asset),
                new FileChecker(actualSize: asset.Size, hash: asset.Sha256)))
        ];
    }

    private static Work? _FindWork(McInstance instance)
    {
        // 自己编的客户端只认自己编的 dll，由玩家自己放
        if (!string.IsNullOrEmpty(Config.Launch.RustMcClientPath)
            || RustMcClientDownload.Store.GetInstalled() is not { IsModern: true } client)
            return null;

        var files = new RustMcModFiles(instance.PathIndie, client.ModCacheDirectory);
        var plan = files.CreatePlan(VerifiedCatalogService.Current, LocalComp.GetSha512);
        var outdated = plan.Wanted.Count == 0
            ? []
            : files.FindOutdated(plan, _GetReleaseFiles(client, plan.Wanted));
        if (outdated.Count == 0 && plan.Orphans.Count == 0)
            return null;

        GameLaunch.McLaunchLog(
            $"移植版模组：装 {_Join(outdated.Select(asset => asset.Name))}；拿走 {_Join(plan.Orphans)}");
        Directory.CreateDirectory(client.ModCacheDirectory);
        return new Work(files, plan, outdated);
    }

    /// <summary>记下来的清单里都有就不联网；有缺的重新取一次，发行版的文件可能是后来补传的。</summary>
    private static IReadOnlyList<GitHubAsset> _GetReleaseFiles(
        RustMcClient client,
        IReadOnlyList<string> wanted)
    {
        var known = client.ReadReleaseFiles();
        return known is not null
            && wanted.All(id => RustMcModFiles.FindFile(known, id) is not null)
                ? known
                : _FetchReleaseFiles(client, known);
    }

    /// <summary>取客户端那个发行版的文件清单并记下来；取不到时用上次的。</summary>
    private static IReadOnlyList<GitHubAsset> _FetchReleaseFiles(
        RustMcClient client,
        IReadOnlyList<GitHubAsset>? known)
    {
        try
        {
            using var timeout = new CancellationTokenSource(_Timeout);
            if (GitHubRelease
                    .GetByTagAsync(RustMcClientStore.Repository, $"v{client.Version}", timeout.Token)
                    .GetAwaiter()
                    .GetResult() is { } release)
            {
                client.WriteReleaseFiles(release.Assets);
                return release.Assets;
            }

            GameLaunch.McLaunchLog($"没有找到 rust-mc {client.Version} 的发行版");
        }
        catch (Exception ex) when (ex
                                       is HttpRequestException
                                       or OperationCanceledException
                                       or IOException)
        {
            if (known is null)
                throw new Exception(
                    Lang.Text("Minecraft.Launch.RustMc.ModsUnavailable", client.Version),
                    ex);
            GameLaunch.McLaunchLog($"取 rust-mc {client.Version} 的文件清单失败，用上次的：{ex.Message}");
        }

        return known
            ?? throw new Exception(
                Lang.Text("Minecraft.Launch.RustMc.ModsUnavailable", client.Version));
    }

    private static string _Join(IEnumerable<string> names)
    {
        return string.Join("、", names) is { Length: > 0 } text ? text : "（没有）";
    }

    private sealed record Work(
        RustMcModFiles Files,
        RustMcModPlan Plan,
        IReadOnlyList<GitHubAsset> Outdated);
}

/// <summary>可以装模组的发行版。</summary>
/// <param name="Version">游戏版本。</param>
/// <param name="Files">发行版里的文件。</param>
/// <param name="CacheDirectory">下载好的 dll 放在哪里。</param>
public sealed record RustMcModRelease(
    SemVer Version,
    IReadOnlyList<GitHubAsset> Files,
    string CacheDirectory);

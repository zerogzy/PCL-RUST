using PCL.Core.App.Localization;
using PCL.Core.IO.Net;
using PCL.Core.Utils;
using PCL.Network;
using PCL.Network.Loaders;

namespace PCL;

/// <summary>从 GitHub 仓库的发行版更新。只有正式版，不分通道；没有公告。</summary>
/// <param name="fetchLatest">取最新的正式版，还没发过时返回 null。</param>
public sealed class UpdatesGitHubModel(Func<GitHubRelease?> fetchLatest) : IUpdateSource
{
    private const string PackageSuffix = "-windows-x64.exe";
    private static readonly TimeSpan _RequestTimeout = TimeSpan.FromSeconds(20);

    private Package? _latest;

    public UpdatesGitHubModel(string repository) : this(() => _Fetch(repository))
    {
    }

    public string SourceName { get; set; } = "GitHub";

    public bool IsAvailable()
    {
        return true;
    }

    public bool RefreshCache()
    {
        _latest = _FindPackage(fetchLatest());
        return _latest is not null;
    }

    public VersionDataModel GetLatestVersion(UpdateSourceChannel channel, UpdateArch arch)
    {
        var package = _GetLatest();
        return new VersionDataModel
        {
            VersionName = package.Version.ToString(),
            Sha256 = package.Asset.Sha256!,
            Source = SourceName,
            Changelog = package.Notes
        };
    }

    /// <summary>每次都重新取，玩家点「重新检查」才有用。</summary>
    public bool IsLatest(
        UpdateSourceChannel channel,
        UpdateArch arch,
        SemVer currentVersion,
        int currentVersionCode)
    {
        return !RefreshCache() || currentVersion >= _latest!.Version;
    }

    public VersionAnnouncementDataModel GetAnnouncementList()
    {
        return new VersionAnnouncementDataModel();
    }

    public List<Loading.LoaderBase> GetDownloadLoader(
        UpdateSourceChannel channel,
        UpdateArch arch,
        string output)
    {
        return
        [
            new LoaderDownload(
                Lang.Text("Update.Task.DownloadFile"),
                [
                    new DownloadFile(
                        [_GetLatest().Asset.Url],
                        output,
                        new FileChecker(hash: _GetLatest().Asset.Sha256))
                ])
            {
                DisplayNameFactory = () => Lang.Text("Update.Task.DownloadFile")
            }
        ];
    }

    private Package _GetLatest()
    {
        if (_latest is null)
            RefreshCache();
        return _latest ?? throw new Exception(Lang.Text("Update.Task.GetVersionInfoFailed"));
    }

    private static GitHubRelease? _Fetch(string repository)
    {
        using var timeout = new CancellationTokenSource(_RequestTimeout);
        return GitHubRelease.GetLatestAsync(repository, timeout.Token).GetAwaiter().GetResult();
    }

    /// <summary>没有 Windows 程序或没有校验值的发行版不能用来更新。</summary>
    private static Package? _FindPackage(GitHubRelease? release)
    {
        return release is not null
            && SemVer.TryParse(release.Tag, out var version)
            && release.Assets.FirstOrDefault(asset =>
                asset.Sha256 is not null
                && asset.Name.EndsWith(PackageSuffix, StringComparison.OrdinalIgnoreCase)) is { } found
                ? new Package(version!, release.Notes, found)
                : null;
    }

    private sealed record Package(SemVer Version, string Notes, GitHubAsset Asset);
}

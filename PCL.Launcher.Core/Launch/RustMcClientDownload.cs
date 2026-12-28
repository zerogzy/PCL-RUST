using System.Net.Http;
using PCL.Core.App;
using PCL.Core.App.Localization;
using PCL.Core.IO.Net;
using PCL.Core.Minecraft.RustMc;
using PCL.Core.Utils;
using PCL.Network;
using PCL.Network.Loaders;

namespace PCL;

/// <summary>启动前准备 rust-mc 客户端：没装过就下载官方发行版，有新版时问玩家要不要更新。</summary>
public static class RustMcClientDownload
{
    private static readonly TimeSpan _CheckTimeout = TimeSpan.FromSeconds(10);

    /// <summary>这次开着启动器期间，玩家说过先不更新的版本。</summary>
    private static SemVer? _declined;

    public static RustMcClientStore Store { get; } =
        new(Path.Combine(Paths.SharedLocalData, "rust-mc-client"));

    /// <summary>要启动的客户端：玩家自己选过就用那个，否则用下载好的；都没有时是 null。</summary>
    public static string? ExecutablePath =>
        Config.Launch.RustMcClientPath is { Length: > 0 } custom
            ? custom
            : Store.GetInstalled()?.ExecutablePath;

    /// <summary>客户端是不是从启动参数拿账号。玩家自己选的看不出版本，当作新的。</summary>
    public static bool TakesPlayerArguments =>
        !string.IsNullOrEmpty(Config.Launch.RustMcClientPath)
        || Store.GetInstalled() is { IsModern: true };

    public static Loading.LoaderBase CreateLoader(string identifier)
    {
        Package? package = null;
        return new Loading.LoaderCombo<string>(
            Lang.Text("Minecraft.Launch.Stage.GetRustMc"),
            [
                new Loading.LoaderTask<int, List<DownloadFile>>(
                    Lang.Text("Minecraft.Launch.Stage.GetRustMc"),
                    task =>
                    {
                        package = _FindUpdate();
                        task.output = package is null
                            ? []
                            : [new DownloadFile([package.Asset.Url], package.LocalPath)];
                    }) { ProgressWeight = 1d },
                new LoaderDownload(Lang.Text("Minecraft.Launch.Stage.GetRustMc"), [])
                    { ProgressWeight = 20d },
                new Loading.LoaderTask<int, int>(
                    Lang.Text("Minecraft.Launch.Stage.GetRustMc"),
                    _ => _Install(package)) { ProgressWeight = 3d }
            ])
        {
            ProgressWeight = 15d,
            show = false,
            Identifier = identifier,
            DisplayNameFactory = () => Lang.Text("Minecraft.Launch.Stage.GetRustMc")
        };
    }

    private static Package? _FindUpdate()
    {
        if (!string.IsNullOrEmpty(Config.Launch.RustMcClientPath))
            return null;

        var installed = Store.GetInstalled();
        GitHubRelease? release;
        try
        {
            using var timeout = new CancellationTokenSource(_CheckTimeout);
            release = GitHubRelease
                .GetLatestAsync(RustMcClientStore.Repository, timeout.Token)
                .GetAwaiter()
                .GetResult();
        }
        catch (Exception ex) when (ex
                                       is HttpRequestException
                                       or OperationCanceledException
                                       or IOException)
        {
            if (installed is null)
                throw new Exception(Lang.Text("Minecraft.Launch.RustMc.ReleaseUnavailable"), ex);
            GameLaunch.McLaunchLog($"检查 rust-mc 新版本失败，用已有的 {installed.Version}：{ex.Message}");
            return null;
        }

        if (release is null
            || !SemVer.TryParse(release.Tag, out var version)
            || RustMcClientStore.FindPackage(release) is not { } asset)
            return installed is null
                ? throw new Exception(Lang.Text("Minecraft.Launch.RustMc.ReleaseUnavailable"))
                : null;

        if (installed is not null
            && (installed.Version.CompareTo(version) >= 0 || !_ConfirmUpdate(installed, version!)))
            return null;

        GameLaunch.McLaunchLog($"开始下载 rust-mc {version}：{asset.Name}");
        return new Package(version!, asset, Path.Combine(LauncherPaths.Temp, "RustMc", asset.Name));
    }

    private static bool _ConfirmUpdate(RustMcClient installed, SemVer version)
    {
        if (version.Equals(_declined))
            return false;
        if (LaunchUi.ShowMessageBox(
                Lang.Text("Minecraft.Launch.RustMc.Update.Message", version, installed.Version),
                Lang.Text("Minecraft.Launch.RustMc.Update.Title"),
                Lang.Text("Minecraft.Launch.RustMc.Update.Confirm"),
                Lang.Text("Minecraft.Launch.RustMc.Update.Later")) == 1)
            return true;
        _declined = version;
        return false;
    }

    private static void _Install(Package? package)
    {
        if (package is null)
            return;
        try
        {
            var client = Store.Install(package.LocalPath, package.Version, package.Asset.Sha256!);
            GameLaunch.McLaunchLog($"rust-mc {client.Version} 已装好：{client.Directory}");
        }
        finally
        {
            File.Delete(package.LocalPath);
        }
    }

    private sealed record Package(SemVer Version, GitHubAsset Asset, string LocalPath);
}

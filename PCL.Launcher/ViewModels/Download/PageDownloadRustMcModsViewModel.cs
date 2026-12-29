using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PCL.Core.App;
using PCL.Core.App.Localization;
using PCL.Core.Minecraft.RustMc;
using PCL.Core.Minecraft.Verified;
using PCL.Core.UI.Dialogs;
using PCL.Core.UI.Hints;
using PCL.Core.ViewModel;

namespace PCL;

/// <summary>下载页「自带模组」的视图模型：列出和游戏同一个发行版里的模组，装进当前实例或移除。</summary>
public partial class PageDownloadRustMcModsViewModel : ViewModelBase
{
    [ObservableProperty] private string _hint = string.Empty;

    [ObservableProperty] private IReadOnlyList<RustMcModRow> _rows = [];

    [ObservableProperty] private bool _showRows;

    [ObservableProperty] private string _title = string.Empty;

    private string? _gameDirectory;
    private bool _isBusy;
    private RustMcModRelease? _release;
    private int _reloadCount;

    /// <summary>重新取发行版的文件清单，再看当前实例装了哪些。</summary>
    public async Task ReloadAsync()
    {
        var current = ++_reloadCount;
        _release = null;
        _gameDirectory = null;
        if (!string.IsNullOrEmpty(Config.Launch.RustMcClientPath))
        {
            _ShowHint("Download.RustMcMods.CustomClient");
            return;
        }

        if (InstanceList.McMcInstanceSelected is not { } instance
            || !RustMcGame.IsSupported(instance))
        {
            _ShowHint("Download.RustMcMods.NoInstance");
            return;
        }

        _ShowHint("Download.RustMcMods.Loading");
        try
        {
            var release = await Task.Run(RustMcModDownload.GetRelease);
            // 等的时候又刷新过，用后来那次的
            if (current != _reloadCount)
                return;
            if (release is null)
            {
                _ShowHint("Download.RustMcMods.OldClient");
                return;
            }

            _release = release;
            _gameDirectory = instance.PathIndie;
            Title = Lang.Text("Download.RustMcMods.Title", release.Version, instance.Name);
            _RefreshRows();
        }
        catch (Exception ex)
        {
            LauncherCommon.Log(ex, "取 rust-mc 自带模组的清单失败");
            if (current == _reloadCount)
                _ShowHint("Download.RustMcMods.LoadFailed");
        }
    }

    private void _ShowHint(string key)
    {
        Hint = Lang.Text(key);
        ShowRows = false;
    }

    private void _RefreshRows()
    {
        if (_release is null || _gameDirectory is null)
            return;
        var installed = _GetFiles(_release, _gameDirectory)
            .GetPresent()
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        Rows =
        [
            .. RustMcBundledMods
                .GetAvailable(_release.Files, VerifiedCatalogService.Current)
                .Select(id => new RustMcModRow(
                    id,
                    _GetName(id),
                    _GetInfo(id),
                    installed.Contains(id),
                    !_isBusy,
                    ToggleCommand))
        ];
        ShowRows = true;
    }

    [RelayCommand]
    private async Task ToggleAsync(RustMcModRow row)
    {
        if (_isBusy || _release is not { } release || _gameDirectory is not { } gameDirectory)
            return;
        try
        {
            if (row.IsInstalled)
                await _RemoveAsync(row.Id, _GetFiles(release, gameDirectory));
            else
                _Install(row.Id, release, gameDirectory);
        }
        catch (Exception ex)
        {
            LauncherCommon.Log(ex, $"处理 rust-mc 自带模组 {row.Id} 失败");
            HintService.Show(Hints.Error(Lang.Text("Download.RustMcMods.Failed", ex.Message)));
        }

        _RefreshRows();
    }

    private void _Install(string id, RustMcModRelease release, string gameDirectory)
    {
        var ids = RustMcBundledMods.WithRequirements(id);
        var names = _JoinNames(ids);
        var loader = RustMcModDownload.CreateInstallLoader(
            Lang.Text("Download.RustMcMods.Task", names),
            _GetFiles(release, gameDirectory),
            release,
            ids);
        loader.OnStateChangedUi += (sender, state, _) =>
        {
            if (state is LoadState.Waiting or LoadState.Loading)
                return;
            _isBusy = false;
            HintService.Show(
                state switch
                {
                    LoadState.Finished =>
                        Hints.Success(Lang.Text("Download.RustMcMods.Installed", names)),
                    LoadState.Aborted =>
                        Hints.Info(Lang.Text("Minecraft.Download.Error.InstallationCanceled")),
                    _ => Hints.Error(
                        Lang.Text(
                            "Download.RustMcMods.Failed",
                            sender.Error?.Message ?? string.Empty))
                });
            _RefreshRows();
        };
        _isBusy = true;
        try
        {
            loader.Start();
            Loading.LoaderTaskbarAdd(loader);
            LoadingUi.Current?.RefreshDownloadButton();
        }
        catch
        {
            _isBusy = false;
            throw;
        }
    }

    private static async Task _RemoveAsync(string id, RustMcModFiles files)
    {
        var ids = RustMcBundledMods.WithDependents(id, files.GetPresent());
        var names = _JoinNames(ids);
        var dialog = await DialogService.Instance.ShowAsync(
            new TextDialogRequest
            {
                Title = Lang.Text("Download.RustMcMods.Remove.Title"),
                Content = Lang.Text("Download.RustMcMods.Remove.Message", names),
                Buttons = DialogButtons.OkCancel,
                IsWarn = true
            });
        if (!dialog.IsConfirmed)
            return;
        files.Remove(ids);
        HintService.Show(Hints.Success(Lang.Text("Download.RustMcMods.Removed", names)));
    }

    private static RustMcModFiles _GetFiles(RustMcModRelease release, string gameDirectory)
    {
        return new RustMcModFiles(gameDirectory, release.CacheDirectory);
    }

    private static string _JoinNames(IEnumerable<string> ids)
    {
        return string.Join(Lang.Text("Download.RustMcMods.Separator"), ids.Select(_GetName));
    }

    /// <summary>比启动器新的模组还没有名字，直接用编号。</summary>
    private static string _GetName(string id)
    {
        return RustMcBundledMods.Described.Contains(id) ? Lang.Text($"RustMc.Mods.{id}.Name") : id;
    }

    private static string _GetInfo(string id)
    {
        if (!RustMcBundledMods.Described.Contains(id))
            return Lang.Text("Download.RustMcMods.NoInfo");
        var info = Lang.Text($"RustMc.Mods.{id}.Info");
        var required = RustMcBundledMods.WithRequirements(id).SkipLast(1).ToList();
        return required.Count == 0
            ? info
            : info + Lang.Text("Download.RustMcMods.Requires", _JoinNames(required));
    }
}

/// <summary>「自带模组」里的一行。</summary>
public sealed record RustMcModRow(
    string Id,
    string Name,
    string Info,
    bool IsInstalled,
    bool IsEnabled,
    IAsyncRelayCommand<RustMcModRow> Command)
{
    public string ActionText =>
        Lang.Text(IsInstalled ? "Download.RustMcMods.Remove" : "Common.Action.Install");
}

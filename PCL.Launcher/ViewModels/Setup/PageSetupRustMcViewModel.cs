using CommunityToolkit.Mvvm.ComponentModel;
using PCL.Core.App;
using PCL.Core.App.Localization;
using PCL.Core.UI;
using PCL.Core.ViewModel;

namespace PCL;

/// <summary>设置页面中 rust-mc「启动」页的视图模型。</summary>
public partial class PageSetupRustMcViewModel : ViewModelBase
{
    [ObservableProperty] private string _clientPath = Config.Launch.RustMcClientPath;

    [ObservableProperty] private bool _clientMissing;

    [ObservableProperty] private string _gameArgsText = Config.Launch.GameArgs;

    [ObservableProperty] private int _priorityIndex =
        PageSetupLaunchViewModel.PriorityToIndex((int)Config.Launch.ProcessPriority);

    [ObservableProperty] private int _visibilityIndex = (int)Config.Launch.LauncherVisibility;

    public void Reload()
    {
        ClientPath = Config.Launch.RustMcClientPath;
        ClientMissing = ClientPath.Length > 0 && !File.Exists(ClientPath);
        GameArgsText = Config.Launch.GameArgs;
        PriorityIndex =
            PageSetupLaunchViewModel.PriorityToIndex((int)Config.Launch.ProcessPriority);
        VisibilityIndex = (int)Config.Launch.LauncherVisibility;
    }

    public async Task SelectClientAsync()
    {
        var directory = Path.GetDirectoryName(ClientPath);
        var path = await SystemDialogs.SelectFileAsync(
            Lang.Text("Setup.RustMc.Client.Filter"),
            Lang.Text("Setup.RustMc.Client.SelectTitle"),
            Directory.Exists(directory) ? directory : null);
        if (!string.IsNullOrEmpty(path))
            ClientPath = path;
    }

    partial void OnClientPathChanged(string value)
    {
        var path = value.Trim().Trim('"');
        Config.Launch.RustMcClientPath = path;
        ClientMissing = path.Length > 0 && !File.Exists(path);
    }

    partial void OnGameArgsTextChanged(string value)
    {
        Config.Launch.GameArgs = value;
    }

    partial void OnPriorityIndexChanged(int value)
    {
        if (value >= 0)
            Config.Launch.ProcessPriority =
                (GameProcessPriority)PageSetupLaunchViewModel.IndexToPriority(value);
    }

    partial void OnVisibilityIndexChanged(int value)
    {
        if (value >= 0)
            Config.Launch.LauncherVisibility = (LauncherVisibility)value;
    }
}

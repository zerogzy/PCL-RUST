using Avalonia.Threading;
using PCL.Core.App;
using PCL.Navigation;
using PCL.UI.Controls;

namespace PCL.Views.Pages.Setup;

/// <summary>
/// 更新设置页：自动更新行为与检查更新入口。 检查更新、安装进度与更新日志由
/// <see cref="PageSetupUpdateViewModel" /> 负责。
/// </summary>
public partial class PageSetupUpdate : MyPageRight
{
    private bool _loaded;

    public PageSetupUpdate()
    {
        InitializeComponent();
        PanScroll = PanBack;
        DataContext = ViewModel;

        BtnCheckAgain.Click += async (_, _) => await ViewModel.CheckUpdateAsync();
        BtnChangelog.Click += (_, _) => PageSetupUpdateViewModel.OpenReleasesPage();
        BtnChangelogDetail.Click += async (_, _) => await ViewModel.ShowChangelogAsync();
        BtnUpdate.Click += async (_, _) => await ViewModel.StartUpdateAsync();
        ComboSystemUpdateMode.IsEnabled = UpdateManager.SupportsInAppUpdate;
        Loaded += async (_, _) =>
        {
            if (_loaded) return;
            _loaded = true;
            Reload();
            await ViewModel.CheckUpdateAsync();
        };
    }

    public PageSetupUpdateViewModel ViewModel { get; } = new();

    public void SetUpdateButton(string textKey, bool enabled, params object?[] args)
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() => SetUpdateButton(textKey, enabled, args));
            return;
        }

        ViewModel.SetExternalUpdateButtonText(textKey, args);
        ViewModel.UpdateButtonEnabled = enabled;
    }

    public override void OnNavigatedTo(PageParameter? parameter)
    {
        PanBack.ScrollToHome();
        if (!_loaded) return;
        Reload();
        _ = ViewModel.SyncUpdateButtonStateAsync();
    }

    public override void OnNavigatedFrom()
    {
    }

    private void Reload()
    {
        ViewModel.Reload();
        ComboSystemUpdateMode.SelectedIndex = Math.Clamp((int)Config.Update.UpdateMode, 0, 3);
    }
}
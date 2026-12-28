using PCL.Core.App;
using PCL.Core.App.Localization;
using PCL.Core.UI.Hints;
using PCL.Navigation;
using PCL.UI.Controls;

namespace PCL.Views.Pages.Setup;

/// <summary>rust-mc 的启动设置。Java 版关闭时顶替 <see cref="PageSetupLaunch" />。</summary>
public partial class PageSetupRustMc : MyPageRight, ISetupResetPage
{
    public PageSetupRustMc()
    {
        InitializeComponent();
        PanScroll = PanBack;
        DataContext = ViewModel;
        BtnSelectClient.Click += async (_, _) => await ViewModel.SelectClientAsync();
    }

    public PageSetupRustMcViewModel ViewModel { get; } = new();

    public void Reset()
    {
        Config.Launch.Reset();
        ViewModel.Reload();
        HintService.Show(Hints.Success(Lang.Text("Setup.Launch.Initialized"), false));
    }

    public override void OnNavigatedTo(PageParameter? parameter)
    {
        PanBack.ScrollToHome();
        ViewModel.Reload();
    }

    public override void OnNavigatedFrom()
    {
    }
}

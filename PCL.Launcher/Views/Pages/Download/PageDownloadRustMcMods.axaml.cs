using PCL.Navigation;
using PCL.UI.Controls;

namespace PCL.Views.Pages.Download;

/// <summary>rust-mc 自带模组页。</summary>
public partial class PageDownloadRustMcMods : MyPageRight, IPageView, IRefreshable
{
    public PageDownloadRustMcMods()
    {
        InitializeComponent();
        DataContext = ViewModel;
        PanScroll = PanBack;
        AttachedToVisualTree += (_, _) =>
        {
            LauncherState.InstanceSelectionChanged -= OnInstanceChanged;
            LauncherState.InstanceSelectionChanged += OnInstanceChanged;
        };
        DetachedFromVisualTree += (_, _) =>
            LauncherState.InstanceSelectionChanged -= OnInstanceChanged;
    }

    public PageDownloadRustMcModsViewModel ViewModel { get; } = new();

    public void Refresh()
    {
        _ = ViewModel.ReloadAsync();
    }

    public override void OnNavigatedTo(PageParameter? parameter)
    {
        // 换过实例、更新过游戏都要重新看
        _ = ViewModel.ReloadAsync();
    }

    public override void OnNavigatedFrom()
    {
    }

    /// <summary>开着这一页时装好了游戏。</summary>
    private void OnInstanceChanged(McInstance? instance)
    {
        LauncherCommon.RunInUi(Refresh);
    }
}

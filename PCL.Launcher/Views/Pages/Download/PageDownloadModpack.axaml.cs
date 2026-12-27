using PCL.Navigation;
using PCL.UI.Controls;

namespace PCL.Views.Pages.Download;

/// <summary>整合包页：只说明暂不支持，不提供安装和导入。</summary>
public partial class PageDownloadModpack : MyPageRight, IPageView
{
    public PageDownloadModpack()
    {
        InitializeComponent();
    }

    public override void OnNavigatedTo(PageParameter? parameter)
    {
    }

    public override void OnNavigatedFrom()
    {
    }
}

using CommunityToolkit.Mvvm.Input;
using PCL.Core.App.Localization;
using PCL.Core.Minecraft.RustMc;
using PCL.Core.UI.Hints;
using PCL.Core.ViewModel;
using PCL.Navigation;
using PCL.UI.Controls;
using PCL.Views.Pages.Instance;

namespace PCL;

/// <summary>存档左侧栏页的视图模型。</summary>
public partial class PageInstanceSavesLeftViewModel : ViewModelBase
{
    private static readonly PageDescriptor VersionSavesPage =
        PageCatalog.RequirePage(PageIds.VersionSaves);

    public static PageInstanceSavesLeftViewModel? Current { get; private set; }

    public static string CurrentSave { get; set; } = string.Empty;

    public static bool ShowDatapackTab { get; set; } = true;

    /// <summary>信息页没注册时，数据包页是唯一的子页，始终显示。</summary>
    public static bool IsDatapackTabVisible => ShowDatapackTab || !IsInfoTabVisible;

    public static bool IsInfoTabVisible => JavaEdition.IsEnabled;

    public static SubPageId DefaultSubPage =>
        VersionSavesPage.DefaultSubPage ?? SubPageIds.VersionSavesInfo;

    public IReadOnlyList<PageInstanceSavesLeftItem> Items { get; } =
    [
        .. VersionSavesPage.SubPages.Select(descriptor => new PageInstanceSavesLeftItem(
            descriptor.Id,
            descriptor.TitleKey,
            descriptor.IconKey ?? string.Empty))
    ];

    public void Attach()
    {
        Current = this;
    }

    public static void UpdateNavigationParameter(PageParameter? parameter)
    {
        if (parameter is string path && !string.IsNullOrEmpty(path))
            CurrentSave = path;
    }

    public static SubPageId ResolveCurrentSubPage()
    {
        return PageRouter.Current.Page == PageIds.VersionSaves
            ? PageRouter.Current.SubPage ?? DefaultSubPage
            : DefaultSubPage;
    }

    [RelayCommand]
    public static void Refresh()
    {
        RefreshPage(ResolveCurrentSubPage());
    }

    public static void RefreshPage(SubPageId subPage)
    {
        if (PageRouter.Current.Page != PageIds.VersionSaves
            || PageRouter.Current.SubPage != subPage)
            Navigate(subPage);
        else if (PageRouter.CurrentPage is IRefreshable refreshable)
            refreshable.Refresh();
        HintService.Show(
            Hints.Info(Lang.Text("Instance.Saves.Left.Refreshing"), false));
    }

    [RelayCommand]
    public static void OpenFolder()
    {
        InstancePageHelper.OpenFolder(CurrentSave);
    }

    public static void Navigate(SubPageId subPage)
    {
        PageRouter.Navigate(new PageRoute(PageIds.VersionSaves, subPage, CurrentSave));
    }

    /// <summary>数据包子页被隐藏时退回存档信息页。</summary>
    public static void ApplyDatapackVisibility()
    {
        if (IsDatapackTabVisible
            || PageRouter.Current.Page != PageIds.VersionSaves
            || PageRouter.Current.SubPage != SubPageIds.VersionSavesDatapack)
            return;

        PageRouter.Navigate(
            new PageRoute(
                PageIds.VersionSaves,
                SubPageIds.VersionSavesInfo,
                CurrentSave));
    }
}

/// <summary>存档左栏中的一条导航项。</summary>
public sealed record PageInstanceSavesLeftItem(
    SubPageId SubPage,
    string TitleKey,
    string SvgIcon);
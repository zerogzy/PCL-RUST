using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Navigation;
using PCL.Navigation.Catalog;

namespace PCL.Test.Navigation;

[TestClass]
public sealed class DownloadPageModuleTest
{
    private static readonly PageDescriptor _Page = new DownloadPageModule().Pages.Single();

    [TestMethod]
    public void OnlyRustMcPagesAreRegistered()
    {
        // forceShow 是用户按快捷键显示隐藏功能时的状态，Java 版的页面这时也不能出现
        Assert.AreSequenceEqual(
            [
                SubPageIds.DownloadMod,
                SubPageIds.DownloadRustMcMods,
                SubPageIds.DownloadPack,
                SubPageIds.DownloadDataPack,
                SubPageIds.DownloadResourcePack,
                SubPageIds.DownloadShader,
                SubPageIds.DownloadCompFavorites
            ],
            [.. _Page.VisibleSubPages(true).Select(page => page.Id)]);
    }

    [TestMethod]
    public void UnregisteredPagesFallBackToMods()
    {
        Assert.AreEqual(SubPageIds.DownloadMod, _Page.NormalizeSubPage(null));
        Assert.AreEqual(
            SubPageIds.DownloadMod,
            _Page.NormalizeSubPage(SubPageIds.DownloadInstall, true));
        Assert.AreEqual(
            SubPageIds.DownloadMod,
            _Page.NormalizeSubPage(SubPageIds.DownloadForge, true));
    }
}

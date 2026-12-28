using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Navigation;
using PCL.Navigation.Catalog;

namespace PCL.Test.Navigation;

[TestClass]
public sealed class RustMcPageModulesTest
{
    [TestMethod]
    public void InstancePagesForJavaEditionAreNotRegistered()
    {
        var page = new InstancePageModule().Pages.Single(item => item.Id == PageIds.InstanceSetup);

        Assert.AreSequenceEqual(
            [
                SubPageIds.VersionOverall,
                SubPageIds.VersionWorld,
                SubPageIds.VersionScreenshot,
                SubPageIds.VersionMod,
                SubPageIds.VersionResourcePack,
                SubPageIds.VersionShader
            ],
            [.. page.VisibleSubPages(true).Select(item => item.Id)]);
    }

    [TestMethod]
    public void SavePageOpensDatapacksBecauseWorldsHaveNoLevelDat()
    {
        var page = new InstancePageModule().Pages.Single(item => item.Id == PageIds.VersionSaves);

        Assert.AreEqual(SubPageIds.VersionSavesDatapack, page.DefaultSubPage);
        Assert.AreSequenceEqual(
            [SubPageIds.VersionSavesDatapack],
            [.. page.VisibleSubPages(true).Select(item => item.Id)]);
        Assert.AreEqual(
            SubPageIds.VersionSavesDatapack,
            page.NormalizeSubPage(SubPageIds.VersionSavesInfo));
    }

    [TestMethod]
    public void LobbyIsNotRegisteredAndToolsOpenTheToolbox()
    {
        var page = new ToolsPageModule().Pages.Single();

        Assert.AreEqual(SubPageIds.ToolsTest, page.DefaultSubPage);
        Assert.AreSequenceEqual(
            [SubPageIds.ToolsTest],
            [.. page.VisibleSubPages(true).Select(item => item.Id)]);
        Assert.AreEqual(SubPageIds.ToolsTest, page.NormalizeSubPage(SubPageIds.ToolsGameLink, true));
    }

    [TestMethod]
    public void JavaAndLobbySettingsAreNotRegistered()
    {
        var page = new SetupPageModule().Pages.Single();
        var ids = page.VisibleSubPages(true).Select(item => item.Id).ToArray();

        Assert.DoesNotContain(SubPageIds.SetupJava, ids);
        Assert.DoesNotContain(SubPageIds.SetupGameLink, ids);
        Assert.Contains(SubPageIds.SetupUpdate, ids);
        Assert.Contains(SubPageIds.SetupFeedback, ids);
        Assert.Contains(SubPageIds.SetupLaunch, ids);
    }
}

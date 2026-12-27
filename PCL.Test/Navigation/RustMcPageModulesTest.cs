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
    public void JavaSettingsAndPclUpdatesAreNotRegistered()
    {
        var page = new SetupPageModule().Pages.Single();
        var ids = page.VisibleSubPages(true).Select(item => item.Id).ToArray();

        Assert.DoesNotContain(SubPageIds.SetupJava, ids);
        Assert.DoesNotContain(SubPageIds.SetupUpdate, ids);
        Assert.DoesNotContain(SubPageIds.SetupFeedback, ids);
        Assert.Contains(SubPageIds.SetupLaunch, ids);
    }
}

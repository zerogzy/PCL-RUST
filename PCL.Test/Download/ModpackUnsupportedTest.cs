using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PCL.Test.Download;

[TestClass]
public class ModpackUnsupportedTest
{
    [TestMethod]
    public void Install_IsCancelledBeforeReadingTheFile()
    {
        var missing = Path.Combine(Path.GetTempPath(), "rmc-test-missing.mrpack");

        Assert.ThrowsExactly<CancelledException>(() => Modpack.ModpackInstall(missing));
    }
}

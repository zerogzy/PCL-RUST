using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace PCL.Test.Launch;

[TestClass]
public sealed class RustMcGameTest
{
    [TestMethod]
    public void VanillaInstanceOfTheCatalogVersionIsSupported()
    {
        Assert.IsTrue(RustMcGame.IsSupported(new McInstanceInfo { VanillaName = "26.3" }, "26.3"));
        Assert.IsFalse(RustMcGame.IsSupported(new McInstanceInfo { VanillaName = "26.2" }, "26.3"));
        Assert.IsFalse(RustMcGame.IsSupported(new McInstanceInfo(), "26.3"));
    }

    [TestMethod]
    public void InstanceWithAnyLoaderIsNotSupported()
    {
        McInstanceInfo[] modded =
        [
            new() { HasForge = true },
            new() { HasNeoForge = true },
            new() { HasCleanroom = true },
            new() { HasFabric = true },
            new() { HasLegacyFabric = true },
            new() { HasQuilt = true },
            new() { HasLiteLoader = true },
            new() { HasOptiFine = true },
            new() { HasLabyMod = true }
        ];
        foreach (var info in modded)
        {
            info.VanillaName = "26.3";
            Assert.IsFalse(RustMcGame.IsSupported(info, "26.3"));
        }
    }

    [TestMethod]
    public void GameDirectoryIsInsideTheInstanceButSeparateFromJavaFiles()
    {
        var root = Path.Combine(Path.GetTempPath(), "rmc-test-instance") + Path.DirectorySeparatorChar;

        Assert.AreEqual(
            Path.Combine(root, "rust-mc") + Path.DirectorySeparatorChar,
            new McInstance(root).PathIndie);
    }

    /// <summary>实例的 json 没了、只剩游戏目录时，重装不能把存档一起清掉。</summary>
    [TestMethod]
    public void CleaningAnIncompleteInstanceKeepsTheGameDirectory()
    {
        var root = Path.Combine(Path.GetTempPath(), $"rmc-test-{Guid.NewGuid():N}");
        var save = Path.Combine(RustMcGame.GetGameDirectory(root), "saves", "世界", "level.dat");
        Directory.CreateDirectory(Path.GetDirectoryName(save)!);
        File.WriteAllText(save, "x");
        try
        {
            McInstallRecovery.TryClearIncompleteInstanceFolder(root, "rust-mc");

            Assert.IsTrue(File.Exists(save));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }
}

using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Core.Minecraft.Verified;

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

    [TestMethod]
    public void JavaIsNeededOnlyForVerifiedBridgeMods()
    {
        var catalog = VerifiedCatalogService.Current;
        var native = catalog.Items.First(item => item.Support == VerifiedSupport.Native);
        var bridge = catalog.Items.First(item => item.Support == VerifiedSupport.Bridge);
        var root = Directory.CreateTempSubdirectory("rmc-test-java-").FullName;
        try
        {
            Assert.IsFalse(NeedsJava());

            var mods = Directory.CreateDirectory(Path.Combine(root, "mods")).FullName;
            File.WriteAllText(Path.Combine(mods, "native.jar"), native.Sha512);
            File.WriteAllText(Path.Combine(mods, "unknown.jar"), "x");
            File.WriteAllText(Path.Combine(mods, "off.jar.disabled"), bridge.Sha512);
            Assert.IsFalse(NeedsJava());

            File.WriteAllText(Path.Combine(mods, "bridge.jar"), bridge.Sha512);
            Assert.IsTrue(NeedsJava());
        }
        finally
        {
            Directory.Delete(root, true);
        }

        return;

        // 文件里直接写哈希，不用真的模组
        bool NeedsJava() => RustMcGame.NeedsJava(root, catalog, File.ReadAllText);
    }

    [TestMethod]
    public void OnlyPortsWithInstalledJarsAreEnabled()
    {
        var catalog = VerifiedCatalogService.Current;
        var root = Directory.CreateTempSubdirectory("rmc-test-mods-").FullName;
        try
        {
            Assert.AreSequenceEqual(["incontrol"], GetPortedMods());

            var mods = Directory.CreateDirectory(Path.Combine(root, "mods")).FullName;
            foreach (var (file, project) in new[]
                     {
                         ("a.jar", "EsAfCjCV"),
                         ("furniture.jar", "dtWC90iB"),
                         ("off.jar.disabled", "LlRoNRWC")
                     })
                File.WriteAllText(
                    Path.Combine(mods, file),
                    catalog.Items.Single(item => item.ModrinthProject == project).Sha512);

            // 家具的移植版不全，整个 jar 走兼容桥，不能启用移植版
            Assert.AreSequenceEqual(["incontrol", "appleskin"], GetPortedMods());
        }
        finally
        {
            Directory.Delete(root, true);
        }

        return;

        string[] GetPortedMods() => [.. RustMcGame.GetPortedMods(root, catalog, File.ReadAllText)];
    }

    [TestMethod]
    public void JavaChosenByThePlayerIsRecognized()
    {
        var root = Directory.CreateTempSubdirectory("rmc-test-java-").FullName;
        try
        {
            Assert.IsFalse(RustMcGame.HasOwnJava(root));

            Directory.CreateDirectory(Path.Combine(root, "jre"));
            Assert.IsTrue(RustMcGame.HasOwnJava(root));

            Directory.Delete(Path.Combine(root, "jre"));
            File.WriteAllText(Path.Combine(root, "java-home.txt"), "D:\\java");
            Assert.IsTrue(RustMcGame.HasOwnJava(root));
        }
        finally
        {
            Directory.Delete(root, true);
        }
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

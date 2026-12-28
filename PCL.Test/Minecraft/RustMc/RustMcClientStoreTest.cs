using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Core.IO;
using PCL.Core.IO.Net;
using PCL.Core.Minecraft.RustMc;
using PCL.Core.Utils;

namespace PCL.Test.Minecraft.RustMc;

[TestClass]
public sealed class RustMcClientStoreTest
{
    private string _root = "";

    private string StoreRoot => Path.Combine(_root, "store");

    [TestInitialize]
    public void Create()
    {
        _root = Directory.CreateTempSubdirectory("rmc-test-client-").FullName;
    }

    [TestCleanup]
    public void Delete()
    {
        Directory.Delete(_root, true);
    }

    [TestMethod]
    public void PicksTheWindowsPackageThatHasAChecksum()
    {
        var package = new GitHubAsset("rust-mc-0.1.1-windows-x64.zip", "https://x/w", 1, "aa");
        var linux = package with { Name = "rust-mc-0.1.1-linux-x64.tar.gz" };

        Assert.AreEqual(package, RustMcClientStore.FindPackage(new("v0.1.1", "", [linux, package])));
        Assert.IsNull(RustMcClientStore.FindPackage(new("v0.1.1", "", [linux])));
        Assert.IsNull(
            RustMcClientStore.FindPackage(new("v0.1.1", "", [package with { Sha256 = null }])));
    }

    [TestMethod]
    public void InstallingReplacesOlderVersions()
    {
        var store = new RustMcClientStore(StoreRoot);
        Assert.IsNull(store.GetInstalled());

        _Install(store, "0.9.0");
        var client = _Install(store, "0.10.0");

        Assert.AreEqual(client, store.GetInstalled());
        Assert.AreEqual("0.10.0", File.ReadAllText(client.ExecutablePath));
        Assert.AreSequenceEqual(
            ["0.10.0"],
            [.. Directory.EnumerateDirectories(StoreRoot).Select(Path.GetFileName)]);
    }

    [TestMethod]
    public void InstallingTheSameVersionAgainRepairsIt()
    {
        var store = new RustMcClientStore(StoreRoot);
        var client = _Install(store, "0.1.1");
        File.WriteAllText(client.ExecutablePath, "坏了");

        _Install(store, "0.1.1");

        Assert.AreEqual("0.1.1", File.ReadAllText(client.ExecutablePath));
    }

    [TestMethod]
    public void BadPackagesLeaveTheInstalledClientAlone()
    {
        var store = new RustMcClientStore(StoreRoot);
        var client = _Install(store, "0.1.0");

        var package = _Pack("0.2.0", RustMcClientStore.ExecutableName);
        Assert.ThrowsExactly<InvalidDataException>(
            () => store.Install(package, SemVer.Parse("0.2.0"), new string('0', 64)));

        package = _Pack("0.2.0", "readme.txt");
        Assert.ThrowsExactly<InvalidDataException>(
            () => store.Install(package, SemVer.Parse("0.2.0"), Files.GetFileSha256(package)));

        Assert.AreEqual(client, store.GetInstalled());
        Assert.HasCount(1, Directory.GetDirectories(StoreRoot));
    }

    [TestMethod]
    public void AVersionStillInUseIsKept()
    {
        if (!OperatingSystem.IsWindows())
            Assert.Inconclusive("只有 Windows 不让改名正在使用的文件夹");
        var store = new RustMcClientStore(StoreRoot);
        var old = _Install(store, "0.1.0");

        using (File.OpenRead(old.ExecutablePath))
        {
            var client = _Install(store, "0.2.0");
            Assert.AreEqual(client, store.GetInstalled());
            Assert.IsTrue(File.Exists(Path.Combine(old.Directory, "shaders", "a.wgsl")));
        }
    }

    [TestMethod]
    public void HalfInstalledFoldersAreIgnored()
    {
        Directory.CreateDirectory(Path.Combine(StoreRoot, "0.3.0"));
        Directory.CreateDirectory(Path.Combine(StoreRoot, ".tmp-x"));

        Assert.IsNull(new RustMcClientStore(StoreRoot).GetInstalled());
    }

    [TestMethod]
    public void PresetsAreAddedWithoutOverwritingTheUsersOwn()
    {
        var client = _Install(new RustMcClientStore(StoreRoot), "0.1.1");
        var game = Path.Combine(_root, "game");
        var presets = Directory.CreateDirectory(Path.Combine(game, "presets")).FullName;
        File.WriteAllText(Path.Combine(presets, "A.json"), "玩家改过");

        RustMcClientStore.CopyPresets(client, game);

        Assert.AreEqual("玩家改过", File.ReadAllText(Path.Combine(presets, "A.json")));
        Assert.AreEqual("0.1.1", File.ReadAllText(Path.Combine(presets, "B.json")));
    }

    private RustMcClient _Install(RustMcClientStore store, string version)
    {
        var package = _Pack(version, RustMcClientStore.ExecutableName);
        return store.Install(package, SemVer.Parse(version), Files.GetFileSha256(package));
    }

    private string _Pack(string version, string executable)
    {
        var path = Path.Combine(_root, $"{Guid.NewGuid():N}.zip");
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var name in new[]
                     { executable, "shaders/a.wgsl", "run/presets/A.json", "run/presets/B.json" })
        {
            using var writer = new StreamWriter(zip.CreateEntry(name).Open());
            writer.Write(version);
        }

        return path;
    }
}

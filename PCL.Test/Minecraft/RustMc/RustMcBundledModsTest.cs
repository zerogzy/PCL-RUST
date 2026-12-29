using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Core.IO.Net;
using PCL.Core.Minecraft.RustMc;
using PCL.Core.Minecraft.Verified;

namespace PCL.Test.Minecraft.RustMc;

[TestClass]
public sealed class RustMcBundledModsTest
{
    private string _root = "";

    private string Mods => Path.Combine(_root, "game", "mods");

    private RustMcModFiles Files =>
        new(Path.Combine(_root, "game"), Path.Combine(_root, "cache"));

    [TestInitialize]
    public void Create()
    {
        _root = Directory.CreateTempSubdirectory("rmc-test-bundled-").FullName;
        Directory.CreateDirectory(Path.Combine(_root, "cache"));
    }

    [TestCleanup]
    public void Delete()
    {
        Directory.Delete(_root, true);
    }

    [TestMethod]
    public void ListsModsThatCanBeInstalledOnTheirOwn()
    {
        var release = new[]
        {
            _Asset("zzz_new"),
            _Asset("farmersdelight"),
            // 装 jar 时自动配
            _Asset("appleskin"),
            // 只有测试视图会用
            _Asset("physics_structures"),
            // 前置 trees 不在发行版里
            _Asset("real_earth"),
            _Asset("jei"),
            _Asset("curios") with { Sha256 = null },
            _Asset("jei") with { Name = "rust-mc-0.1.2-windows-x64.zip" },
            _Asset("jei") with { Name = "...dll" }
        };

        Assert.AreSequenceEqual(
            ["jei", "farmersdelight", "zzz_new"],
            RustMcBundledMods.GetAvailable(release, VerifiedCatalogService.Current));
    }

    [TestMethod]
    [DataRow("corn_delight", "farmersdelight")]
    [DataRow("kaleidoscope_grilling", "kaleidoscope_cookery")]
    [DataRow("real_earth", "trees")]
    [DataRow("warbornrenewed", "curios")]
    public void RequiredModsComeFirstAndDependentsLeaveFirst(string id, string required)
    {
        Assert.AreSequenceEqual([required, id], RustMcBundledMods.WithRequirements(id));
        Assert.AreSequenceEqual([required], RustMcBundledMods.WithRequirements(required));
        Assert.AreSequenceEqual(
            [id, required],
            RustMcBundledMods.WithDependents(required, ["jei", required, id]));
        Assert.AreSequenceEqual([id], RustMcBundledMods.WithDependents(id, [required, id]));
        Assert.AreSequenceEqual([required], RustMcBundledMods.WithDependents(required, [required]));
    }

    [TestMethod]
    [DataRow("zh-CN")]
    [DataRow("en-US")]
    public void EveryDescribedModHasTexts(string language)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null
               && !Directory.Exists(Path.Combine(directory.FullName, "PCL.Localization")))
            directory = directory.Parent;
        Assert.IsNotNull(directory);
        var keys = XDocument
            .Load(
                Path.Combine(
                    directory.FullName,
                    "PCL.Localization",
                    "Languages",
                    $"{language}.axaml"))
            .Root!
            .Elements()
            .Select(element => element
                .Attribute(XName.Get("Key", "http://schemas.microsoft.com/winfx/2006/xaml"))
                ?.Value)
            .OfType<string>()
            .Where(key => key.StartsWith("RustMc.Mods.", StringComparison.Ordinal));

        Assert.AreSequenceEqual(
            RustMcBundledMods
                .Described
                .SelectMany(id => new[] { $"RustMc.Mods.{id}.Info", $"RustMc.Mods.{id}.Name" })
                .Order(StringComparer.Ordinal),
            keys.Order(StringComparer.Ordinal));
    }

    [TestMethod]
    public void InstalledModsStayUntilThePlayerRemovesThem()
    {
        Assert.IsEmpty(Files.GetPresent());
        var release = new[] { _Asset("farmersdelight"), _Asset("corn_delight") };

        Files.Install(release);

        Assert.AreSequenceEqual(
            ["corn_delight", "farmersdelight"],
            Files.GetPresent().Order(StringComparer.Ordinal));
        // 启动前配 dll 时不会当成跟着 jar 来的拿走
        var plan = Files.CreatePlan(VerifiedCatalogService.Current, _ => "");
        Assert.IsEmpty(plan.Orphans);
        Assert.IsEmpty(Files.FindOutdated(plan, release));

        Files.Remove(["corn_delight", "farmersdelight"]);
        Assert.IsEmpty(Directory.GetFiles(Mods));
    }

    [TestMethod]
    public void DamagedDownloadIsNotInstalled()
    {
        var asset = _Asset("jei");
        File.WriteAllText(Files.GetCachePath(asset), "jex");

        Assert.ThrowsExactly<InvalidDataException>(() => Files.Install([asset]));
        Assert.IsEmpty(Files.GetPresent());
    }

    /// <summary>内容就是编号的 dll，已经下载好。</summary>
    private GitHubAsset _Asset(string id)
    {
        var content = Encoding.UTF8.GetBytes(id);
        var asset = new GitHubAsset(
            $"{id}.dll",
            $"https://example.test/{id}.dll",
            content.Length,
            Convert.ToHexStringLower(SHA256.HashData(content)));
        File.WriteAllBytes(Files.GetCachePath(asset), content);
        return asset;
    }
}

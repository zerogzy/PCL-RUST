using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Core.IO.Net;
using PCL.Core.Minecraft.RustMc;
using PCL.Core.Minecraft.Verified;
using PCL.Core.Utils;

namespace PCL.Test.Minecraft.RustMc;

[TestClass]
public sealed class RustMcModFilesTest
{
    private string _root = "";

    private string Game => Path.Combine(_root, "game");

    private string Mods => Path.Combine(Game, "mods");

    private RustMcModFiles Files => new(Game, Path.Combine(_root, "cache"));

    [TestInitialize]
    public void Create()
    {
        _root = Directory.CreateTempSubdirectory("rmc-test-mods-").FullName;
        Directory.CreateDirectory(Mods);
        Directory.CreateDirectory(Path.Combine(_root, "cache"));
    }

    [TestCleanup]
    public void Delete()
    {
        Directory.Delete(_root, true);
    }

    [TestMethod]
    public void PortedJarGetsItsDllAndLosesItWithTheJar()
    {
        _PutJar("appleskin");
        _Sync(_Release("1", "appleskin", "trees"));

        Assert.AreSequenceEqual(["appleskin.dll", "appleskin.jar"], _Listing());
        Assert.AreEqual("appleskin 1", _Read("appleskin"));

        File.Move(Path.Combine(Mods, "appleskin.jar"), Path.Combine(Mods, "appleskin.jar.disabled"));
        _Sync(_Release("1", "appleskin", "trees"));

        Assert.AreSequenceEqual(["appleskin.jar.disabled"], _Listing());
        Assert.IsFalse(File.Exists(Path.Combine(Game, RustMcModFiles.ManifestName)));
    }

    [TestMethod]
    public void EveryDllFollowsTheClientVersion()
    {
        _PutJar("appleskin");
        _Sync(_Release("1", "appleskin", "trees"));
        File.WriteAllText(Path.Combine(Mods, "trees.dll"), "trees 1");
        File.WriteAllText(Path.Combine(Mods, "mine.dll"), "玩家自己的");

        _Sync(_Release("2", "appleskin", "trees"));

        Assert.AreEqual("appleskin 2", _Read("appleskin"));
        Assert.AreEqual("trees 2", _Read("trees"));
        Assert.AreEqual("玩家自己的", _Read("mine"));
    }

    [TestMethod]
    public void DllsThePlayerPutInStayWithoutAJar()
    {
        File.WriteAllText(Path.Combine(Mods, "appleskin.dll"), "appleskin 1");
        _PutJar("appleskin");
        _Sync(_Release("2", "appleskin"));
        File.Delete(Path.Combine(Mods, "appleskin.jar"));

        _Sync(_Release("2", "appleskin"));

        Assert.AreEqual("appleskin 2", _Read("appleskin"));
    }

    [TestMethod]
    public void NothingToDoWhenTheFilesAlreadyMatch()
    {
        _PutJar("appleskin");
        var release = _Release("1", "appleskin");
        _Sync(release);

        Assert.IsEmpty(Files.FindOutdated(_Plan(), release));
        Assert.IsEmpty(_Plan().Orphans);
    }

    [TestMethod]
    public void OnlyPortedJarsOfTheCatalogNeedADll()
    {
        _PutJar("bridge");
        File.WriteAllText(Path.Combine(Mods, "unknown.jar"), "没验证过");

        Assert.IsEmpty(_Plan().Wanted);
        Directory.Delete(Mods, true);
        Assert.IsEmpty(_Plan().Wanted);
    }

    [TestMethod]
    public void FilesMissingFromTheReleaseOrWithoutAChecksumAreLeftAlone()
    {
        _PutJar("appleskin");
        var asset = _Release("1", "appleskin")[0];

        Assert.IsEmpty(Files.FindOutdated(_Plan(), []));
        Assert.IsEmpty(Files.FindOutdated(_Plan(), [asset with { Sha256 = null }]));
    }

    [TestMethod]
    public void DamagedDownloadIsNotInstalled()
    {
        _PutJar("appleskin");
        var release = _Release("1", "appleskin");
        File.WriteAllText(Files.GetCachePath(release[0]), "appleskin x");
        var plan = _Plan();

        Assert.ThrowsExactly<InvalidDataException>(
            () => Files.Apply(plan, Files.FindOutdated(plan, release)));
        Assert.AreSequenceEqual(["appleskin.jar"], _Listing());
    }

    [TestMethod]
    [DataRow("""["../../outside", "..", "C:\\x"]""")]
    [DataRow("不是 JSON")]
    public void DamagedManifestDeletesNothing(string manifest)
    {
        File.WriteAllText(Path.Combine(Game, RustMcModFiles.ManifestName), manifest);

        Assert.IsEmpty(_Plan().Orphans);
    }

    [TestMethod]
    public void ReleaseFilesAreRememberedWithTheClient()
    {
        var client = new RustMcClient(SemVer.Parse("0.2.0"), _root);
        Assert.IsNull(client.ReadReleaseFiles());

        var files = _Release("1", "appleskin");
        client.WriteReleaseFiles(files);
        Assert.AreSequenceEqual(files, client.ReadReleaseFiles()!);

        File.WriteAllText(Path.Combine(_root, "release-files.json"), "[");
        Assert.IsNull(client.ReadReleaseFiles());
    }

    [TestMethod]
    [DataRow("0.1.0", false)]
    [DataRow("0.1.1", false)]
    [DataRow("0.1.2", true)]
    [DataRow("0.2.0", true)]
    public void AccountsGoByArgumentsAfterTheLastClientWithItsOwnLogin(string version, bool modern)
    {
        Assert.AreEqual(modern, new RustMcClient(SemVer.Parse(version), _root).IsModern);
    }

    private RustMcModPlan _Plan()
    {
        return Files.CreatePlan(_Catalog(), path => _Sha512(File.ReadAllText(path)));
    }

    private void _Sync(GitHubAsset[] release)
    {
        var plan = _Plan();
        Files.Apply(plan, Files.FindOutdated(plan, release));
    }

    /// <summary>发行版里的 dll，内容是「编号 版本」，已经下载好。</summary>
    private GitHubAsset[] _Release(string version, params string[] ids)
    {
        return
        [
            .. ids.Select(id =>
            {
                var content = Encoding.UTF8.GetBytes($"{id} {version}");
                var asset = new GitHubAsset(
                    $"{id}.dll",
                    $"https://example.test/{id}.dll",
                    content.Length,
                    Convert.ToHexStringLower(SHA256.HashData(content)));
                File.WriteAllBytes(Files.GetCachePath(asset), content);
                return asset;
            })
        ];
    }

    private void _PutJar(string id)
    {
        File.WriteAllText(Path.Combine(Mods, $"{id}.jar"), id);
    }

    private string _Read(string id)
    {
        return File.ReadAllText(Path.Combine(Mods, $"{id}.dll"));
    }

    private string[] _Listing()
    {
        return
        [
            .. Directory
                .EnumerateFiles(Mods)
                .Select(file => Path.GetFileName(file))
                .Order(StringComparer.Ordinal)
        ];
    }

    private static string _Sha512(string text)
    {
        return Convert.ToHexStringLower(SHA512.HashData(Encoding.UTF8.GetBytes(text)));
    }

    private static VerifiedCatalog _Catalog()
    {
        return VerifiedCatalog.Parse(
            JsonSerializer.Serialize(
                new
                {
                    format = 1,
                    game = "26.3",
                    items = new[] { Item("appleskin", "native", "appleskin"), Item("bridge", "bridge", null) }
                },
                new JsonSerializerOptions
                {
                    DefaultIgnoreCondition =
                        System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
                }));

        static object Item(string content, string support, string? mod)
        {
            return new
            {
                kind = "mod",
                name = content,
                modrinth = new { project = content, version = "1", number = "1" },
                file = new
                {
                    name = $"{content}.jar",
                    size = 1,
                    sha1 = new string('a', 40),
                    sha512 = _Sha512(content)
                },
                install = new { dir = "mods", name = $"{content}.jar" },
                support,
                mod
            };
        }
    }
}

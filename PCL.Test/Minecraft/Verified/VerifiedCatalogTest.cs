using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Core.Minecraft.Verified;

namespace PCL.Test.Minecraft.Verified;

[TestClass]
public class VerifiedCatalogTest
{
    private static readonly string _Sha1 = new('a', 40);
    private static readonly string _Sha512 = new('b', 128);

    [TestMethod]
    public void Embedded_CoversVerifiedModsAndDataPacks()
    {
        var catalog = VerifiedCatalogService.Current;

        Assert.AreEqual("26.3", catalog.GameVersion);
        Assert.Contains("EsAfCjCV", catalog.GetProjectIds(VerifiedKind.Mod, false));
        // Modrinth 把这个工程标成模组，清单里是数据包
        Assert.AreEqual(VerifiedKind.DataPack, catalog.GetProjectKind("V6LLU8Gf"));
        Assert.IsTrue(
            catalog.Items
                .Where(item => item.Kind == VerifiedKind.DataPack)
                .All(item => item.InstallName.EndsWith(".zip", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void FindRemoteFile_RequiresProjectVersionAndHash()
    {
        var catalog = VerifiedCatalog.Parse(_Catalog(_Item()));

        Assert.IsNotNull(catalog.FindRemoteFile("project", "version", _Sha1.ToUpperInvariant()));
        Assert.IsNull(catalog.FindRemoteFile("other", "version", _Sha1));
        Assert.IsNull(catalog.FindRemoteFile("project", "newer", _Sha1));
        Assert.IsNull(catalog.FindRemoteFile("project", "version", new string('c', 40)));
        Assert.IsNull(catalog.FindRemoteFile("project", "version", ""));
    }

    [TestMethod]
    public void CurseForgeIds_AreMatchedOnlyAgainstCurseForgeFiles()
    {
        var item = _Item();
        item["curseforge"] = new JsonObject { ["project"] = 12, ["file"] = 345 };
        var catalog = VerifiedCatalog.Parse(_Catalog(item));

        Assert.AreSequenceEqual(["12"], [.. catalog.GetProjectIds(VerifiedKind.Mod, true)]);
        Assert.IsNotNull(catalog.FindRemoteFile("12", "345", _Sha1));
        Assert.IsNull(catalog.FindRemoteFile("12", "version", _Sha1));
        Assert.IsNull(catalog.FindRemoteFile("project", "345", _Sha1));
    }

    [TestMethod]
    public void MissingCurseForgeIds_AreNotListed()
    {
        var catalog = VerifiedCatalog.Parse(_Catalog(_Item()));

        Assert.IsEmpty(catalog.GetProjectIds(VerifiedKind.Mod, true));
        Assert.IsEmpty(catalog.GetProjectIds(VerifiedKind.Shader, false));
    }

    [TestMethod]
    public void FindBySha512_IgnoresCase()
    {
        var catalog = VerifiedCatalog.Parse(_Catalog(_Item()));

        Assert.IsNotNull(catalog.FindBySha512(_Sha512.ToUpperInvariant()));
        Assert.IsNull(catalog.FindBySha512(new string('0', 128)));
    }

    [TestMethod]
    public void Parse_SkipsUnknownKindAndSupport()
    {
        var kind = _Item();
        kind["kind"] = "world";
        var support = _Item();
        support["support"] = "emulated";

        var catalog = VerifiedCatalog.Parse(_Catalog(kind, support, _Item()));

        Assert.HasCount(1, catalog.Items);
    }

    [TestMethod]
    public void Embedded_EveryPortedModNamesItsDll()
    {
        foreach (var item in VerifiedCatalogService.Current.Items)
            Assert.AreEqual(item.Support == VerifiedSupport.Native, item.NativeId is not null, item.Name);
    }

    [TestMethod]
    [DataRow("../evil")]
    [DataRow("Evil Mod")]
    [DataRow("")]
    public void Parse_RejectsUnusableModId(string id)
    {
        var item = _Item();
        item["mod"] = id;

        Assert.ThrowsExactly<InvalidDataException>(() => VerifiedCatalog.Parse(_Catalog(item)));
    }

    [TestMethod]
    [DataRow("../evil.jar")]
    [DataRow("sub\\evil.jar")]
    [DataRow("C:evil.jar")]
    [DataRow("..")]
    public void Parse_RejectsInstallNameWithDirectory(string name)
    {
        var item = _Item();
        item["install"]!["name"] = name;

        Assert.ThrowsExactly<InvalidDataException>(() => VerifiedCatalog.Parse(_Catalog(item)));
    }

    [TestMethod]
    public void Parse_RejectsWrongInstallDirectory()
    {
        var item = _Item();
        item["install"]!["dir"] = "saves";

        Assert.ThrowsExactly<InvalidDataException>(() => VerifiedCatalog.Parse(_Catalog(item)));
    }

    [TestMethod]
    [DataRow("sha1")]
    [DataRow("sha512")]
    [DataRow("size")]
    public void Parse_RejectsIncompleteFile(string field)
    {
        var item = _Item();
        item["file"]!.AsObject().Remove(field);

        Assert.ThrowsExactly<InvalidDataException>(() => VerifiedCatalog.Parse(_Catalog(item)));
    }

    [TestMethod]
    public void Parse_RejectsDuplicateFile()
    {
        Assert.ThrowsExactly<InvalidDataException>(() =>
            VerifiedCatalog.Parse(_Catalog(_Item(), _Item())));
    }

    [TestMethod]
    [DataRow("{\"format\":2,\"game\":\"26.3\",\"items\":[]}")]
    [DataRow("{\"format\":1}")]
    [DataRow("<html></html>")]
    [DataRow("")]
    public void Parse_RejectsUnreadableCatalog(string json)
    {
        Assert.ThrowsExactly<InvalidDataException>(() => VerifiedCatalog.Parse(json));
    }

    [TestMethod]
    public async Task LoadAsync_RejectsEmptyCatalog()
    {
        await Assert.ThrowsExactlyAsync<InvalidDataException>(() =>
            VerifiedCatalogService.LoadAsync(
                _ => Task.FromResult(_Catalog()),
                CancellationToken.None));
    }

    [TestMethod]
    [DataRow("", true)]
    [DataRow("  ", true)]
    [DataRow("roofs", true)]
    [DataRow("MACAW 屋顶", true)]
    [DataRow("macaw doors", false)]
    public void Search_RequiresEveryWord(string query, bool expected)
    {
        Assert.AreEqual(
            expected,
            VerifiedSearch.Matches(query, ["Macaw's Roofs", null, "麦考的屋顶"]));
    }

    private static string _Catalog(params JsonObject[] items)
    {
        return new JsonObject
        {
            ["format"] = 1,
            ["game"] = "26.3",
            ["items"] = new JsonArray([.. items])
        }.ToJsonString();
    }

    private static JsonObject _Item()
    {
        return new JsonObject
        {
            ["kind"] = "mod",
            ["name"] = "Example",
            ["modrinth"] = new JsonObject
            {
                ["project"] = "project",
                ["version"] = "version",
                ["number"] = "1.0"
            },
            ["file"] = new JsonObject
            {
                ["name"] = "example.jar",
                ["size"] = 1,
                ["sha1"] = _Sha1,
                ["sha512"] = _Sha512
            },
            ["install"] = new JsonObject { ["dir"] = "mods", ["name"] = "example.jar" },
            ["support"] = "native",
            ["test"] = new JsonObject { ["file"] = "a.rs", ["name"] = "b" }
        };
    }
}

using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Core.Minecraft.Verified;

namespace PCL.Test.Download;

[TestClass]
public class VerifiedFilterTest
{
    private const string AppleSkin = "EsAfCjCV";
    private const string Roofs = "B8jaH3P1";
    private const string Katters = "V6LLU8Gf";

    [TestMethod]
    public void CurseForgeIsOfferedOnlyWithAKey()
    {
        Assert.AreEqual(Comp.CompSourceType.Modrinth, Comp.GetAvailableSources(""));
        Assert.AreEqual(Comp.CompSourceType.Any, Comp.GetAvailableSources("key"));
    }

    [TestMethod]
    public void Projects_NotInCatalogAreDropped()
    {
        var results = Comp.SelectVerifiedProjects(
            _Request(Comp.CompType.Mod),
            [_Project(AppleSkin, "AppleSkin"), _Project("AANobbMI", "Sodium")]);

        Assert.AreSequenceEqual([AppleSkin], [.. results.Select(project => project.Id)]);
    }

    [TestMethod]
    public void Projects_TypeFollowsCatalogInsteadOfSource()
    {
        var katters = _Project(Katters, "Katters Structures");

        Assert.IsEmpty(Comp.SelectVerifiedProjects(_Request(Comp.CompType.Mod), [katters]));
        Assert.HasCount(
            1,
            Comp.SelectVerifiedProjects(_Request(Comp.CompType.DataPack), [katters]));
    }

    [TestMethod]
    public void Projects_AreFilteredByTextAndCategory()
    {
        Comp.CompProject[] projects =
        [
            _Project(AppleSkin, "AppleSkin", "food"),
            _Project(Roofs, "Macaw's Roofs", "decoration")
        ];

        var byText = _Request(Comp.CompType.Mod);
        byText.searchText = "roofs macaw";
        Assert.AreEqual(Roofs, Comp.SelectVerifiedProjects(byText, projects).Single().Id);

        var byTag = _Request(Comp.CompType.Mod);
        byTag.tag = "436/food";
        Assert.AreEqual(AppleSkin, Comp.SelectVerifiedProjects(byTag, projects).Single().Id);

        // 只有 CurseForge 有的分类，Modrinth 的工程不算
        byTag.tag = "436/";
        Assert.IsEmpty(Comp.SelectVerifiedProjects(byTag, projects));
    }

    [TestMethod]
    public void Files_OnlyVerifiedVersionIsKept()
    {
        var item = VerifiedCatalogService.Current.Items.Single(i => i.ModrinthProject == AppleSkin);

        var files = Comp.SelectVerifiedFiles(
        [
            _File(AppleSkin, item.ModrinthVersion, item.Sha1),
            _File(AppleSkin, "newer", item.Sha1),
            _File(AppleSkin, item.ModrinthVersion, new string('0', 40))
        ]);

        Assert.AreEqual(item.ModrinthVersion, files.Single().Id);
    }

    [TestMethod]
    public void Files_TypeAndDependenciesFollowCatalog()
    {
        var item = VerifiedCatalogService.Current.Items.Single(i => i.ModrinthProject == Katters);
        var file = _File(Katters, item.ModrinthVersion, item.Sha1);
        file.Dependencies.AddRange([AppleSkin, "AANobbMI"]);
        file.GameVersions.AddRange(["26.4", "26.3"]);

        var selected = Comp.SelectVerifiedFiles([file]).Single();

        Assert.AreEqual(Comp.CompType.DataPack, selected.Type);
        Assert.AreSequenceEqual([AppleSkin], selected.Dependencies);
        Assert.AreSequenceEqual(["26.3"], selected.GameVersions);
    }

    [TestMethod]
    public void Updates_OnlyToVerifiedFiles()
    {
        var item = VerifiedCatalogService.Current.Items.Single(i => i.ModrinthProject == AppleSkin);
        var local = new LocalComp.LocalCompFile("rmc-test-appleskin.jar");
        Assert.IsFalse(local.IsUpdateVerified);

        local.UpdateFile = _File(AppleSkin, "newer", new string('0', 40));
        Assert.IsFalse(local.IsUpdateVerified);

        // 更新信息会存进缓存再读回来，读回来以后也要认得
        local.UpdateFile = new Comp.CompFile(
            _File(AppleSkin, item.ModrinthVersion, item.Sha1).ToJson(),
            Comp.CompType.Mod);
        Assert.IsTrue(local.IsUpdateVerified);
    }

    private static Comp.CompProjectRequest _Request(Comp.CompType type)
    {
        return new Comp.CompProjectRequest(type, new Comp.CompProjectStorage(), 40);
    }

    private static Comp.CompProject _Project(string id, string title, params string[] categories)
    {
        return Comp.CacheProject(
            new Comp.CompProject(
                new JsonObject
                {
                    ["id"] = id,
                    ["slug"] = $"rmc-test-{id}",
                    ["title"] = title,
                    ["description"] = "",
                    ["project_type"] = "mod",
                    ["downloads"] = 1,
                    ["game_versions"] = new JsonArray("26.3"),
                    ["loaders"] = new JsonArray("neoforge"),
                    ["categories"] = new JsonArray([.. categories.Select(c => (JsonNode)c)])
                }));
    }

    private static Comp.CompFile _File(string project, string version, string sha1)
    {
        return new Comp.CompFile(
            new JsonObject
            {
                ["FromCurseForge"] = false,
                ["Id"] = version,
                ["ProjectId"] = project,
                ["DisplayName"] = "test",
                ["FileName"] = "test.jar",
                ["Hash"] = sha1
            },
            Comp.CompType.Mod);
    }
}

using System;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Core.Minecraft.Verified;
using PCL.Views.Shell;

namespace PCL.Test.Launch;

[TestClass]
public sealed class RustMcInstallTest
{
    private string _directory = "";

    [TestInitialize]
    public void Initialize()
    {
        _directory = Directory.CreateTempSubdirectory("rmc-test-install-").FullName;
    }

    [TestCleanup]
    public void Cleanup()
    {
        Directory.Delete(_directory, true);
    }

    [TestMethod]
    public void OnlyFoldersWithAWorldFileAreWorlds_NewestFirst()
    {
        _CreateWorld("old", new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        _CreateWorld("new", new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc));
        Directory.CreateDirectory(Path.Combine(_directory, "saves", "not-a-world"));

        Assert.AreSequenceEqual(["new", "old"], [.. Comp.GetRustMcWorlds(_directory)]);
    }

    [TestMethod]
    public void DraggedArchiveIsASaveOnlyWithAWorldFile()
    {
        var java = Directory.CreateDirectory(Path.Combine(_directory, "java", "World"));
        File.WriteAllText(Path.Combine(java.FullName, "level.dat"), "");
        _CreateWorld("mine", DateTime.UtcNow);

        Assert.IsNull(FileDragHandler.FindSaveRoot(Path.Combine(_directory, "java")));
        Assert.AreEqual(
            Path.Combine(_directory, "saves", "mine"),
            FileDragHandler.FindSaveRoot(_directory));
    }

    [TestMethod]
    public void MissingSavesFolderHasNoWorlds()
    {
        Assert.IsEmpty(Comp.GetRustMcWorlds(_directory));
    }

    [TestMethod]
    public void DataPacksGoIntoTheSelectedWorld()
    {
        var item = _Item(VerifiedKind.DataPack, "datapacks");

        Assert.AreEqual(
            Path.Combine(_directory, "saves", "world", "datapacks"),
            Comp.GetRustMcInstallFolder(_directory, item, "world"));
        Assert.ThrowsExactly<ArgumentNullException>(() =>
            Comp.GetRustMcInstallFolder(_directory, item, null));
    }

    [TestMethod]
    public void OtherFilesGoIntoTheGameDirectory()
    {
        Assert.AreEqual(
            Path.Combine(_directory, "mods"),
            Comp.GetRustMcInstallFolder(_directory, _Item(VerifiedKind.Mod, "mods"), null));
        Assert.AreEqual(
            Path.Combine(_directory, "shaderpacks"),
            Comp.GetRustMcInstallFolder(
                _directory,
                _Item(VerifiedKind.Shader, "shaderpacks"),
                null));
    }

    [TestMethod]
    public void InstalledFileIsVerifiedOnlyByContentAndKind()
    {
        var catalog = VerifiedCatalogService.Current;
        var mod = catalog.Items.First(item => item.Kind == VerifiedKind.Mod);
        var dataPack = catalog.Items.First(item => item.Kind == VerifiedKind.DataPack);

        Assert.IsTrue(_IsVerified(mod.Sha512, Comp.CompType.Mod));
        Assert.IsTrue(_IsVerified(dataPack.Sha512, Comp.CompType.DataPack));
        Assert.IsFalse(_IsVerified(dataPack.Sha512, Comp.CompType.Mod));
        Assert.IsFalse(_IsVerified(new string('0', 128), Comp.CompType.Mod));
        return;

        bool _IsVerified(string sha512, Comp.CompType type) =>
            LocalComp.LocalCompFile.IsVerifiedContent(catalog, sha512, type);
    }

    private void _CreateWorld(string name, DateTime lastPlayed)
    {
        var file = Path.Combine(_directory, "saves", name, "world.json");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, "{}");
        File.SetLastWriteTimeUtc(file, lastPlayed);
    }

    private static VerifiedItem _Item(VerifiedKind kind, string directory)
    {
        return new VerifiedItem
        {
            Kind = kind,
            Name = "Test",
            ModrinthProject = "project",
            ModrinthVersion = "version",
            VersionNumber = "1.0",
            FileName = "test.jar",
            Size = 1,
            Sha1 = new string('a', 40),
            Sha512 = new string('b', 128),
            InstallDirectory = directory,
            InstallName = "test.zip",
            Support = VerifiedSupport.Data
        };
    }
}

using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Core.Minecraft.RustMc;

namespace PCL.Test.Minecraft.RustMc;

[TestClass]
public sealed class RustMcLogTest
{
    private string _path = null!;

    [TestInitialize]
    public void Setup()
    {
        _path = Path.Combine(Path.GetTempPath(), $"rmc-test-{Guid.NewGuid():N}.log");
    }

    [TestCleanup]
    public void Cleanup()
    {
        File.Delete(_path);
    }

    [TestMethod]
    public void MissingFileHasNoTail()
    {
        Assert.IsEmpty(RustMcLog.ReadTail(_path, 3));
    }

    [TestMethod]
    public void ReadsLastNonEmptyLinesWhileClientStillWrites()
    {
        using var writer = new StreamWriter(
            new FileStream(_path, FileMode.Create, FileAccess.Write, FileShare.Read));
        writer.Write("一\n二\n\n三\n四\n\n");
        writer.Flush();

        Assert.AreSequenceEqual(["二", "三", "四"], RustMcLog.ReadTail(_path, 3));
    }
}

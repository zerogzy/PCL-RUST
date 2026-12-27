using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Core.Minecraft.RustMc;

namespace PCL.Test.Minecraft.RustMc;

[TestClass]
public sealed class RustMcCommandLineTest
{
    [TestMethod]
    public void QuotesPathsAndDropsTrailingSeparator()
    {
        var line = new RustMcCommandLine(@"D:\我的 游戏\rust-mc\", @"D:\a b\26.3.jar", @"D:\log.txt");

        Assert.AreEqual(
            """--game-dir "D:\我的 游戏\rust-mc" --jar "D:\a b\26.3.jar" --log "D:\log.txt" """.TrimEnd(),
            line.ToString());
    }

    [TestMethod]
    public void AppendsWorldAndUserArguments()
    {
        var line = new RustMcCommandLine(@"D:\g", @"D:\j", @"D:\l")
        {
            World = "新的世界",
            ExtraArguments = "  --no-java --size 1280x720 "
        };

        Assert.EndsWith("""--world "新的世界" --no-java --size 1280x720""", line.ToString());
    }

    [TestMethod]
    public void EnablesListedModsUnlessTheUserChoseThem()
    {
        var line = new RustMcCommandLine(@"D:\g", @"D:\j", @"D:\l") { Mods = ["incontrol", "waddles"] };

        Assert.EndsWith("""--mods "incontrol,waddles" --mods-dir x""",
            (line with { ExtraArguments = "--mods-dir x" }).ToString());
        Assert.EndsWith("""--log "D:\l" --size 1x1 --mods appleskin""",
            (line with { ExtraArguments = "--size 1x1 --mods appleskin" }).ToString());
    }

    [TestMethod]
    public void RejectsValuesThatBreakQuoting()
    {
        var line = new RustMcCommandLine(@"D:\g", @"D:\j", @"D:\l");

        Assert.ThrowsExactly<ArgumentException>(
            () => (line with { World = "a\" --offscreen \"" }).ToString());
        Assert.ThrowsExactly<ArgumentException>(() => (line with { World = @"a\" }).ToString());
        Assert.ThrowsExactly<ArgumentException>(() => (line with { GameDirectory = @"D:\" }).ToString());
    }
}

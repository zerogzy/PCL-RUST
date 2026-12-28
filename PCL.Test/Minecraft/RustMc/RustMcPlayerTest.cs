using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Core.Minecraft.Profile.Models;
using PCL.Core.Minecraft.RustMc;

namespace PCL.Test.Minecraft.RustMc;

[TestClass]
public sealed class RustMcPlayerTest
{
    private const string Uuid = "11112222333344448555666677778888";

    [TestMethod]
    [DataRow("Alex")]
    [DataRow("a")]
    [DataRow("玩家一号")]
    [DataRow("1234567890123456")]
    [DataRow("小明-1_a.b")]
    [DataRow("--world")]
    public void AcceptsNamesTheClientStartsWith(string name)
    {
        Assert.IsTrue(RustMcPlayer.IsValidName(name));
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("12345678901234567")]
    [DataRow("two words")]
    [DataRow("全角　空格")]
    [DataRow("tab\t")]
    [DataRow("a\u200bb")]
    [DataRow("a\u202eb")]
    [DataRow("\ud800")]
    public void RejectsNamesTheClientRefuses(string? name)
    {
        Assert.IsFalse(RustMcPlayer.IsValidName(name));
    }

    [TestMethod]
    public void RejectsSymbolsThatBreakCommandsOrFileNames()
    {
        foreach (var symbol in "@\"'\\/:*?<>|§")
            Assert.IsFalse(RustMcPlayer.IsValidName($"a{symbol}b"), symbol.ToString());
    }

    [TestMethod]
    [DataRow("https://account.example.test/api/authserver")]
    [DataRow("https://account.example.test/api/authserver/")]
    [DataRow("https://account.example.test/api/")]
    public void ThirdPartyProfileCarriesItsAccount(string server)
    {
        Assert.AreEqual(
            new RustMcPlayer("Alex", Uuid, "https://account.example.test/api", "secret-token"),
            RustMcPlayer.FromProfile(_Profile(ProfileType.Authlib, server)));
    }

    [TestMethod]
    [DataRow(ProfileType.Offline)]
    [DataRow(ProfileType.Microsoft)]
    public void OtherProfilesCarryOnlyNameAndUuid(ProfileType type)
    {
        Assert.AreEqual(
            new RustMcPlayer("Alex", Uuid),
            RustMcPlayer.FromProfile(_Profile(type, "https://account.example.test")));
    }

    [TestMethod]
    public void ArgumentsHaveTheTokenButTheLogTextDoesNot()
    {
        var player = RustMcPlayer.FromProfile(
            _Profile(ProfileType.Authlib, "https://account.example.test/api/authserver"));
        var line = new RustMcCommandLine(@"D:\g", @"D:\j", @"D:\l") { Player = player };

        Assert.EndsWith(
            $"""
             --username="Alex" --uuid="{Uuid}" --yggdrasilRoot="https://account.example.test/api" --accessToken="secret-token"
             """,
            line.ToArguments());
        Assert.DoesNotContain("secret-token", line.ToString());
        Assert.Contains("--accessToken=\"***\"", line.ToString());
        Assert.DoesNotContain("secret-token", player.ToString());
    }

    [TestMethod]
    public void OfflinePlayerHasNoAccountArguments()
    {
        var line = new RustMcCommandLine(@"D:\g", @"D:\j", @"D:\l")
        {
            Player = new RustMcPlayer("玩家", Uuid)
        };

        Assert.EndsWith($"--username=\"玩家\" --uuid=\"{Uuid}\"", line.ToArguments());
    }

    [TestMethod]
    public void WithoutAPlayerNothingIsSaidAboutAccounts()
    {
        var line = new RustMcCommandLine(@"D:\g", @"D:\j", @"D:\l");

        Assert.AreEqual(line.ToString(), line.ToArguments());
        Assert.DoesNotContain("--username", line.ToArguments());
    }

    [TestMethod]
    [DataRow("a\"b", """--username="a\"b" """)]
    [DataRow("a\\", """--username="a\\" """)]
    [DataRow("a\\\"b", """--username="a\\\"b" """)]
    [DataRow("a\\b", """--username="a\b" """)]
    [DataRow("--offscreen", """--username="--offscreen" """)]
    public void NamesCannotBreakOutOfTheirQuotes(string name, string expected)
    {
        var line = new RustMcCommandLine(@"D:\g", @"D:\j", @"D:\l")
        {
            Player = new RustMcPlayer(name, Uuid)
        };

        Assert.Contains(expected + "--uuid=", line.ToArguments());
    }

    private static McProfile _Profile(ProfileType type, string server)
    {
        return new McProfile
        {
            ProfileType = type,
            Server = server,
            UserName = "Alex",
            Uuid = Uuid,
            AccessToken = "secret-token"
        };
    }
}

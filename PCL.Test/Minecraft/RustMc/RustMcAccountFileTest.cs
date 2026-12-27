using System;
using System.IO;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Core.Minecraft.Profile.Models;
using PCL.Core.Minecraft.RustMc;

namespace PCL.Test.Minecraft.RustMc;

[TestClass]
public sealed class RustMcAccountFileTest
{
    private const string Uuid = "11112222333344448555666677778888";

    private readonly string _directory =
        Path.Combine(Path.GetTempPath(), $"rmc-test-account-{Guid.NewGuid():N}");

    private string FilePath => Path.Combine(_directory, "game", RustMcAccountFile.FileName);

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_directory)) Directory.Delete(_directory, true);
    }

    [TestMethod]
    public void Write_HasEveryFieldTheClientRequires()
    {
        RustMcAccountFile.Write(FilePath, _Profile());

        var account = RustMcAccountFile.Read(FilePath)!;
        Assert.AreEqual("https://account.example.test/api", (string?)account["server"]);
        Assert.AreEqual("测试服务器", (string?)account["serverName"]);
        Assert.AreEqual("alex@example.test", (string?)account["username"]);
        Assert.AreEqual("token-1", (string?)account["accessToken"]);
        Assert.AreEqual("client", (string?)account["clientToken"]);
        Assert.IsEmpty(account["skinDomains"]!.AsArray());
        Assert.AreEqual(Uuid, (string?)account["profile"]!["id"]);
        Assert.AreEqual("Alex", (string?)account["profile"]!["name"]);
    }

    [TestMethod]
    public void Write_KeepsWhatTheClientStoredForTheSameAccount()
    {
        RustMcAccountFile.Write(FilePath, _Profile());
        var account = RustMcAccountFile.Read(FilePath)!;
        account["skinKey"] = "key";
        account["profile"]!["textures"] = "skin";
        // 客户端写回的编号带连字符
        account["profile"]!["id"] = Guid.Parse(Uuid).ToString();
        File.WriteAllText(FilePath, account.ToJsonString());

        var profile = _Profile();
        profile.AccessToken = "token-2";
        RustMcAccountFile.Write(FilePath, profile);

        account = RustMcAccountFile.Read(FilePath)!;
        Assert.AreEqual("token-2", (string?)account["accessToken"]);
        Assert.AreEqual("key", (string?)account["skinKey"]);
        Assert.AreEqual("skin", (string?)account["profile"]!["textures"]);

        profile.Uuid = Guid.NewGuid().ToString("N");
        RustMcAccountFile.Write(FilePath, profile);
        account = RustMcAccountFile.Read(FilePath)!;
        Assert.IsNull(account["skinKey"], "换了角色，不能留着别人的皮肤");
        Assert.IsNull(account["profile"]!["textures"]);
    }

    [TestMethod]
    public void TryAdoptToken_TakesOnlyWhatTheClientRefreshed()
    {
        var profile = _Profile();
        var written = RustMcAccountFile.GetTokenHash(profile.AccessToken);
        var account = _Account("token-1");

        // 启动器自己后来又登录过：文件里的是旧的
        profile.AccessToken = "token-3";
        Assert.IsFalse(RustMcAccountFile.TryAdoptToken(account, profile, written));
        Assert.AreEqual("token-3", profile.AccessToken);

        // 客户端刷新过
        account["accessToken"] = "token-2";
        Assert.IsTrue(RustMcAccountFile.TryAdoptToken(account, profile, written));
        Assert.AreEqual("token-2", profile.AccessToken);
    }

    [TestMethod]
    public void TryAdoptToken_IgnoresOtherAccounts()
    {
        foreach (var (key, value) in new[]
                 {
                     ("server", "https://other.example.test"),
                     ("clientToken", "signed-in-from-the-game")
                 })
        {
            var profile = _Profile();
            var account = _Account("token-2");
            account[key] = value;
            Assert.IsFalse(RustMcAccountFile.TryAdoptToken(account, profile, ""), key);
            Assert.AreEqual("token-1", profile.AccessToken);
        }
    }

    [TestMethod]
    public void Read_TreatsBrokenFileAsSignedOut()
    {
        Assert.IsNull(RustMcAccountFile.Read(FilePath));
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, "{ \"server\": ");
        Assert.IsNull(RustMcAccountFile.Read(FilePath));
        File.WriteAllText(FilePath, "[]");
        Assert.IsNull(RustMcAccountFile.Read(FilePath));
    }

    [TestMethod]
    public void OnlyThirdPartyAccountsAreHandedOver()
    {
        var profile = _Profile();
        Assert.IsTrue(RustMcAccountFile.IsSupported(profile));
        foreach (var type in new[] { ProfileType.Offline, ProfileType.Microsoft })
        {
            profile.ProfileType = type;
            Assert.IsFalse(RustMcAccountFile.IsSupported(profile));
            Assert.ThrowsExactly<ArgumentException>(
                () => RustMcAccountFile.Write(FilePath, profile));
        }

        Assert.IsFalse(RustMcAccountFile.IsSupported(null));
        Assert.IsFalse(File.Exists(FilePath));
    }

    private static McProfile _Profile()
    {
        return new McProfile
        {
            ProfileType = ProfileType.Authlib,
            Server = "https://account.example.test/api/authserver",
            ServerName = "测试服务器",
            LoginName = "alex@example.test",
            UserName = "Alex",
            Uuid = Uuid,
            AccessToken = "token-1",
            ClientToken = "client"
        };
    }

    private static JsonObject _Account(string token)
    {
        return new JsonObject
        {
            ["server"] = "https://account.example.test/api/",
            ["accessToken"] = token,
            ["clientToken"] = "client",
            ["profile"] = new JsonObject { ["id"] = Guid.Parse(Uuid).ToString(), ["name"] = "Alex" }
        };
    }
}

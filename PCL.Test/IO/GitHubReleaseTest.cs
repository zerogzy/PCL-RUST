using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Core.IO.Net;

namespace PCL.Test.IO;

[TestClass]
public sealed class GitHubReleaseTest
{
    [TestMethod]
    public void ReadsTagNotesAndAssets()
    {
        var release = GitHubRelease.Parse(
            """
            {"tag_name":"v1.2.0","body":"说明","assets":[
              {"name":"a.zip","size":12,"digest":"sha256:ABCD","browser_download_url":"https://x/a.zip"},
              {"name":"b.zip","size":3,"digest":null,"browser_download_url":"https://x/b.zip"}]}
            """);

        Assert.AreEqual("v1.2.0", release.Tag);
        Assert.AreEqual("说明", release.Notes);
        Assert.AreEqual(new GitHubAsset("a.zip", "https://x/a.zip", 12, "abcd"), release.Assets[0]);
        Assert.IsNull(release.Assets.Last().Sha256);
    }

    [TestMethod]
    public void MissingNotesAreEmpty()
    {
        Assert.AreEqual(
            "",
            GitHubRelease.Parse("""{"tag_name":"v1.0.0","body":null,"assets":[]}""").Notes);
    }

    [TestMethod]
    public void UnreadableResponsesAreRejected()
    {
        foreach (var json in new[]
                 {
                     "<html>", "[]", """{"assets":[]}""", """{"tag_name":"v1.0.0"}""",
                     """{"tag_name":"v1.0.0","assets":[{"name":"a.zip"}]}"""
                 })
            Assert.ThrowsExactly<InvalidDataException>(() => GitHubRelease.Parse(json), json);
    }
}

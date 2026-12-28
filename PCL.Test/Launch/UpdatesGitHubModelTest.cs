using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PCL.Core.IO.Net;
using PCL.Core.Utils;

namespace PCL.Test.Launch;

[TestClass]
public sealed class UpdatesGitHubModelTest
{
    private static readonly GitHubAsset _Program =
        new("PCL-RUST-0.2.0-windows-x64.exe", "https://x/exe", 9, "ab");

    private static readonly GitHubAsset _Archive =
        new("PCL-RUST-0.2.0-windows-x64.zip", "https://x/zip", 9, "cd");

    [TestMethod]
    public void NewerReleaseIsOffered()
    {
        var source = _Source(new("v0.2.0", "改了什么", [_Archive, _Program]));

        Assert.IsFalse(_IsLatest(source, "0.1.9"));
        Assert.IsTrue(_IsLatest(source, "0.2.0"));
        Assert.IsTrue(_IsLatest(source, "0.3.0"));

        var version = source.GetLatestVersion(UpdateSourceChannel.Stable, UpdateArch.X64);
        Assert.AreEqual("0.2.0", version.VersionName);
        Assert.AreEqual("ab", version.Sha256);
        Assert.AreEqual("改了什么", version.Changelog);
    }

    [TestMethod]
    public void ReleasesThatCannotBeInstalledAreIgnored()
    {
        GitHubRelease?[] releases =
        [
            null,
            new("nightly", "", [_Program]),
            new("v0.2.0", "", [_Archive]),
            new("v0.2.0", "", [_Program with { Sha256 = null }])
        ];
        foreach (var release in releases)
        {
            var source = _Source(release);
            Assert.IsTrue(_IsLatest(source, "0.1.0"));
            Assert.ThrowsExactly<Exception>(
                () => source.GetLatestVersion(UpdateSourceChannel.Stable, UpdateArch.X64));
        }
    }

    [TestMethod]
    public void CheckingAgainSeesAReleasePublishedMeanwhile()
    {
        var tag = "v0.1.0";
        var source = new UpdatesGitHubModel(() => new(tag, "", [_Program]));
        Assert.IsTrue(_IsLatest(source, "0.1.0"));

        tag = "v0.2.0";

        Assert.IsFalse(_IsLatest(source, "0.1.0"));
    }

    private static UpdatesGitHubModel _Source(GitHubRelease? release) => new(() => release);

    private static bool _IsLatest(UpdatesGitHubModel source, string version) =>
        source.IsLatest(UpdateSourceChannel.Stable, UpdateArch.X64, SemVer.Parse(version), 0);
}

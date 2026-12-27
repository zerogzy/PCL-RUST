using PCL.Core.Minecraft.RustMc;
using PCL.Core.Minecraft.Verified;

namespace PCL;

/// <summary>rust-mc 用到的实例：原版的 jar 和资源，加上单独的游戏目录。</summary>
public static class RustMcGame
{
    /// <summary>实例文件夹里的游戏目录名。单独一个文件夹，不和 Java 版的存档、模组混在一起。</summary>
    public const string DirectoryName = "rust-mc";

    public const string DefaultInstanceName = "rust-mc";

    /// <summary>rust-mc 现在对应的原版版本，由兼容清单给出。</summary>
    public static string GameVersion => VerifiedCatalogService.Current.GameVersion;

    public static string GetGameDirectory(string instancePath)
    {
        return Path.Combine(instancePath, DirectoryName) + Path.DirectorySeparatorChar;
    }

    public static string GetAccountPath(McInstance instance)
    {
        return Path.Combine(GetGameDirectory(instance.PathInstance), RustMcAccountFile.FileName);
    }

    /// <summary>只有版本对得上、没装加载器的原版实例能给 rust-mc 用。</summary>
    public static bool IsSupported(McInstance instance)
    {
        if (!instance.IsLoaded)
            instance.Load();
        return instance.state != McInstanceState.Error && IsSupported(instance.Info, GameVersion);
    }

    public static bool IsSupported(McInstanceInfo info, string gameVersion)
    {
        return info.VanillaName == gameVersion
            && info is
            {
                HasForge: false,
                HasNeoForge: false,
                HasCleanroom: false,
                HasFabric: false,
                HasLegacyFabric: false,
                HasQuilt: false,
                HasLiteLoader: false,
                HasOptiFine: false,
                HasLabyMod: false
            };
    }
}

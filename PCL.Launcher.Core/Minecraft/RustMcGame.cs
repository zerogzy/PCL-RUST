using PCL.Core.Minecraft.RustMc;
using PCL.Core.Minecraft.Verified;

namespace PCL;

/// <summary>rust-mc 用到的实例：原版的 jar 和资源，加上单独的游戏目录。</summary>
public static class RustMcGame
{
    /// <summary>实例文件夹里的游戏目录名。单独一个文件夹，不和 Java 版的存档、模组混在一起。</summary>
    public const string DirectoryName = "rust-mc";

    public const string DefaultInstanceName = "rust-mc";

    /// <summary>规则在客户端自带的 rules 里，没有 jar，一直启用。</summary>
    private const string ModWithoutJar = "incontrol";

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

    /// <summary>装了要走 Java 兼容桥的验证过的模组。没有 Java 时客户端会跳过它们，只写日志。</summary>
    public static bool NeedsJava(
        string gameDirectory,
        VerifiedCatalog catalog,
        Func<string, string> getSha512)
    {
        return _GetInstalledMods(gameDirectory, catalog, getSha512)
            .Any(item => item.Support == VerifiedSupport.Bridge);
    }

    /// <summary>
    /// 要启用的移植版模组：装了 jar 的，加上不靠 jar 的。
    /// 不指定时客户端启用全部移植版，没装 jar 的画成缺失贴图。
    /// </summary>
    public static IReadOnlyList<string> GetPortedMods(
        string gameDirectory,
        VerifiedCatalog catalog,
        Func<string, string> getSha512)
    {
        return
        [
            .. _GetInstalledMods(gameDirectory, catalog, getSha512)
                .Select(item => item.PortedModId)
                .OfType<string>()
                .Prepend(ModWithoutJar)
                .Distinct()
        ];
    }

    private static IEnumerable<VerifiedItem> _GetInstalledMods(
        string gameDirectory,
        VerifiedCatalog catalog,
        Func<string, string> getSha512)
    {
        var mods = Path.Combine(gameDirectory, "mods");
        return !Directory.Exists(mods)
            ? []
            : Directory
                .EnumerateFiles(mods, "*.jar")
                .Select(file => catalog.FindBySha512(getSha512(file)))
                .OfType<VerifiedItem>();
    }

    /// <summary>玩家自己给游戏目录指定过 Java。客户端先看这两处，再看环境变量 JAVA_HOME。</summary>
    public static bool HasOwnJava(string gameDirectory)
    {
        return File.Exists(Path.Combine(gameDirectory, "java-home.txt"))
            || Directory.Exists(Path.Combine(gameDirectory, "jre"));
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

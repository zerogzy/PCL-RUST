using System;
using System.Collections.Generic;
using System.Linq;
using PCL.Core.IO.Net;
using PCL.Core.Minecraft.Verified;

namespace PCL.Core.Minecraft.RustMc;

/// <summary>rust-mc 自带的模组：跟着每个发行版一起发布，每个一个 <c>&lt;id&gt;.dll</c>。</summary>
public static class RustMcBundledMods
{
    private const string Extension = ".dll";

    /// <summary>现在只有游戏的测试视图会用，装了也看不到东西。</summary>
    private static readonly HashSet<string> _Hidden =
        new(StringComparer.OrdinalIgnoreCase) { "physics_structures" };

    /// <summary>少了就启动不了游戏的前置模组，照各模组 <c>ModDef</c> 的 <c>deps</c>。</summary>
    private static readonly Dictionary<string, string> _Requires =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["corn_delight"] = "farmersdelight",
            ["kaleidoscope_grilling"] = "kaleidoscope_cookery",
            ["real_earth"] = "trees",
            ["warbornrenewed"] = "curios"
        };

    /// <summary>有名字和说明的模组，按列出来的顺序。文字的键是 <c>RustMc.Mods.&lt;id&gt;.Name</c> 和 <c>.Info</c>。</summary>
    public static IReadOnlyList<string> Described { get; } =
    [
        "jei",
        "diorama",
        "vanilla_extra",
        "trees",
        "real_earth",
        "farmersdelight",
        "corn_delight",
        "farmers_dislikes",
        "kaleidoscope_cookery",
        "kaleidoscope_grilling",
        "kaleidoscope_tavern",
        "butchercraft",
        "sophisticatedbackpacks",
        "curios",
        "warbornrenewed",
        "pointblank",
        "refurbished_furniture",
        "mcwfurnitures",
        "betteranimalsplus",
        "betteranimalmodels",
        "effortless",
        "parcool",
        "realcamera",
        "passablefoliage",
        "betterdays",
        "polymorph",
        "ftbessentials",
        "incontrol",
        "cc_system_devices"
    ];

    /// <summary>
    /// 发行版里可以单独装的模组。兼容清单里有移植版的不算，它们装 jar 时会自动配上 dll；
    /// 前置模组不在发行版里的也不算。认识的在前，不认识的排在后面。
    /// </summary>
    public static IReadOnlyList<string> GetAvailable(
        IReadOnlyList<GitHubAsset> releaseFiles,
        VerifiedCatalog catalog)
    {
        var fromJars = catalog
            .Items
            .Select(item => item.NativeId)
            .OfType<string>()
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return
        [
            .. releaseFiles
                .Where(asset => asset.Sha256 is not null
                    && asset.Name.EndsWith(Extension, StringComparison.OrdinalIgnoreCase))
                .Select(asset => asset.Name[..^Extension.Length])
                .Where(id => VerifiedItem.IsValidNativeId(id)
                    && !_Hidden.Contains(id)
                    && !fromJars.Contains(id)
                    && WithRequirements(id)
                        .All(required => RustMcModFiles.FindFile(releaseFiles, required) is not null))
                .OrderBy(_GetRank)
                .ThenBy(id => id, StringComparer.Ordinal)
        ];
    }

    /// <summary>装这个模组要装的全部模组，前置在前。</summary>
    public static IReadOnlyList<string> WithRequirements(string id)
    {
        return _Requires.TryGetValue(id, out var required)
            ? [.. WithRequirements(required), id]
            : [id];
    }

    /// <summary>移除这个模组要一起移除的全部模组，离不开它的在前。</summary>
    public static IReadOnlyList<string> WithDependents(string id, IReadOnlyList<string> installed)
    {
        return
        [
            .. installed
                .Where(other => _Requires.TryGetValue(other, out var required)
                    && string.Equals(required, id, StringComparison.OrdinalIgnoreCase))
                .SelectMany(other => WithDependents(other, installed)),
            id
        ];
    }

    private static int _GetRank(string id)
    {
        for (var i = 0; i < Described.Count; i++)
            if (string.Equals(Described[i], id, StringComparison.OrdinalIgnoreCase))
                return i;
        return Described.Count;
    }
}

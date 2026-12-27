using PCL.Core.App.Localization;
using PCL.Core.Minecraft.Verified;

namespace PCL;

public static partial class Comp
{
    /// <summary>世界存档里一定有的文件，用来认出 saves 下哪些文件夹是世界。</summary>
    internal const string RustMcWorldFileName = "world.json";

    /// <summary>
    /// 验证过的文件在 rust-mc 里要装到哪个文件夹。数据包装在世界里，要先让玩家选一个。
    /// 没有世界或玩家取消时返回 null，已经提示过。
    /// </summary>
    public static async Task<string?> GetRustMcInstallFolderAsync(McInstance instance, CompFile file)
    {
        if (FindVerified(file) is not { } item)
        {
            LauncherUi.Interaction?.ShowHint(
                Lang.Text("Download.Comp.RustMc.NotVerified"),
                NotificationType.Error);
            return null;
        }

        string? world = null;
        if (item.Kind == VerifiedKind.DataPack)
        {
            var worlds = GetRustMcWorlds(instance.PathIndie);
            if (worlds.Count == 0)
            {
                LauncherUi.Interaction?.ShowHint(
                    Lang.Text("Download.Comp.RustMc.NoWorld"),
                    NotificationType.Error);
                return null;
            }

            var index = await LaunchUi.ShowSelectAsync(
                Lang.Text("Download.Comp.RustMc.SelectWorld"),
                worlds,
                cancellable: true);
            if (index is not { } selected || selected < 0 || selected >= worlds.Count)
                return null;
            world = worlds[selected];
        }

        return GetRustMcInstallFolder(instance.PathIndie, item, world);
    }

    /// <summary>世界的文件夹名，最近玩过的在前。</summary>
    internal static IReadOnlyList<string> GetRustMcWorlds(string gameDirectory)
    {
        var saves = new DirectoryInfo(Path.Combine(gameDirectory, "saves"));
        return !saves.Exists
            ? []
            :
            [
                .. saves
                    .EnumerateDirectories()
                    .Select(folder => new FileInfo(Path.Combine(folder.FullName, RustMcWorldFileName)))
                    .Where(file => file.Exists)
                    .OrderByDescending(file => file.LastWriteTimeUtc)
                    .Select(file => file.Directory!.Name)
            ];
    }

    internal static string GetRustMcInstallFolder(
        string gameDirectory,
        VerifiedItem item,
        string? world)
    {
        return item.Kind == VerifiedKind.DataPack
            ? Path.Combine(
                gameDirectory,
                "saves",
                world ?? throw new ArgumentNullException(nameof(world)),
                item.InstallDirectory)
            : Path.Combine(gameDirectory, item.InstallDirectory);
    }
}

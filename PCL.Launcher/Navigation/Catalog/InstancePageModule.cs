using Microsoft.Extensions.DependencyInjection;
using PCL.Core.Minecraft.RustMc;
using PCL.Views.Pages.Instance;
using PCL.Views.Pages.Select;
using static PCL.Navigation.PageDescriptorFactory;

namespace PCL.Navigation.Catalog;

public sealed class InstancePageModule : IPageModule
{
    private static SubPageDescriptor[] InstanceSubPages { get; } =
    [
        Sub(
            PageIds.InstanceSetup,
            SubPageIds.VersionOverall,
            "Instance.Left.Overview",
            "lucide/layout-dashboard",
            "game",
            0,
            (sp, _) => ActivatorUtilities.CreateInstance<PageInstanceOverall>(sp),
            logoScale: 0.95d),
        Sub(
            PageIds.InstanceSetup,
            SubPageIds.VersionSetup,
            "Instance.Left.Settings",
            "lucide/settings",
            "game",
            1,
            (sp, _) => ActivatorUtilities.CreateInstance<PageInstanceSetup>(sp),
            reset: "Instance.Left.InitializeSettings.ConfirmTitle"),
        Sub(
            PageIds.InstanceSetup,
            SubPageIds.VersionInstall,
            "Instance.Left.Install",
            "lucide/wrench",
            "game",
            2,
            (sp, _) => ActivatorUtilities.CreateInstance<PageInstanceInstall>(sp),
            refresh: true,
            logoScale: 0.87d),
        Sub(
            PageIds.InstanceSetup,
            SubPageIds.VersionExport,
            "Instance.Left.Export",
            "lucide/package",
            "game",
            3,
            (sp, _) => ActivatorUtilities.CreateInstance<PageInstanceExport>(sp),
            refresh: true),
        Sub(
            PageIds.InstanceSetup,
            SubPageIds.VersionWorld,
            "Instance.Left.Saves",
            "lucide/globe",
            "resources",
            4,
            (sp, _) => ActivatorUtilities.CreateInstance<PageInstanceSaves>(sp),
            refresh: true,
            logoScale: 0.95d),
        Sub(
            PageIds.InstanceSetup,
            SubPageIds.VersionScreenshot,
            "Instance.Left.Screenshots",
            "lucide/image",
            "resources",
            5,
            (sp, _) => ActivatorUtilities.CreateInstance<PageInstanceScreenshot>(sp),
            refresh: true,
            logoScale: 0.95d),
        Sub(
            PageIds.InstanceSetup,
            SubPageIds.VersionMod,
            "Instance.Left.Mod",
            "lucide/puzzle",
            "resources",
            6,
            (sp, _) =>
                ActivatorUtilities.CreateInstance<PageInstanceCompResource>(sp, Comp.CompType.Mod),
            refresh: true),
        Sub(
            PageIds.InstanceSetup,
            SubPageIds.VersionModDisabled,
            "Instance.Left.Mod",
            "lucide/puzzle",
            "resources",
            7,
            (sp, _) => ActivatorUtilities.CreateInstance<PageInstanceModDisabled>(sp)),
        Sub(
            PageIds.InstanceSetup,
            SubPageIds.VersionResourcePack,
            "Instance.Left.ResourcePacks",
            "lucide/layers",
            "resources",
            8,
            (sp, _) =>
                ActivatorUtilities.CreateInstance<PageInstanceCompResource>(
                    sp,
                    Comp.CompType.ResourcePack),
            refresh: true,
            logoScale: 0.85d),
        Sub(
            PageIds.InstanceSetup,
            SubPageIds.VersionShader,
            "Instance.Left.Shaders",
            "lucide/sparkles",
            "resources",
            9,
            (sp, _) =>
                ActivatorUtilities.CreateInstance<PageInstanceCompResource>(
                    sp,
                    Comp.CompType.Shader),
            refresh: true,
            logoScale: 1.15d),
        Sub(
            PageIds.InstanceSetup,
            SubPageIds.VersionSchematic,
            "Instance.Left.Schematics",
            "lucide/file-box",
            "resources",
            10,
            (sp, _) =>
                ActivatorUtilities.CreateInstance<PageInstanceCompResource>(
                    sp,
                    Comp.CompType.Schematic),
            refresh: true,
            logoScale: 0.85d),
        Sub(
            PageIds.InstanceSetup,
            SubPageIds.VersionServer,
            "Instance.Left.Servers",
            "lucide/server",
            "resources",
            11,
            (sp, _) => ActivatorUtilities.CreateInstance<PageInstanceServer>(sp),
            refresh: true,
            logoScale: 0.85d)
    ];

    /// <summary>只对 Java 版有意义的子页：加载器、JVM 设置、整合包导出，以及 rust-mc 不读的投影和服务器列表。</summary>
    private static readonly SubPageId[] _JavaEditionSubPages =
    [
        SubPageIds.VersionSetup,
        SubPageIds.VersionInstall,
        SubPageIds.VersionExport,
        SubPageIds.VersionModDisabled,
        SubPageIds.VersionSchematic,
        SubPageIds.VersionServer
    ];

    private static SubPageDescriptor[] VersionSavesSubPages { get; } =
    [
        Sub(
            PageIds.VersionSaves,
            SubPageIds.VersionSavesInfo,
            "Instance.Saves.Left.Info",
            "lucide/info",
            null,
            0,
            (sp, _) => ActivatorUtilities.CreateInstance<PageInstanceSavesInfo>(sp)),
        Sub(
            PageIds.VersionSaves,
            SubPageIds.VersionSavesDatapack,
            "Instance.Saves.Left.Datapack",
            "lucide/file-archive",
            null,
            1,
            (sp, _) => ActivatorUtilities.CreateInstance<PageInstanceSavesDatapack>(sp),
            () => PageInstanceSavesLeftViewModel.IsDatapackTabVisible,
            true)
    ];

    public IReadOnlyList<PageDescriptor> Pages { get; } =
    [
        new(
            PageIds.InstanceSelect,
            "Main.Title.InstanceSelect",
            null,
            null,
            300d,
            null,
            [],
            [],
            (sp, _) => ActivatorUtilities.CreateInstance<InstanceSelectHost>(sp)),
        new(
            PageIds.InstanceSetup,
            "Main.Title.InstanceSetup",
            null,
            null,
            210d,
            SubPageIds.VersionOverall,
            [
                new PageGroupDescriptor("game", "Instance.Left.Game", 0),
                new PageGroupDescriptor("resources", "Instance.Left.Resources", 1)
            ],
            JavaEdition.IsEnabled
                ? InstanceSubPages
                : [.. InstanceSubPages.Where(page => !_JavaEditionSubPages.Contains(page.Id))],
            (sp, descriptor) =>
                ActivatorUtilities.CreateInstance<InstanceSetupHost>(sp, descriptor)),
        new(
            PageIds.VersionSaves,
            "Main.Title.SaveManagement",
            null,
            null,
            210d,
            JavaEdition.IsEnabled ? SubPageIds.VersionSavesInfo : SubPageIds.VersionSavesDatapack,
            [],
            // 存档信息页读 level.dat，rust-mc 的世界没有这个文件
            JavaEdition.IsEnabled
                ? VersionSavesSubPages
                : [.. VersionSavesSubPages.Where(page => page.Id != SubPageIds.VersionSavesInfo)],
            (sp, descriptor) => ActivatorUtilities.CreateInstance<VersionSavesHost>(sp, descriptor))
    ];
}
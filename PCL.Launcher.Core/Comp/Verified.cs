using PCL.Core.App.Localization;
using PCL.Core.Minecraft.Verified;

namespace PCL;

public static partial class Comp
{
    /// <summary>
    ///     根据搜索请求获取工程列表，只包含兼容清单里的工程。需要基于加载器运行。
    ///     清单很短，所以按编号一次取全，再在本地筛选。
    /// </summary>
    public static void CompProjectsGet(Loading.LoaderTask<CompProjectRequest, int> task)
    {
        var request = task.input;
        if (request is null) return;
        var storage = request.storage;
        if (storage.results.Count != 0) return;

        var link = TryExtractSingleResourceLink(request.searchText);
        if (link is not null)
        {
            _AddSingleLinkResult(link, request, storage);
            return;
        }

        var catalog = VerifiedCatalogService.Current;
        var source = request.source & AvailableSources;
        var modrinthIds = source.HasFlag(CompSourceType.Modrinth)
            && GetVerifiedKind(request.type) is { } kind
            ? catalog.GetProjectIds(kind, false)
            : [];
        var curseForgeIds = source.HasFlag(CompSourceType.CurseForge)
            && GetVerifiedKind(request.type) is { } curseForgeKind
            ? catalog.GetProjectIds(curseForgeKind, true)
            : [];
        if (modrinthIds.Count == 0 && curseForgeIds.Count == 0)
            throw new Exception(
                Lang.Text("Download.Comp.List.NoVerified", GetCompTypeName(request.type)));

        var projects = new List<CompProject>();
        Exception? error = null;
        if (modrinthIds.Count != 0)
            try
            {
                projects.AddRange(
                    GameDownload
                        .DlModRequest<JsonArray>(
                            $"https://api.modrinth.com/v2/projects?ids=[\"{string.Join("\",\"", modrinthIds)}\"]")
                        .OfType<JsonObject>()
                        .Select(data => CacheProject(new CompProject(data))));
            }
            catch (Exception ex)
            {
                LauncherCommon.Log(ex, "Modrinth 获取失败");
                storage.errorMessage = Lang.Text("Download.Comp.List.Source.ModrinthUnavailable");
                error = ex;
            }

        task.Progress = 0.5;
        if (curseForgeIds.Count != 0)
            try
            {
                var response = GameDownload.DlModRequest<JsonObject>(
                    "https://api.curseforge.com/v1/mods",
                    "POST",
                    $"{{\"modIds\": [{string.Join(",", curseForgeIds)}]}}",
                    "application/json");
                projects.AddRange(
                    (response["data"] as JsonArray ?? [])
                    .OfType<JsonObject>()
                    .Select(data => CacheProject(new CompProject(data))));
            }
            catch (Exception ex)
            {
                LauncherCommon.Log(ex, "CurseForge 获取失败");
                storage.errorMessage =
                    Lang.Text("Download.Comp.List.Source.CurseForgeUnavailable");
                error = ex;
            }

        if (projects.Count == 0 && error is not null) throw error;

        var results = SelectVerifiedProjects(request, projects);
        if (task.IsAborted) throw new ThreadInterruptedException();
        if (results.Count == 0)
            throw new Exception(Lang.Text("Download.Comp.List.NoMatchingResults"));

        storage.curseForgeTotal = 0;
        storage.modrinthTotal = 0;
        storage.results.AddRange(results);
    }

    /// <summary>
    ///     去掉不在清单里的和重复的工程，按搜索文本和分类筛选，再排序。
    ///     不看游戏版本和加载器：清单里的文件都是对着 rust-mc 验证的。
    /// </summary>
    internal static List<CompProject> SelectVerifiedProjects(
        CompProjectRequest request,
        IEnumerable<CompProject> projects)
    {
        var selected = new List<CompProject>();
        foreach (var project in projects.OrderBy(project => project.FromCurseForge))
            if (GetVerifiedKind(project.Id) is not null
                && project.Type == request.type
                && project.HasCategory(request.tag)
                && VerifiedSearch.Matches(
                    request.searchText,
                    [
                        project.RawName,
                        project.TranslatedName,
                        project.Slug,
                        project.Description,
                        .. GetLocalizedTags(project.Tags)
                    ])
                && !selected.Any(project.IsLike))
                selected.Add(project);

        return request.sort switch
        {
            CompSortType.Newest or CompSortType.Updated =>
                [.. selected.OrderByDescending(project => project.LastUpdate)],
            CompSortType.Downloads or CompSortType.Follows =>
                [.. selected.OrderByDescending(project => project.DownloadCount)],
            _ =>
            [
                .. selected
                    .OrderByDescending(project => VerifiedSearch.Matches(
                        request.searchText,
                        [project.RawName, project.TranslatedName]))
                    .ThenByDescending(project => project.DownloadCount)
            ]
        };
    }

    /// <summary>
    ///     获取某个工程下验证过兼容的文件。
    ///     必须在工作线程执行，失败会抛出异常。
    /// </summary>
    public static List<CompFile> CompFilesGet(string projectId, bool fromCurseForge)
    {
        return GetVerifiedKind(projectId) is null
            ? []
            : SelectVerifiedFiles(CompFilesGetAll(projectId, fromCurseForge));
    }

    internal static List<CompFile> SelectVerifiedFiles(IEnumerable<CompFile> files)
    {
        var selected = new List<CompFile>();
        foreach (var file in files)
        {
            if (FindVerified(file) is not { } item) continue;
            file.Type = GetCompType(item.Kind);
            // 来源网站可能还写着别的版本，没有验证过
            file.GameVersions.Clear();
            file.GameVersions.Add(VerifiedCatalogService.Current.GameVersion);
            file.Dependencies.RemoveAll(id => GetVerifiedKind(id) is null);
            file.OptionalDependencies.RemoveAll(id => GetVerifiedKind(id) is null);
            selected.Add(file);
        }

        return selected;
    }

    /// <summary>文件在兼容清单里的条目；没有验证过时返回 null。</summary>
    public static VerifiedItem? FindVerified(CompFile file)
    {
        return VerifiedCatalogService.Current.FindRemoteFile(file.ProjectId, file.Id, file.Hash);
    }

    private static VerifiedKind? GetVerifiedKind(string projectId)
    {
        return VerifiedCatalogService.Current.GetProjectKind(projectId);
    }

    internal static VerifiedKind? GetVerifiedKind(CompType type)
    {
        return type switch
        {
            CompType.Mod => VerifiedKind.Mod,
            CompType.DataPack => VerifiedKind.DataPack,
            CompType.ResourcePack => VerifiedKind.ResourcePack,
            CompType.Shader => VerifiedKind.Shader,
            _ => null
        };
    }

    private static CompType GetCompType(VerifiedKind kind)
    {
        return kind switch
        {
            VerifiedKind.Mod => CompType.Mod,
            VerifiedKind.DataPack => CompType.DataPack,
            VerifiedKind.ResourcePack => CompType.ResourcePack,
            VerifiedKind.Shader => CompType.Shader,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null)
        };
    }
}

using System.Diagnostics;
using PCL.Core.App;
using PCL.Core.App.Localization;
using PCL.Core.Logging;
using PCL.Core.Minecraft.Java;
using PCL.Core.Minecraft.Profile;
using PCL.Core.Minecraft.Profile.Models;
using PCL.Core.Minecraft.RustMc;
using PCL.Core.Minecraft.Verified;
using PCL.Core.Minecraft.Watcher;

namespace PCL;

public static partial class GameLaunch
{
    private const int CrashLogLines = 15;

    /// <summary>客户端的兼容桥至少要这个版本的 Java。</summary>
    private const int RustMcJavaVersion = 25;

    /// <summary>这次启动给兼容桥用的 Java 目录；用不着或玩家自己指定过时是 null。</summary>
    private static string? _rustMcJavaHome;

    private static string _GetRustMcLogPath(McInstance instance)
    {
        return Path.Combine(instance.PathIndie, "logs", "client.log");
    }

    private static void _ValidateRustMc()
    {
        var instance = InstanceList.McMcInstanceSelected!;
        if (!RustMcGame.IsSupported(instance))
            throw new Exception(
                Lang.Text(
                    "Minecraft.Launch.RustMc.UnsupportedInstance",
                    instance.Name,
                    RustMcGame.GameVersion));

        var client = Config.Launch.RustMcClientPath;
        if (!string.IsNullOrEmpty(client) && !File.Exists(client))
            throw new Exception(Lang.Text("Minecraft.Launch.RustMc.ClientNotFound", client));
    }

    /// <summary>
    /// 客户端会刷新令牌并写回自己的账号文件，这时档案里的旧令牌已经失效，要在登录前收回新的。
    /// </summary>
    private static void _AdoptRustMcTokens()
    {
        var files = InstanceList
            .Instances
            .Append(InstanceList.McMcInstanceSelected!)
            .DistinctBy(instance => instance.PathInstance)
            .Select(instance => (Instance: instance, Path: RustMcGame.GetAccountPath(instance)))
            .Where(file => File.Exists(file.Path))
            .OrderBy(file => File.GetLastWriteTimeUtc(file.Path));
        var changed = false;
        foreach (var (instance, path) in files)
            try
            {
                if (RustMcAccountFile.Read(path) is not { } account)
                    continue;
                var known = States.Instance.RustMcAccountToken[instance.PathInstance];
                foreach (var profile in ProfileService.Profiles)
                {
                    if (!RustMcAccountFile.TryAdoptToken(account, profile, known))
                        continue;
                    States.Instance.RustMcAccountToken[instance.PathInstance] =
                        RustMcAccountFile.GetTokenHash(profile.AccessToken);
                    changed = true;
                    McLaunchLog($"已收回 rust-mc 刷新过的登录：{instance.Name}");
                    break;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                LauncherCommon.Log(ex, $"读取 rust-mc 账号文件失败：{path}");
            }

        if (changed)
            ProfileService.Save();
    }

    private static List<Loading.LoaderBase> _CreateRustMcLoaders()
    {
        return
        [
            mcLoginLoader,
            RustMcClientDownload.CreateLoader(LaunchStageGetRustMcId),
            RustMcModDownload.CreateLoader(LaunchStageGetRustMcModsId),
            new Loading.LoaderTask<int, int>(
                Lang.Text("Minecraft.Launch.Stage.GetJava"),
                _SelectRustMcJava)
            {
                ProgressWeight = 4d,
                Identifier = LaunchStageGetJavaId,
                DisplayNameFactory = () => Lang.Text("Minecraft.Launch.Stage.GetJava")
            },
            new Loading.LoaderCombo<string>(
                Lang.Text("Minecraft.Launch.Stage.CompleteFiles"),
                GameDownload.DlClientFix(
                    InstanceList.McMcInstanceSelected!,
                    false,
                    GameDownload.AssetsIndexExistsBehaviour.DownloadInBackground))
            {
                ProgressWeight = 15d,
                show = false,
                Identifier = LaunchStageCompleteFilesId,
                DisplayNameFactory = () => Lang.Text("Minecraft.Launch.Stage.CompleteFiles")
            },
            new Loading.LoaderTask<int, int>(
                Lang.Text("Minecraft.Launch.Stage.PreLaunch"),
                _ => _PrepareRustMcDirectory(InstanceList.McMcInstanceSelected!))
            {
                ProgressWeight = 1d,
                Identifier = LaunchStagePreLaunchId,
                DisplayNameFactory = () => Lang.Text("Minecraft.Launch.Stage.PreLaunch")
            },
            new Loading.LoaderTask<int, Process>(
                Lang.Text("Minecraft.Launch.Stage.StartProcess"),
                _RunRustMc)
            {
                ProgressWeight = 2d,
                Identifier = LaunchStageStartProcessId,
                DisplayNameFactory = () => Lang.Text("Minecraft.Launch.Stage.StartProcess")
            },
            new Loading.LoaderTask<Process, int>(
                Lang.Text("Minecraft.Launch.Stage.WaitWindow"),
                _WaitRustMc)
            {
                ProgressWeight = 1d,
                Identifier = LaunchStageWaitWindowId,
                DisplayNameFactory = () => Lang.Text("Minecraft.Launch.Stage.WaitWindow")
            },
            new Loading.LoaderTask<int, int>(
                Lang.Text("Minecraft.Launch.Stage.End"),
                _ => McLaunchEnd())
            {
                ProgressWeight = 1d,
                Identifier = LaunchStageEndId,
                DisplayNameFactory = () => Lang.Text("Minecraft.Launch.Stage.End")
            }
        ];
    }

    private static void _SelectRustMcJava(Loading.LoaderTask<int, int> task)
    {
        _rustMcJavaHome = null;
        var directory = InstanceList.McMcInstanceSelected!.PathIndie;
        if (RustMcGame.HasOwnJava(directory)
            || !RustMcGame.NeedsJava(
                directory,
                VerifiedCatalogService.Current,
                LocalComp.GetSha512))
            return;

        lock (JavaRuntime.JavaLock)
        {
            var java = SelectJava();
            if (java is null)
            {
                if (!JavaRuntime.JavaDownloadConfirm($"Java {RustMcJavaVersion}"))
                    throw new CancelledException();
                _DownloadJava(task, RustMcJavaVersion.ToString());
                if (task.IsAborted)
                    return;
                java = SelectJava()
                    ?? throw new Exception(Lang.Text("Minecraft.Launch.Error.NoJava"));
            }

            McLaunchLog($"兼容桥用的 Java：{java}");
            _rustMcJavaHome = Path.GetDirectoryName(
                Path.TrimEndingDirectorySeparator(java.Installation.JavaFolder));
        }

        static JavaEntry? SelectJava() =>
            JavaRuntime.JavaSelect(
                new Version(RustMcJavaVersion, 0, 0, 0),
                new Version(999, 999, 999, 999),
                enforceVersionRange: true);
    }

    private static void _PrepareRustMcDirectory(McInstance instance)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_GetRustMcLogPath(instance))!);
        if (string.IsNullOrEmpty(Config.Launch.RustMcClientPath)
            && RustMcClientDownload.Store.GetInstalled() is { } client)
            RustMcClientStore.CopyPresets(client, instance.PathIndie);

        var path = RustMcGame.GetAccountPath(instance);
        if (RustMcClientDownload.TakesPlayerArguments)
        {
            if (!RustMcPlayer.IsValidName(ProfileService.Current?.UserName))
                throw new Exception(
                    Lang.Text(
                        "Minecraft.Launch.RustMc.InvalidPlayerId",
                        ProfileService.Current?.UserName));
        }
        else if (ProfileService.Current is { } profile && RustMcAccountFile.IsSupported(profile))
        {
            RustMcAccountFile.Write(path, profile);
            States.Instance.RustMcAccountToken[instance.PathInstance] =
                RustMcAccountFile.GetTokenHash(profile.AccessToken);
            return;
        }

        // 换成离线档案或不读这个文件的客户端后，清掉启动器以前交过去的登录；玩家在游戏里自己登录的留着
        if (RustMcAccountFile.Read(path) is { } account
            && ProfileService.Profiles.Any(other => RustMcAccountFile.IsFor(account, other)))
        {
            File.Delete(path);
            States.Instance.RustMcAccountToken[instance.PathInstance] = "";
        }

        if (ProfileService.Current?.ProfileType == ProfileType.Microsoft)
            LauncherUi.Interaction?.ShowHint(
                Lang.Text("Minecraft.Launch.RustMc.MicrosoftUnsupported"));
    }

    private static void _RunRustMc(Loading.LoaderTask<int, Process> loader)
    {
        var instance = InstanceList.McMcInstanceSelected!;
        var instanceArguments = Config.Instance.GameArgs[instance.PathInstance];
        var arguments = new RustMcCommandLine(
            instance.PathIndie,
            $"{instance.PathInstance}{instance.Name}.jar",
            _GetRustMcLogPath(instance))
        {
            World = currentLaunchOptions?.WorldName,
            Player = RustMcClientDownload.TakesPlayerArguments
                ? RustMcPlayer.FromProfile(ProfileService.Current!)
                : null,
            ExtraArguments = string.IsNullOrEmpty(instanceArguments)
                ? Config.Launch.GameArgs
                : instanceArguments
        };

        var client = RustMcClientDownload.ExecutablePath
            ?? throw new Exception(Lang.Text("Minecraft.Launch.RustMc.ReleaseUnavailable"));

        // 不重定向输出：启动器先退出时，断开的管道会让客户端崩溃。输出由 --log 写进文件
        var startInfo = new ProcessStartInfo(client, arguments.ToArguments())
        {
            WorkingDirectory = instance.PathIndie,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        if (_rustMcJavaHome is not null)
            startInfo.Environment["JAVA_HOME"] = _rustMcJavaHome;
        var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("系统没有返回新进程");
        McLaunchLog($"已启动 rust-mc（{process.Id}）：{startInfo.FileName} {arguments}");
        if (loader.IsAborted)
        {
            McLaunchLog("由于取消启动，已强制结束游戏进程");
            process.Kill();
            return;
        }

        loader.output = process;
        mcLaunchProcess = process;
        _ApplyProcessPriority(process);
    }

    private static void _WaitRustMc(Loading.LoaderTask<Process, int> loader)
    {
        var instance = InstanceList.McMcInstanceSelected!;
        var session = GameWatcherService.StartSession(
            loader.input ?? throw new InvalidOperationException("加载器输入为空"),
            new GameSessionOptions
            {
                Metadata = new GameSessionMetadata(
                    instance.Name,
                    instance.Info.ToString(),
                    instance.releaseTime,
                    instance.PathInstance,
                    instance.PathIndie),
                ReadOutput = false,
                ReportProgress = value => loader.Progress = value,
                AbortToken = loader.AbortedToken
            },
            e => _ShowRustMcCrash(instance, e));
        mcLaunchWatcher = session;

        while (session.State == GameSessionState.Loading)
            Thread.Sleep(100);
        if (session.State == GameSessionState.Crashed)
            throw new UserAlreadyNotifiedException();
    }

    private static void _ShowRustMcCrash(McInstance instance, GameSessionCrashedEventArgs e)
    {
        LauncherCommon.RunInNewThread(
            () =>
            {
                var logPath = _GetRustMcLogPath(instance);
                IReadOnlyList<string> tail = [];
                try
                {
                    tail = RustMcLog.ReadTail(logPath, CrashLogLines);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    LauncherCommon.Log(ex, $"读取 rust-mc 日志失败：{logPath}");
                }

                var choice = LaunchUi.ShowMessageBox(
                    Lang.Text(
                        "Minecraft.Launch.RustMc.Crash.Message",
                        e.ExitCode?.ToString() ?? "?",
                        logPath,
                        LogFilter.FilterAccessToken(string.Join('\n', tail), '*')),
                    Lang.Text("Minecraft.Launch.RustMc.Crash.Title"),
                    Lang.Text("Minecraft.Launch.RustMc.Crash.OpenLog"),
                    Lang.Text("Common.Action.Close"),
                    isWarn: true);
                if (choice == 1)
                    LaunchUi.OpenExplorer(logPath);
            },
            "rust-mc Crash");
    }
}

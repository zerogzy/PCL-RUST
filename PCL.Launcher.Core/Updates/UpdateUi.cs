using PCL.Core.Platform;

namespace PCL;

/// <summary>更新业务向 UI 层发出的通知。</summary>
public interface IUpdateUi
{
    int ShowMessageBox(
        string caption,
        string? title = null,
        string? button1 = null,
        string? button2 = "",
        string? button3 = "",
        bool isWarn = false,
        Action? button1Action = null,
        Action? button2Action = null,
        Action? button3Action = null);

    void ShowHint(string text, NotificationType type = NotificationType.Info);
    void NavigateSetupUpdate();
    void ShowUpdateRestartButton(string tooltipKey, params object?[] args);
    void RefreshDownloadButton();
    void UpdateSetupButton(string textKey, bool enabled, params object?[] args);
    /// <summary>退出，让更新程序替换正在用的 exe。可以在任何线程调用。</summary>
    void ExitApplication();
}

public static class UpdateUi
{
    public static IUpdateUi? Current => ApplicationRuntime.GetService<IUpdateUi>();
}

/// <summary>公告按钮动作的处理者。</summary>
public interface IAnnouncementActionHandler
{
    void Execute(string command, string? parameter);
}

public static class AnnouncementActions
{
    public static IAnnouncementActionHandler? Current =>
        ApplicationRuntime.GetService<IAnnouncementActionHandler>();
}
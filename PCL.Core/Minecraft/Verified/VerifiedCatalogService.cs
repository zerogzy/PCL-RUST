using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using PCL.Core.App.IoC;
using PCL.Core.IO.Net;

namespace PCL.Core.Minecraft.Verified;

/// <summary>提供当前的兼容清单：先用编译时内嵌的，启动后从 rust-mc 仓库刷新，取不到就继续用内嵌的。</summary>
[LifecycleScope("verified-catalog", "兼容清单")]
[LifecycleService(LifecycleState.Running)]
public sealed partial class VerifiedCatalogService
{
    private const string ResourceName = "PCL.Core.verified.json";
    private const string RemoteUrl =
        "https://raw.githubusercontent.com/zerogzy/rust-mc/main/compat/verified.json";
    private const int MaxBytes = 4 * 1024 * 1024;

    private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(15);
    private static readonly Lazy<VerifiedCatalog> _Embedded = new(_LoadEmbedded);
    private static VerifiedCatalog? _refreshed;

    public static VerifiedCatalog Current => Volatile.Read(ref _refreshed) ?? _Embedded.Value;

    [LifecycleStart]
    private static async Task _StartAsync()
    {
        try
        {
            using var timeout = new CancellationTokenSource(_Timeout);
            var catalog = await LoadAsync(_DownloadAsync, timeout.Token).ConfigureAwait(false);
            Volatile.Write(ref _refreshed, catalog);
            Context.Info($"兼容清单已刷新，共 {catalog.Items.Count} 项");
        }
        catch (Exception ex) when (ex
                                       is HttpRequestException
                                       or OperationCanceledException
                                       or IOException)
        {
            Context.Warn($"兼容清单刷新失败，使用内嵌的 {_Embedded.Value.Items.Count} 项", ex);
        }
    }

    /// <summary>下载并解析清单。空清单视为无效，避免仓库里的误操作清空全部资源页。</summary>
    public static async Task<VerifiedCatalog> LoadAsync(
        Func<CancellationToken, Task<string>> download,
        CancellationToken cancellationToken)
    {
        var catalog = VerifiedCatalog.Parse(
            await download(cancellationToken).ConfigureAwait(false));
        return catalog.Items.Count == 0
            ? throw new InvalidDataException("兼容清单是空的")
            : catalog;
    }

    private static async Task<string> _DownloadAsync(CancellationToken cancellationToken)
    {
        using var client = NetworkService.GetClient();
        client.MaxResponseContentBufferSize = MaxBytes;
        return await client.GetStringAsync(RemoteUrl, cancellationToken).ConfigureAwait(false);
    }

    private static VerifiedCatalog _LoadEmbedded()
    {
        using var stream =
            typeof(VerifiedCatalogService).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"未找到内嵌的兼容清单：{ResourceName}");
        using var reader = new StreamReader(stream);
        return VerifiedCatalog.Parse(reader.ReadToEnd());
    }
}

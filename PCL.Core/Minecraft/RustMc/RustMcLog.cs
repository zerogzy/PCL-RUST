using System.Collections.Generic;
using System.IO;

namespace PCL.Core.Minecraft.RustMc;

/// <summary>rust-mc 客户端经 <c>--log</c> 写出的日志。</summary>
public static class RustMcLog
{
    /// <summary>读最后几行非空的内容，给崩溃提示用。文件可能还被客户端开着；没有文件时返回空。</summary>
    public static IReadOnlyList<string> ReadTail(string path, int count)
    {
        if (!File.Exists(path)) return [];

        using var stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        var tail = new Queue<string>(count);
        while (reader.ReadLine() is { } line)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            if (tail.Count == count) tail.Dequeue();
            tail.Enqueue(line);
        }

        return [.. tail];
    }
}

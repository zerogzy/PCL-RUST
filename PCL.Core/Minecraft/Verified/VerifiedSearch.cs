using System;
using System.Collections.Generic;
using System.Linq;

namespace PCL.Core.Minecraft.Verified;

public static class VerifiedSearch
{
    /// <summary>用空白分开的每个词都要出现在某个字段里，不分大小写。空的搜索匹配全部。</summary>
    public static bool Matches(string? query, IEnumerable<string?> fields)
    {
        var words = (query ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return true;
        var texts = fields.OfType<string>().ToList();
        return words.All(word =>
            texts.Any(text => text.Contains(word, StringComparison.OrdinalIgnoreCase)));
    }
}

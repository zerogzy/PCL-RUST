using PCL.Core.App;
using PCL.Core.Minecraft.Verified;
using PCL.Core.Utils;
using PCL.Core.Utils.Exts;
using static PCL.Comp;

namespace PCL;

public static partial class LocalComp
{
    /// <summary>文件的 SHA-512，算过的从缓存取。</summary>
    internal static string GetSha512(string path)
    {
        return HashCache.Value.GetSHA512Async(path).GetAwaiter().GetResult();
    }

    public partial class LocalCompFile
    {
        public delegate void OnCompUpdateEventHandler(LocalCompFile sender);

        public List<string> ChangelogUrls = [];
        public CompFile CompFile = null!;
        public bool CompLoaded;

        private uint? _curseForgeHash;

        public CompProject? Comp
        {
            get;
            set
            {
                field = value;
                OnCompUpdate?.Invoke(this);
            }
        }

        public CompFile UpdateFile
        {
            get;
            set
            {
                field = value;
                OnCompUpdate?.Invoke(this);
            }
        } = null!;

        public bool CanUpdate =>
            IsUpdateVerified
            && !Config.Preference.Hide.FunctionModUpdate
            && !IsUpdateDisabled
            && ChangelogUrls.Count != 0;

        /// <summary>要更新到的文件在兼容清单里。来源上的新版本没验证过时不提示更新。</summary>
        internal bool IsUpdateVerified => UpdateFile is not null && FindVerified(UpdateFile) is not null;

        /// <summary>内容不在兼容清单里。只用来标出来，不影响启用和删除。</summary>
        public bool IsUnverified { get; private set; }

        internal void CheckVerified(VerifiedCatalog catalog, CompType type)
        {
            IsUnverified = !IsVerifiedContent(catalog, GetSha512(path), type);
        }

        // 类别也要一致：数据包放进 mods 里，游戏不会读
        internal static bool IsVerifiedContent(
            VerifiedCatalog catalog,
            string sha512,
            CompType type)
        {
            return catalog.FindBySha512(sha512) is { } item && item.Kind == GetVerifiedKind(type);
        }

        private static bool IsUpdateDisabled =>
            LauncherState.SelectedInstance is { } instance
            && Config.Instance.DisableModUpdate[instance.PathInstance];

        public uint CurseForgeHash
        {
            get
            {
                if (_curseForgeHash is null)
                {
                    var buf = HashCache
                        .Value.GetMurmurHash2Async(path)
                        .GetAwaiter()
                        .GetResult()
                        .HexToBytes();
                    _curseForgeHash = BitConverter.ToUInt32(buf);
                }

                return (uint)_curseForgeHash;
            }
        }

        public string ModrinthHash
        {
            get
            {
                field ??= HashCache.Value.GetSHA1Async(path).GetAwaiter().GetResult();
                return field;
            }
        }

        public event OnCompUpdateEventHandler? OnCompUpdate;

        /// <summary>
        ///     将网络信息保存为 Json。
        /// </summary>
        public JsonObject ToJson()
        {
            var json = new JsonObject();
            if (Comp is not null)
                json.Add(nameof(Comp), Comp.ToJson());

            json.Add(
                nameof(ChangelogUrls),
                new JsonArray([.. ChangelogUrls.Select(s => (JsonNode)s)]));
            json.Add(nameof(CompLoaded), CompLoaded);

            if (CompFile is not null)
                json.Add(nameof(CompFile), CompFile.ToJson());
            if (UpdateFile is not null)
                json.Add(nameof(UpdateFile), UpdateFile.ToJson());

            return json;
        }

        /// <summary>
        ///     从 Json 中读取网络信息。
        /// </summary>
        public void FromJson(JsonObject json)
        {
            CompLoaded = json[nameof(CompLoaded)]?.ToObject<bool>() ?? false;
            if (json[nameof(Comp)] is JsonObject compJson)
                Comp = CacheProject(new CompProject(compJson));
            if (json.ContainsKey(nameof(ChangelogUrls)))
                ChangelogUrls = json[nameof(ChangelogUrls)]?.ToObject<List<string>>() ?? [];
            if (json[nameof(CompFile)] is JsonObject compFileJson)
                CompFile = new CompFile(compFileJson, CompType.Mod);
            if (json[nameof(UpdateFile)] is JsonObject updateFileJson)
                UpdateFile = new CompFile(updateFileJson, CompType.Mod);
        }

        public override string ToString()
        {
            return $"{State} - {path}";
        }

        public override bool Equals(object? obj)
        {
            var target = obj as LocalCompFile;
            return target is not null && path == target.path;
        }

        public override int GetHashCode()
        {
            return StringComparer.Ordinal.GetHashCode(path);
        }
    }
}
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Ripple;

// v1 used library.json with absolute rule targets. v2 has a distinct catalog
// name so removing the manifest cannot downgrade checksum verification.
internal static class LibraryBackup
{
    const string Catalog = "catalog.json", Manifest = "manifest.json", Legacy = "library.json";
    const int MetadataLimit = 16 << 20, MaxAssets = 50000;
    const long AudioLimit = 4L << 30, TotalLimit = 64L << 30;
    static readonly JsonSerializerOptions Json = new() { AllowDuplicateProperties = false };
    sealed record Index(int Version, Dictionary<string, string> Sha256);
    internal sealed record Result(Library Data, bool OutputMissing, int UnlinkedRules);
    static IEnumerable<Clip> All(Library data) => data.Clips.Concat(data.Trash.Select(t => t.Clip));

    static void Require(bool ok, string reason)
    {
        if (!ok) throw new InvalidDataException(reason);
    }

    // Never use an archive entry as an OS filename, even in the staging directory.
    static string Extension(string name, bool cover)
    {
        string folder = cover ? "covers/" : "audio/";
        Require(name != null && name.StartsWith(folder, StringComparison.Ordinal) &&
            Regex.IsMatch(name[folder.Length..], @"\A[0-9]{6}\.[a-z0-9]{1,10}\z"), "备份中的文件标识无效");
        string extension = Path.GetExtension(name!);
        Require(cover ? extension is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif"
            : extension is ".mp3" or ".wav" or ".aac" or ".m4a" or ".flac" or ".wma" or ".mp4"
                or ".ogg" or ".opus" or ".aiff" or ".aif" or ".aifc" or ".webm" or ".m4b" or ".wmv",
            cover ? "不支持此封面格式" : "音频格式无法移植，请转为 WAV 后再备份");
        return extension;
    }

    static void CheckSize(string name, long size, ref long total)
    {
        long limit = name.StartsWith("covers/", StringComparison.Ordinal) ? MetadataLimit : AudioLimit;
        Require(size > 0 && size <= limit && size <= TotalLimit - total, "文件为空或超过备份容量限制");
        total += size;
    }

    // Legacy archives have no manifest. Verify the ZIP CRC as well, even
    // when DeflateStream can still decode a damaged payload.
    static readonly uint[] CrcTable = Enumerable.Range(0, 256).Select(i =>
    {
        uint value = (uint)i;
        for (int j = 0; j < 8; j++)
            value = (value >> 1) ^ ((value & 1) == 0 ? 0u : 0xedb88320u);
        return value;
    }).ToArray();

    // Compute while streaming. Do not trust ZIP length fields to bound writes.
    static string Transfer(Stream source, Stream destination, long length, uint? expectedCrc = null)
    {
        uint crc = uint.MaxValue;
        using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] buffer = System.Buffers.ArrayPool<byte>.Shared.Rent(65536);
        try
        {
            while (length > 0)
            {
                int n = source.Read(buffer, 0, (int)Math.Min(buffer.Length, length));
                Require(n != 0, "备份文件截断");
                if (expectedCrc.HasValue)
                    for (int i = 0; i < n; i++) crc = CrcTable[(byte)(crc ^ buffer[i])] ^ (crc >> 8);
                digest.AppendData(buffer, 0, n);
                destination.Write(buffer, 0, n);
                length -= n;
            }
            Require(source.ReadByte() == -1, "文件大小与记录不符");
            Require(!expectedCrc.HasValue || ~crc == expectedCrc, "ZIP 校验失败");
            return Convert.ToHexString(digest.GetHashAndReset());
        }
        finally { System.Buffers.ArrayPool<byte>.Shared.Return(buffer); }
    }

    static void CheckMedia(string path, bool cover)
    {
        try
        {
            if (cover)
            {
                using var file = File.OpenRead(path);
                var frame = BitmapFrame.Create(file, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnDemand);
                Require(frame.PixelWidth > 0 && frame.PixelHeight > 0 &&
                    (long)frame.PixelWidth * frame.PixelHeight <= 64000000, "封面尺寸无效");
                frame.CopyPixels(new Int32Rect(0, frame.PixelHeight - 1, 1, 1), new byte[32], 32, 0);
            }
            else
            {
                using var reader = new AudioFileReader(path);
                Require(reader.Read(new float[1024], 0, 1024) > 0, "音频没有可解码的内容");
            }
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            throw new InvalidDataException(cover ? "无法解码封面" : "无法解码音频，请检查文件和系统解码器", e);
        }
    }

    internal static void WriteExport(string destination, string root, Action<Stream> write)
    {
        string target = Path.GetFullPath(destination);
        string folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)) + Path.DirectorySeparatorChar;
        Require(!target.StartsWith(folder, StringComparison.OrdinalIgnoreCase), "请选择 Ripple 数据目录以外的位置");
        string pending = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        var pendingFile = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (var output = pendingFile)
            {
                write(output);
                output.Flush(true);
            }
            File.Move(pending, target, true);
        }
        finally { File.Delete(pending); }
    }

    // Take the snapshot on the UI thread. The worker owns only this detached copy.
    internal static void Create(Library snapshot, string destination, string root)
    {
        Validate(snapshot);
        var audio = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var covers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        int count = 0;
        string Add(string path, bool cover)
        {
            string full = Path.GetFullPath(path);
            Require(!string.Equals(full, Path.GetFullPath(destination), StringComparison.OrdinalIgnoreCase), "备份不能覆盖源文件");
            var files = cover ? covers : audio;
            if (files.TryGetValue(full, out var existing)) return existing;
            Require(count < MaxAssets, "备份文件数量超限");
            string key = $"{(cover ? "covers" : "audio")}/{count++:D6}{Path.GetExtension(full).ToLowerInvariant()}";
            Extension(key, cover);
            files.Add(full, key);
            return key;
        }

        foreach (var clip in All(snapshot))
        {
            clip.File = Add(clip.File, false);
            if (!string.IsNullOrEmpty(clip.Cover)) clip.Cover = Add(clip.Cover, true);
            clip.ImportedFrom = null;
            clip.SourceIdentity = clip.Owned = null;
        }
        snapshot.Trash = snapshot.Trash.ConvertAll(t => t with { Original = null });
        snapshot.Rules = snapshot.Rules.ConvertAll(rule =>
        {
            if (rule.Action != SpeechAction.Play) return rule;
            if (rule.Target == "" && !rule.Enabled) return rule;
            if (!audio.TryGetValue(Path.GetFullPath(rule.Target), out var id))
                throw new InvalidDataException("有播放口令未关联有效音效，请先重新选择音效或移除该口令");
            return rule with { Target = id };
        });

        WriteExport(destination, root, stream =>
        {
            using var zip = new ZipArchive(stream, ZipArchiveMode.Create, true);
            var hashes = new Dictionary<string, string>();
            long total = 0;
            foreach (var (path, id) in audio.Concat(covers))
            {
                using var input = File.OpenRead(path);
                CheckSize(id, input.Length, ref total);
                CheckMedia(path, id.StartsWith("covers/", StringComparison.Ordinal));
                using var output = zip.CreateEntry(id, CompressionLevel.Fastest).Open();
                hashes.Add(id, Transfer(input, output, input.Length));
            }
            void Metadata(string name, object value)
            {
                byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(value, Json);
                Require(bytes.Length <= MetadataLimit, "备份配置过大");
                using var output = zip.CreateEntry(name).Open();
                output.Write(bytes);
                if (name == Catalog) hashes.Add(name, Convert.ToHexString(SHA256.HashData(bytes)));
            }
            Metadata(Catalog, snapshot);
            Metadata(Manifest, new Index(2, hashes));
        });
    }

    static void Validate(Library data)
    {
        if (data.Clips == null || data.Trash == null || data.Trash.Any(t => t?.Clip == null) ||
            data.Clips.Any(c => c == null) || data.Rules == null || data.Voices == null ||
            data.LastApp == null || data.VoiceChanges == null || data.Actions == null || data.Actions.Values.Any(k => k?.Key == null || k.Scope == null) ||
            data.AppLevels == null || data.Favorites == null || data.Favorites.Contains(null!) ||
            data.Panic == null || data.Ptt == null || data.Output == null || data.Palette == null || data.Appearance == null)
            throw new InvalidDataException("备份配置不完整");
        foreach (var c in All(data))
            Require(!string.IsNullOrWhiteSpace(c.File) && c.Hotkey != null && c.Notes != null, "音效信息不完整");
        Require(data.LibraryVersion is >= 0 and <= 2, "此备份需要更新版本的 Ripple");
        int rules = data.Rules.Count, voices = data.Voices.Count;
        data.Groups = [.. data.GroupNames()];
        data.ValidateSpeech();
        Require(data.Rules.Count == rules && data.Voices.Count == voices &&
            data.Rules.All(r => r.Scope != null && r.Aliases != null), "口令或音色无效");
        data.App = Math.Clamp(data.App, 0, 1.5f);
        data.Send = Math.Clamp(data.Send, 0, 1.5f);
        data.Monitor = Math.Clamp(data.Monitor, 0, 1.5f);
        data.MiniAlpha = Math.Clamp(data.MiniAlpha, .35, 1);
    }

    static byte[] ReadMetadata(ZipArchiveEntry entry)
    {
        Require(entry.Length is > 0 and <= MetadataLimit, "备份配置大小无效");
        using var stream = entry.Open();
        using var buffer = new MemoryStream((int)entry.Length);
        Transfer(stream, buffer, entry.Length, entry.Crc32);
        return buffer.ToArray();
    }

    internal static Result Restore(string package, string root, IReadOnlyCollection<string> outputs, Library? pending = null)
    {
        root = Path.GetFullPath(root);
        using var zip = ZipFile.OpenRead(package);
        Require(zip.Entries.Count <= MaxAssets + 2, "备份文件数量超限");
        var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in zip.Entries)
            Require(entries.TryAdd(e.FullName, e), "备份包含重复文件");
        bool legacy = entries.ContainsKey(Legacy);
        ZipArchiveEntry Get(string name) => entries.TryGetValue(name, out var e) && e.FullName == name
            ? e : throw new InvalidDataException("备份缺少必要文件");
        var bytes = ReadMetadata(Get(legacy ? Legacy : Catalog));
        Library data;
        Index? index = null;
        try
        {
            if (!legacy)
            {
                index = JsonSerializer.Deserialize<Index>(ReadMetadata(Get(Manifest)), Json);
                Require(index is { Version: 2, Sha256: not null } &&
                    index.Sha256.GetValueOrDefault(Catalog) == Convert.ToHexString(SHA256.HashData(bytes)), "备份版本不支持或配置校验失败");
            }
            using var doc = JsonDocument.Parse(bytes);
            Require(doc.RootElement.ValueKind == JsonValueKind.Object, "备份配置无效");
            foreach (string field in new[] { "Clips", "Trash", "Actions", "Rules", "Voices", "LibraryVersion", "Output", "Panic" })
                Require(doc.RootElement.TryGetProperty(field, out _), "缺少备份配置项");
            data = doc.Deserialize<Library>(Json) ?? throw new InvalidDataException("备份配置为空");
            Validate(data);
        }
        catch (JsonException e) { throw new InvalidDataException("备份配置损坏", e); }

        var assets = new Dictionary<string, (bool Cover, string File)>(StringComparer.Ordinal);
        long total = 0;
        void Expect(string name, bool cover)
        {
            string ext = Extension(name, cover);
            if (assets.ContainsKey(name)) return;
            CheckSize(name, Get(name).Length, ref total);
            assets.Add(name, (cover, Guid.NewGuid().ToString("N") + ext));
        }
        foreach (var clip in All(data))
        {
            Expect(clip.File, false);
            if (!string.IsNullOrEmpty(clip.Cover)) Expect(clip.Cover, true);
        }
        Require(entries.Count == assets.Count + (legacy ? 1 : 2) &&
            (legacy || index!.Sha256!.Count == assets.Count + 1), "备份文件列表与配置不符");

        // Legacy archives lost the original path-to-asset mapping. Never guess a
        // match by display name or allow an absolute path to select local audio.
        int unlinked = 0;
        string Local(string id)
        {
            var item = assets[id];
            return Path.Combine(root, item.Cover ? "Covers" : "Sounds", item.File);
        }
        data.Rules = data.Rules.ConvertAll(rule =>
        {
            if (rule.Action != SpeechAction.Play || (!rule.Enabled && rule.Target == "")) return rule;
            if (assets.TryGetValue(rule.Target, out var asset) && !asset.Cover)
                return rule with { Target = Local(rule.Target) };
            Require(legacy, "播放口令引用了不存在的音效");
            unlinked++;
            return rule with { Target = "", Enabled = false };
        });
        bool missing = data.Output != "" && !outputs.Contains(data.Output, StringComparer.OrdinalIgnoreCase);
        if (missing) data.Output = "";
        data.LibraryVersion = 2;

        var staging = Directory.CreateTempSubdirectory("Ripple-restore-");
        try
        {
            foreach (var (id, item) in assets)
            {
                var entry = Get(id);
                string path = Path.Combine(staging.FullName, item.File);
                using var input = entry.Open();
                using (var output = File.Create(path))
                {
                    string hash = Transfer(input, output, entry.Length, legacy ? entry.Crc32 : null);
                    Require(legacy || index!.Sha256!.GetValueOrDefault(id) == hash, "音频或封面校验失败");
                }
                CheckMedia(path, item.Cover);
            }
            // Preserve unsaved edits only after the incoming package passed every check.
            pending?.Save(Path.Combine(root, "library.json"));
            var copies = assets.Keys.Select(id => (Path.Combine(staging.FullName, assets[id].File), Local(id)));
            Commit(data, root, copies, Local);
            return new(data, missing, unlinked);
        }
        finally
        {
            try { staging.Delete(true); }
            catch (IOException e) { Debug.WriteLine(e); }
            catch (UnauthorizedAccessException e) { Debug.WriteLine(e); }
        }
    }

    static void Commit(Library data, string root, IEnumerable<(string Source, string Destination)> files, Func<string,string> local)
    {
        var created = new List<string>();
        var folders = new Stack<string>();
        void EnsureFolder(string folder)
        {
            if (!Directory.Exists(folder))
            {
                Directory.CreateDirectory(folder);
                folders.Push(folder);
            }
            Require(!File.GetAttributes(folder).HasFlag(FileAttributes.ReparsePoint), "恢复目录不能是链接");
        }
        try
        {
            EnsureFolder(root);
            foreach (var (source, destination) in files)
            {
                EnsureFolder(Path.GetDirectoryName(destination)!);
                using var input = File.OpenRead(source);
                using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                created.Add(destination);
                input.CopyTo(output);
                output.Flush(true);
            }
            foreach (var clip in All(data))
            {
                clip.File = local(clip.File);
                if (!string.IsNullOrEmpty(clip.Cover)) clip.Cover = local(clip.Cover);
                clip.ImportedFrom = null;
                clip.SourceIdentity = null;
                clip.Owned = AudioIdentity.Inspect(clip.File) ?? throw new IOException("无法确认音频文件身份");
                Require(Library.Validate(clip), "音效元数据无效");
            }
            data.Trash = data.Trash.ConvertAll(t => t with { Original = t.Clip.Owned });
            // Last fallible operation. Library.Save flushes to a sibling file and
            // atomically replaces the index, keeping the previous library.json.bak.
            data.Save(Path.Combine(root, "library.json"));
        }
        catch
        {
            foreach (var path in created)
                try { File.Delete(path); } catch (Exception e) { Debug.WriteLine(e); }
            foreach (var folder in folders)
                try { Directory.Delete(folder); } catch (Exception e) { Debug.WriteLine(e); }
            throw;
        }
    }
}

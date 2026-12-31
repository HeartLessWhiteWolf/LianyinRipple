using System.IO.Compression;
using System.Text.Json;

namespace Ripple;

// Portable archive. Only names generated here are accepted on restore; no archive path is extracted.
internal static class LibraryBackup
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    internal static void Create(Library source, string destination)
    {
        string target = Path.GetFullPath(destination);
        if (target.StartsWith(Path.GetFullPath(Library.Root) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new IOException("请将备份保存在数据目录以外");
        var snapshot = source.Snapshot();
        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var entries = snapshot.Clips.Concat(snapshot.Trash.Select(t => t.Clip));
        int number = 0;
        foreach (var clip in entries)
        {
            if (!File.Exists(clip.File)) throw new FileNotFoundException("音效文件缺失，备份未创建", clip.File);
            if (!files.TryGetValue(clip.File, out var name))
                files[clip.File] = name = $"audio/{number++:D6}{Path.GetExtension(clip.File).ToLowerInvariant()}";
            clip.File = name;
            clip.ImportedFrom = null;
            clip.SourceIdentity = null;
            clip.Owned = null;
            if (!string.IsNullOrEmpty(clip.Cover))
            {
                if (!File.Exists(clip.Cover)) throw new FileNotFoundException("封面文件缺失，备份未创建", clip.Cover);
                if (!files.TryGetValue(clip.Cover, out name))
                    files[clip.Cover] = name = $"covers/{number++:D6}{Path.GetExtension(clip.Cover).ToLowerInvariant()}";
                clip.Cover = name;
            }
        }
        string pending = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var archive = ZipFile.Open(pending, ZipArchiveMode.Create))
            {
                using (var stream = archive.CreateEntry("library.json").Open())
                    JsonSerializer.Serialize(stream, snapshot, Json);
                foreach (var pair in files)
                    archive.CreateEntryFromFile(pair.Key, pair.Value, CompressionLevel.Optimal);
            }
            File.Move(pending, target, true);
        }
        finally { if (File.Exists(pending)) File.Delete(pending); }
    }

    internal static Library Restore(string archivePath, string root)
    {
        using var zip = ZipFile.OpenRead(archivePath);
        var config = zip.GetEntry("library.json") ?? throw new InvalidDataException("备份缺少配置");
        if (config.Length > 16 * 1024 * 1024) throw new InvalidDataException("配置过大");
        Library data;
        using (var input = config.Open())
            data = JsonSerializer.Deserialize<Library>(input) ?? throw new InvalidDataException("备份配置为空");
        if (data.Clips == null || data.Trash == null) throw new InvalidDataException("备份列表不完整");
        data.Actions ??= new();
        data.AppLevels ??= new();
        data.Favorites ??= new();
        data.ValidateSpeech();
        data.App = Math.Clamp(data.App, 0, 1.5f);
        data.Send = Math.Clamp(data.Send, 0, 1.5f);
        data.Monitor = Math.Clamp(data.Monitor, 0, 1.5f);
        data.Output ??= "";
        data.Panic ??= "";
        data.Ptt ??= "";
        var clips = data.Clips.Concat(data.Trash.Select(t => t.Clip)).ToArray();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var clip in clips)
        {
            if (clip == null) throw new InvalidDataException("备份音效无效");
            names.Add(CheckName(clip.File, "audio/"));
            if (!string.IsNullOrEmpty(clip.Cover)) names.Add(CheckName(clip.Cover, "covers/"));
        }
        var locations = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string name in names)
        {
            var entry = zip.GetEntry(name) ?? throw new InvalidDataException("备份文件缺失：" + name);
            if (entry.Length > 4L * 1024 * 1024 * 1024) throw new InvalidDataException("备份文件过大");
            string folder = name.StartsWith("audio/", StringComparison.OrdinalIgnoreCase) ? "Sounds" : "Covers";
            locations[name] = Path.Combine(root, folder, Guid.NewGuid().ToString("N") + Path.GetExtension(name));
        }
        var created = new List<string>();
        try
        {
            foreach (var pair in locations)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(pair.Value)!);
                created.Add(pair.Value);
                using var source = zip.GetEntry(pair.Key)!.Open();
                using var dest = new FileStream(pair.Value, FileMode.CreateNew);
                source.CopyTo(dest);
            }
            foreach (var clip in clips)
            {
                clip.File = locations[clip.File];
                if (!string.IsNullOrEmpty(clip.Cover)) clip.Cover = locations[clip.Cover];
                clip.ImportedFrom = null;
                clip.SourceIdentity = null;
                clip.Owned = AudioIdentity.Inspect(clip.File) ?? throw new InvalidDataException("音效文件无效");
                if (!Library.Validate(clip)) throw new InvalidDataException("音效元数据无效");
            }
            for (int i = 0; i < data.Trash.Count; i++)
                data.Trash[i] = data.Trash[i] with { Original = data.Trash[i].Clip.Owned };
            return data;
        }
        catch
        {
            foreach (var file in created) if (File.Exists(file)) File.Delete(file);
            throw;
        }
    }

    private static string CheckName(string? name, string prefix)
    {
        if (name == null || !name.StartsWith(prefix, StringComparison.Ordinal) ||
            name.Length <= prefix.Length || name.AsSpan(prefix.Length).IndexOfAny('/', '\\') >= 0 ||
            name.Contains("..", StringComparison.Ordinal) || name.Contains(':'))
            throw new InvalidDataException("备份路径无效");
        return name;
    }
}

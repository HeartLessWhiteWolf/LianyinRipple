using System.Text.Json;

namespace Ripple;

public sealed partial class Library
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    [System.Text.Json.Serialization.JsonIgnore]
    public string? RecoveryMessage
    {
        get; private set;
    }

    internal Library Snapshot()
    {
        var copy = (Library)MemberwiseClone();
        copy.Groups = new(Groups);
        copy.Actions=new(Actions);
        copy.AppLevels=new(AppLevels);
        copy.Favorites=new(Favorites);
        copy.Rules = new(Rules);
        copy.Voices = new(Voices);
        copy.VoiceChanges = new(VoiceChanges);
        copy.Clips = Clips.ConvertAll(c => c.Copy());
        copy.Trash = Trash.ConvertAll(t => t with { Clip = t.Clip.Copy() });
        return copy;
    }

    public void Save(string? dest = null)
    {
        var file = Path.GetFullPath(dest ?? Config);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, this, JsonOptions);
                stream.Flush(true);
            }
            if (File.Exists(file))
                File.Replace(temp, file, file + ".bak");
            else
                File.Move(temp, file);
        }
        finally
        {
            if (File.Exists(temp))
                File.Delete(temp);
        }
    }

    private static Library ReadFile(string file)
    {
        using var input = File.OpenRead(file);
        var data = JsonSerializer.Deserialize<Library>(input) ?? throw new InvalidDataException("音效列表为空");
        if (data.Clips == null || data.Trash == null)
            throw new InvalidDataException("音效列表不完整");
        data.Clips.RemoveAll(c => !Validate(c));
        data.Trash.RemoveAll(t => t == null || !Validate(t.Clip));
        data.Groups = [.. data.GroupNames()];
        data.Actions??=new();
        data.AppLevels??=new();data.Favorites??=new();
        data.ValidateSpeech();
        data.App = Math.Clamp(data.App, 0, 1.5f);
        data.Send = Math.Clamp(data.Send, 0, 1.5f);
        data.Monitor = Math.Clamp(data.Monitor, 0, 1.5f);
        data.Output ??= "";
        data.Panic ??= "";
        data.Ptt ??= "";
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { data.Panic, data.Ptt };
        foreach (var clip in data.Clips)
            if (!used.Add(clip.Hotkey))
                clip.Hotkey = "";
        return data;
    }

    internal static bool Validate(Clip? c)
    {
        if (c == null || string.IsNullOrWhiteSpace(c.File) || !Path.IsPathFullyQualified(c.File))
            return false;
        try
        {
            c.File = Path.GetFullPath(c.File);
        }
        catch (Exception e) when (e is ArgumentException or IOException or NotSupportedException) { return false; }
        if (string.IsNullOrWhiteSpace(c.Name))
            c.Name = Path.GetFileNameWithoutExtension(c.File);
        if (string.IsNullOrWhiteSpace(c.Group))
            c.Group = "我的音效";
        c.Hotkey ??= "";
        c.Gain = Math.Clamp(c.Gain, 0, 1.5);
        if (c.Duration < 0 || c.Duration > TimeSpan.MaxValue.TotalSeconds - 1)
            c.Duration = 0;
        if (!UI.Colors.Contains(c.Tint))
            c.Tint = null;
        return true;
    }

    internal static Library RecoverLocal(string file)
    {
        if (!File.Exists(file) && !File.Exists(file + ".bak"))
            return new Library();
        try
        {
            return ReadFile(file);
        }
        catch (Exception e) when (e is JsonException or InvalidDataException or FileNotFoundException)
        {
            // Preserve both the bad file and any valid backup, including on the next save.
            Library? backup = null;
            if (File.Exists(file + ".bak"))
            {
                try
                {
                    backup = ReadFile(file + ".bak");
                }
                catch (Exception err) when (err is JsonException or InvalidDataException)
                {
                    File.Move(file + ".bak", file + ".bak.bad-" + Guid.NewGuid().ToString("N"));
                }
            }
            var recovered = backup ?? new Library();
            if (File.Exists(file))
                File.Move(file, file + ".bad-" + Guid.NewGuid().ToString("N"));
            recovered.RecoveryMessage = backup != null ? "已从上次备份恢复，原配置已保留" : "配置损坏，原文件已保留，音效副本未删除";
            return recovered;
        }
    }
}

// A single ordered writer. WPF snapshots mutable state before handing it off.
// Bursts coalesce into one pending write. Shutdown waits for the final revision.
internal sealed class LibraryWriter
{
    private readonly object sync = new();
    private readonly string path;
    private Task worker = Task.CompletedTask;
    private Library? pending;
    private bool writing;
    public LibraryWriter(string path)
    {
        this.path = path;
    }
    public Task WhenIdle() { lock (sync) return worker; }
    public Task Queue(Library source, Action<Exception> onError)
    {
        var snapshot = source.Snapshot();
        lock (sync)
        {
            pending = snapshot;
            if (!writing)
            {
                writing = true;
                worker = Task.Run(() => Drain(onError));
            }
            return worker;
        }
    }
    private void Drain(Action<Exception> onError)
    {
        while (true)
        {
            Library next;
            lock (sync)
            {
                if (pending == null)
                {
                    writing = false;
                    return;
                }
                next = pending;
                pending = null;
            }
            try
            {
                next.Save(path);
            }
            catch (Exception e) { onError(e); }
        }
    }
}

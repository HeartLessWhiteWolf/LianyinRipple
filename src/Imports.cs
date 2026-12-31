namespace Ripple;

public partial class Shell
{
    string dataRoot = Library.Root;
    CancellationTokenSource? importCancel;
    bool importing => importCancel != null;
    bool Managed(Clip clip)
    {
        if (clip.Owned == null || !Path.IsPathFullyQualified(clip.File))
            return false;
        var folder = Path.GetDirectoryName(Path.GetFullPath(clip.File));
        return folder != null && (SamePath(folder, Path.Combine(dataRoot, "Sounds")) || SamePath(folder, Path.Combine(dataRoot, "Recordings")));
    }
    Clip CopyIntoLibrary(string source, CancellationToken cancel)
    {
        string folder = Path.Combine(dataRoot, "Sounds");
        Directory.CreateDirectory(folder);
        string name = Path.GetFileNameWithoutExtension(source), extension = Path.GetExtension(source);
        string prefix = String.Concat(name.EnumerateRunes().Take(64)) + "-" + Guid.NewGuid().ToString("N");
        string copy = Path.Combine(folder, prefix + extension);
        var before = AudioIdentity.Inspect(source);
        bool created = false;
        try
        {
            Clip result;
            try
            {
                using (var input = File.OpenRead(source))
                using (var output = new FileStream(copy, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    created = true;
                    byte[] buffer = System.Buffers.ArrayPool<byte>.Shared.Rent(81920);
                    try
                    {
                        int n;
                        while ((n = input.Read(buffer, 0, buffer.Length)) != 0)
                        {
                            cancel.ThrowIfCancellationRequested();
                            output.Write(buffer, 0, n);
                        }
                    }
                    finally { System.Buffers.ArrayPool<byte>.Shared.Return(buffer); }
                }
                result = Ripple.Clip.From(copy);
            }
            catch when (!cancel.IsCancellationRequested && created && extension.ToLowerInvariant() is ".ogg" or ".opus" or ".flac" or ".aac" or ".m4a")
            {
                File.Delete(copy);
                created = false;
                copy = Path.Combine(folder, prefix + ".wav");
                var ps = new ProcessStartInfo("ffmpeg") { UseShellExecute = false, CreateNoWindow = true };
                foreach (var arg in new[] { "-n", "-nostdin", "-v", "error", "-protocol_whitelist", "file,pipe", "-i", source, "-vn", "-ac", "2", "-ar", "48000", copy })
                    ps.ArgumentList.Add(arg);
                using var proc = Process.Start(ps)!;
                created = true;
                var elapsed = Stopwatch.StartNew();
                while (!proc.WaitForExit(150))
                {
                    if (!cancel.IsCancellationRequested && elapsed.Elapsed < TimeSpan.FromMinutes(2))
                        continue;
                    if (!proc.HasExited)
                        proc.Kill();
                    proc.WaitForExit(3000);
                    cancel.ThrowIfCancellationRequested();
                    throw new TimeoutException("音频转码超时");
                }
                if (proc.ExitCode != 0)
                    throw new InvalidDataException();
                result = Ripple.Clip.From(copy);
            }
            if (before != null && AudioIdentity.Inspect(source) != before)
                throw new IOException("复制期间源文件被修改");
            result.Name = name;
            result.ImportedFrom = source;
            result.SourceIdentity = before;
            result.Owned = AudioIdentity.Inspect(copy) ?? throw new IOException("无法验证副本");
            created = false;
            return result;
        }
        finally { if (created) File.Delete(copy); }
    }
    async void Import(string[] files) => await ImportAsync(files);
    async Task ImportAsync(string[] files, List<Clip>? merge = null)
    {
        if (importing)
        {
            Info("正在导入，请稍候");
            return;
        }
        var destination = merge == null && page == Screen.Library ? groupFilter : null;
        using var cancel = importCancel = new CancellationTokenSource();
        Info("正在复制到 Ripple · 按 Esc 取消");
        int errors = 0, duplicates = 0;
        var added = new List<Clip>();
        var recover = new List<TrashEntry>();
        var used = new HashSet<string>(lib.Clips.Select(c => c.Hotkey)) { lib.Panic, lib.Ptt };
        bool committed = false;
        void Discard(Clip c)
        {
            if (Managed(c))
                try
                {
                    c.Owned!.DeleteOriginal(c.File);
                }
                catch (Exception ex) { Debug.WriteLine(ex); }
        }
        try
        {
            var active = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var c in lib.Clips)
            {
                active.Add(Path.GetFullPath(c.File));
                if (c.ImportedFrom != null && File.Exists(c.File))
                    active.Add(c.ImportedFrom);
            }
            var sources = new List<(string path, Clip? meta)>();
            if (merge != null)
            {
                foreach (var c in merge)
                    if (c != null && !string.IsNullOrWhiteSpace(c.File))
                        sources.Add((c.File, c));
            }
            else
            {
                await Task.Run(() =>
                {
                    foreach (var path in files)
                        try
                        {
                            if (Directory.Exists(path))
                            {
                                foreach (var file in Directory.EnumerateFiles(path))
                                    sources.Add((file, null));
                            }
                            else
                                sources.Add((path, null));
                        }
                        catch { errors++; }
                });
            }
            foreach (var (path, meta) in sources)
                try
                {
                    cancel.Token.ThrowIfCancellationRequested();
                    string file = Path.GetFullPath(path);
                    if (!active.Add(file))
                    {
                        duplicates++;
                        continue;
                    }
                    var old = lib.Trash.FirstOrDefault(t => Managed(t.Clip) &&
                     (SamePath(file, t.Clip.File) || (t.Clip.ImportedFrom != null && SamePath(file, t.Clip.ImportedFrom) &&
                       t.Clip.SourceIdentity != null && t.Clip.SourceIdentity == AudioIdentity.Inspect(file))) &&
                     t.Original != null && t.Original == AudioIdentity.Inspect(t.Clip.File));
                    if (old != null)
                    {
                        if (!recover.Contains(old))
                            recover.Add(old);
                        continue;
                    }
                    Clip fresh = await Task.Run(() => CopyIntoLibrary(file, cancel.Token));
                    try
                    {
                        if (meta != null)
                        {
                            fresh.Group = meta.Group ?? "我的音效";
                            fresh.Name = string.IsNullOrWhiteSpace(meta.Name) ? fresh.Name : meta.Name;
                            fresh.Star = meta.Star;
                            fresh.Hotkey = meta.Hotkey ?? "";
                            fresh.Gain = Math.Clamp(meta.Gain, 0, 1.5);
                            fresh.Symbol = meta.Symbol;
                            fresh.Tint = meta.Tint;
                            Library.Validate(fresh);
                            if (!used.Add(fresh.Hotkey))
                                fresh.Hotkey = "";
                        }
                        string cover = await Task.Run(() =>
                        {
                            if (meta?.Cover == "")
                                return "";
                            if (meta?.Cover != null && File.Exists(meta.Cover) && StoreCover(meta.Cover) is string custom)
                                return custom;
                            return ReadEmbedded(fresh.File) ?? "";
                        });
                        fresh.Cover = cover;
                        if (cover != "")
                            pendingCovers.Add(cover);
                        added.Add(fresh);
                    }
                    catch { Discard(fresh); throw; }
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception e) { Debug.WriteLine(e); errors++; }
            cancel.Token.ThrowIfCancellationRequested();
            foreach (var entry in recover)
                if (lib.Trash.Contains(entry))
                    added.Add(Recover(entry));
            if (destination != null)
                foreach (var clip in added) clip.Group = destination;
            lib.Clips.InsertRange(merge == null ? 0 : lib.Clips.Count, added);
            committed = true;
            SaveNow();
            last = audio.Current ?? added.FirstOrDefault() ?? last;
            RegisterKeys();
            if (destination == null) OpenLibrary();
            else SelectGroup(destination, clearSearch: true);
            Info($"已导入 {added.Count} 条音效" + (duplicates > 0 ? $" · 跳过 {duplicates} 个重复项" : "") + (errors > 0 ? $" · {errors} 个文件复制或解码失败" : ""));
        }
        catch (OperationCanceledException) { Info("已取消导入"); }
        catch (Exception e) { Info((committed ? "刷新音效库失败" : "导入失败") + " · " + e.Message); }
        finally
        {
            importCancel = null;
            pendingCovers.Clear();
            if (!committed)
                foreach (var entry in added)
                {
                    Discard(entry);
                    ReleaseCover(entry.Cover);
                }
        }
    }
}

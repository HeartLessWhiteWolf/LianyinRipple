namespace Ripple;

public partial class Shell
{
    async Task ReviewCases(string temp, Clip song, Clip stereo, Action<bool, string> check, Action<string> log)
    {
        var cache = new RecentCache<int>(2);
        cache["a"] = 1;
        cache["b"] = 2;
        cache.TryGetValue("a", out _);
        cache["c"] = 3;
        check(cache.Count == 2 && !cache.TryGetValue("b", out _), "LRU evicts least recent only");
        var picture = song.Cover!;
        _ = CoverImage(picture);
        _ = ClipColor(song);
        ClearClipCover(song);
        if (!File.Exists(picture))
            check(!coverImages.TryGetValue(picture, out _) && !coverHsl.TryGetValue(picture, out _), "deleted cover evicted");
        song.Cover = null;
        var scan = BackfillCovers();
        ClearClipCover(song);
        await scan;
        check(song.Cover == "", "manual cover change wins over backfill");

        string json = Path.Combine(temp, "config-recovery.json");
        var prefs = new Library { App = .44f, Clips = [song], LibraryVersion = 2 };
        prefs.Save(json);
        prefs.App = .12f;
        prefs.Save(json);
        File.WriteAllText(json, "{");
        var restored = Library.RecoverLocal(json);
        check(restored.App == .44f && restored.Clips.Count == 1 && restored.RecoveryMessage != null && Directory.GetFiles(temp, "*.bad-*").Length == 1,
            "corrupt config restored from backup without erasing corrupt file");
        var saver = new LibraryWriter(json);
        Exception? failed = null;
        for (int k = 0; k < 30; k++)
        {
            prefs.App = k / 100f;
            _ = saver.Queue(prefs, e => failed = e);
        }
        prefs.App = .81f;
        var final = saver.Queue(prefs, e => failed = e);
        prefs.App = .45f;
        await final;
        check(failed == null && Library.Load(json).App == .81f, "ordered immutable save snapshots and exit flush");
        string coverFile = Path.Combine(temp, "backup-cover.png");
        File.WriteAllBytes(coverFile, [1, 2, 3, 4]);
        var kept = song.Copy();
        kept.Cover = coverFile;
        kept.Notes = "备份备注";
        var discarded = stereo.Copy();
        var portable = new Library
        {
            Clips = [kept], Trash = [new TrashEntry(discarded, DateTime.UtcNow, 0, null)],
            App = .37f, Panic = "Ctrl+Alt+F8"
        };
        string package = Path.Combine(temp, "complete.ripple.zip");
        LibraryBackup.Create(portable, package);
        string otherRoot = Path.Combine(temp, "other-computer");
        var fromBackup = LibraryBackup.Restore(package, otherRoot);
        check(fromBackup.App == .37f && fromBackup.Panic == portable.Panic && fromBackup.Clips[0].Notes == "备份备注" &&
            File.ReadAllBytes(fromBackup.Clips[0].File).SequenceEqual(File.ReadAllBytes(song.File)) &&
            File.ReadAllBytes(fromBackup.Clips[0].Cover!).SequenceEqual(File.ReadAllBytes(coverFile)) &&
            File.Exists(fromBackup.Trash[0].Clip.File) && fromBackup.Trash[0].Original == fromBackup.Trash[0].Clip.Owned &&
            !fromBackup.Clips[0].File.StartsWith(Path.GetDirectoryName(song.File)!, StringComparison.OrdinalIgnoreCase),
            "portable backup restores configuration, active and trash audio, cover and ownership in another root");
        string incomplete = Path.Combine(temp, "incomplete.ripple.zip");
        using (var source = System.IO.Compression.ZipFile.OpenRead(package))
        using (var broken = System.IO.Compression.ZipFile.Open(incomplete, System.IO.Compression.ZipArchiveMode.Create))
        using (var src = source.GetEntry("library.json")!.Open())
        using (var dst = broken.CreateEntry("library.json").Open()) src.CopyTo(dst);
        bool rejected = false;
        try { LibraryBackup.Restore(incomplete, Path.Combine(temp, "rejected")); }
        catch (InvalidDataException) { rejected = true; }
        check(rejected && !Directory.Exists(Path.Combine(temp, "rejected")), "incomplete backup rejected before writing files");
        string unsafeArchive = Path.Combine(temp, "unsafe.ripple.zip");
        using (var source = System.IO.Compression.ZipFile.OpenRead(package))
        using (var broken = System.IO.Compression.ZipFile.Open(unsafeArchive, System.IO.Compression.ZipArchiveMode.Create))
        {
            using var reader = new StreamReader(source.GetEntry("library.json")!.Open());
            string oldName = source.Entries.First(e => e.FullName.StartsWith("audio/")).FullName;
            using var writer = new StreamWriter(broken.CreateEntry("library.json").Open());
            writer.Write(reader.ReadToEnd().Replace(oldName, "audio/../escape.wav"));
        }
        rejected = false;
        try { LibraryBackup.Restore(unsafeArchive, Path.Combine(temp, "unsafe-root")); }
        catch (InvalidDataException) { rejected = true; }
        check(rejected && !Directory.Exists(Path.Combine(temp, "unsafe-root")), "backup traversal path rejected before extraction");
        using (var probe = new Engine(portable) { Error = "private C:\\secret\\device" })
        {
            portable.Output = "private C:\\secret\\device";
            portable.Rules = new();
            var report = DiagnosticReport.Create(portable, probe);
            check(report.Contains("clipCount") && report.Contains("outputIsDefault") &&
                !report.Contains("secret") && !report.Contains(kept.Name) && !report.Contains(portable.Panic) &&
                !report.Contains(kept.Notes), "diagnostic report contains status but excludes names, paths and shortcuts");
        }
        string bad = Path.Combine(temp, "badcolor.json");
        string fresh = Path.Combine(temp, "fresh-audio.wav");
        File.Copy(stereo.File, fresh);
        new Library { Clips = [new Clip { File = fresh, Name = "颜色校验", Tint = "invalid-color" }] }.Export(bad);
        await ImportAsync([], Library.Load(bad).Clips);
        var entry = lib.Clips.Last();
        OpenLibrary();
        check(entry.Name == "颜色校验" && entry.Tint == null && tiles.ContainsKey(entry), "invalid imported tint falls back without breaking library");

        const string duplicate = "Ctrl+Alt+Shift+F7";
        song.Hotkey = duplicate;
        RegisterKeys();
        Properties(entry);
        Root.UpdateLayout();
        var hot = FindVisual<TextBox>(Overlay).Single(t => t.IsReadOnly);
        hot.Text = duplicate;
        FindVisual<Button>(Overlay).Single(b => FindVisual<TextBlock>(b).Any(t => t.Text == "保存"))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        check(entry.Hotkey == "" && dialog, "properties reject duplicate shortcut before applying changes");
        Dismiss();
        song.Hotkey = "";
        RegisterKeys();
        BeginCapture(entry);
        check(bindings.ContainsKey(1), "panic binding stays active during key capture");
        EndCapture();
        int initial = lib.Clips.Count;
        string next = Path.Combine(temp, "cancel.wav");
        File.Copy(stereo.File, next);
        var importingWork = ImportAsync([next]);
        importCancel?.Cancel();
        await importingWork;
        check(lib.Clips.Count == initial && File.Exists(next), "cancelled import leaves original untouched");

        string reversed = Path.Combine(temp, "reverse.wav");
        Cut(stereo, 0, 2.5, reversed, true, false, 1);
        using (var raw = new AudioFileReader(stereo.File))
        using (var rev = new AudioFileReader(reversed))
        {
            float[] a = new float[240000], b = new float[240000];
            int n = raw.Read(a, 0, a.Length), m = rev.Read(b, 0, b.Length);
            double err = 0;
            for (int i = 0; i < n; i += 2)
            for (int ch = 0; ch < 2; ch++)
                err = Math.Max(err, Math.Abs(a[i + ch] - b[n - 2 - i + ch]));
            check(n == m && m == a.Length && err < .00005, "reverse spans chunk boundaries without channel swap");
        }
        string path = Path.Combine(temp, "sender-test.bin");
        using (var f = File.Create(path))
            f.SetLength(262208);
        using (var writer = new BusWriter(path))
        {
            writer.Write(new float[480], true);
            await Task.Delay(400);
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new BinaryReader(stream);
            long head = reader.ReadInt64(), age = Environment.TickCount64 - reader.ReadInt64();
            reader.ReadInt32();
            log($"held block: head={head} age={age}ms");
            check(reader.ReadInt32() == 1 && head > 2400 && age >= 0 && age < 180, "sender guard keeps block active through 400ms stall");
        }
        using (var bus = File.OpenRead(path))
        {
            bus.Position = 8;
            using var reader = new BinaryReader(bus);
            check(reader.ReadInt64() == 0, "sender disarms on clean shutdown");
        }
        using var engine = new Engine(new Library { Mode = "双路", Output = "{missing-device}", Monitor = 0, Send = .5f }) { TestBus = path };
        int blocks = 0;
        engine.Probe = samples => { if (samples.Any(x => Math.Abs(x) > .0001)) Interlocked.Increment(ref blocks); };
        engine.Play(stereo);
        await Task.Delay(550);
        check(blocks > 20 && engine.Current == stereo, "missing monitor cannot stop microphone send");
        engine.Lib.Output = "";
        await Task.Delay(220);
        check(engine.Current == stereo && engine.Position > .45, "output change keeps playback running");
        engine.Stop();
    }
}

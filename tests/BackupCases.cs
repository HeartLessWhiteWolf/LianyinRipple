using System.IO.Compression;
using System.Text.Json;

namespace Ripple;

public partial class Shell
{
    async Task RestorePanelCases(string temp, Action<bool,string> check)
    {
        if (!testing || !SamePath(temp, dataRoot)) throw new InvalidOperationException("Requires isolated test data");
        var previous = lib;
        string broken = Path.Combine(temp, "broken-ui.zip");
        File.WriteAllText(broken, "invalid");
        string target = Path.Combine(temp,"ui-restore");
        dataRoot = target;
        try
        {
            Save();
            await RestoreBackupAsync(broken);
            check(!dataBusy && IsEnabled && audio.Lib == previous && lib == previous && !Directory.Exists(target),
                "failed restore leaves live state and destination unchanged even with pending changes");
            var clip = Ripple.Clip.From(Path.Combine(temp, "edit-fixture.wav"), "fixture");
            var replacement = new Library
            {
                Clips = [clip], ListMode = true, Output = "unavailable-output-fixture", Panic = "",
                Rules = [new("播放测试", SpeechAction.Play, clip.File)]
            };
            string path = Path.Combine(temp, "ui.ripple.zip");
            LibraryBackup.Create(replacement.Snapshot(), path, target);
            Go(Screen.Settings);
            Root.UpdateLayout();
            check(FindVisual<TextBlock>(Surface).Any(t=>t.Text=="从备份恢复"),"settings exposes restore flow");
            await RestoreBackupAsync(path);
            Root.UpdateLayout();
            check(lib != previous && audio.Lib == lib && page==Screen.Dashboard && compact && last==lib.Clips.Single()
                && ClipFor(lib.Rules.Single())==last && File.Exists(last!.File) && !dataBusy && IsEnabled,
                "restore swaps engine, view, active clip and speech target together");
            check(dialog && lib.Output=="" && FindVisual<TextBlock>(Overlay).Any(t=>t.Text.Contains("原监听设备不可用")),
                "actual restore displays device warning after returning to dashboard");
            Dismiss();
        }
        finally { dataRoot=temp; }
    }

    static void BackupCases(string temp, Clip song, Clip stereo, Action<bool, string> check)
    {
        string art = Path.Combine(temp, "secret-art.png");
        using (var stream = Application.GetResourceStream(new Uri("/Brand/logo.png", UriKind.Relative)).Stream)
        using (var file = File.Create(art)) stream.CopyTo(file);
        var kept = song.Copy();
        kept.Cover = art;
        kept.Name = "私密音效";
        kept.Hotkey = "Alt+F21";
        kept.Notes = "机密备注";
        kept.ImportedFrom = @"C:\private\hidden.mp3";
        var removed = stereo.Copy();
        removed.Cover = art;
        var source = new Library
        {
            LibraryVersion = 2, Output = "device-secret-112", Panic = "Ctrl+Alt+F8", App = .37f,
            Clips = [kept], Trash = [new(removed, DateTime.UtcNow, 1, removed.Owned)],
            Actions = new() { ["切换变声"] = new("Shift+F17", "private-game") },
            Rules = [new("秘密指令", SpeechAction.Play, kept.File, Aliases: "保密别名")],
            Preset = "机器人"
        };
        source.StoreVoice("隐私音色", false);
        source.Rules.Add(new("切换声音", SpeechAction.ChangeVoice, source.Preset));
        string package = Path.Combine(temp, "complete.ripple.zip");
        string root = Path.Combine(temp, "restore-target");
        string old = Path.Combine(root, "Sounds", "keep.wav");
        Directory.CreateDirectory(Path.GetDirectoryName(old)!);
        File.WriteAllText(old, "existing");
        string config = Path.Combine(root, "library.json");
        File.WriteAllText(config, "previous index");
        LibraryBackup.Create(source.Snapshot(), package, root);
        var result = LibraryBackup.Restore(package, root, []);
        var data = Library.Load(config);
        var item = data.Clips.Single();
        var bin = data.Trash.Single();
        bool UnderRoot(string file) => file.StartsWith(root + Path.DirectorySeparatorChar);
        check(UnderRoot(item.File) && UnderRoot(item.Cover!) && UnderRoot(bin.Clip.File) &&
            File.ReadAllBytes(item.File).SequenceEqual(File.ReadAllBytes(kept.File)) &&
            File.ReadAllBytes(bin.Clip.File).SequenceEqual(File.ReadAllBytes(removed.File)) &&
            File.ReadAllBytes(item.Cover!).SequenceEqual(File.ReadAllBytes(art)) && item.Cover == bin.Clip.Cover,
            "cross-directory media, trash and shared cover survive reload");
        check(item.Owned == AudioIdentity.Inspect(item.File) && bin.Original == AudioIdentity.Inspect(bin.Clip.File)
            && bin.Original != null && item.ImportedFrom == null && item.SourceIdentity == null, "ownership regenerated locally");
        check(data.App == .37f && data.Panic == source.Panic && data.Actions["切换变声"] == source.Actions["切换变声"]
            && item.Hotkey == kept.Hotkey && item.Notes == kept.Notes && data.Rules[0].Target == item.File &&
            data.Rules[1].Target == data.Voices.Single().Id && data.Preset == source.Preset, "remap play rule but preserve tone, settings and hotkeys");
        check(result.OutputMissing && data.Output == "" && File.ReadAllText(old) == "existing"
            && File.ReadAllText(config+".bak") == "previous index", "missing output requests reselection, previous audio and index preserved");
        var same = LibraryBackup.Restore(package, Path.Combine(temp,"same-device"), [source.Output]);
        check(!same.OutputMissing && same.Data.Output == source.Output, "available output preserved without warning");
        var saved = File.ReadAllBytes(package);
        var missing = source.Snapshot();
        missing.Trash[0].Clip.File = Path.Combine(temp, "absent.wav");
        bool failed = false;
        try { LibraryBackup.Create(missing, package, root); } catch (IOException) { failed = true; }
        check(failed && File.ReadAllBytes(package).SequenceEqual(saved), "missing source preserves an existing archive");
        string broken = Path.Combine(temp, "not-created.zip");
        missing = source.Snapshot();
        missing.Clips[0].Cover = Path.Combine(temp, "absent.png");
        try { LibraryBackup.Create(missing, broken, root); } catch (IOException) { }
        check(!File.Exists(broken), "missing cover produces no archive");
        var original = new Dictionary<string,byte[]>();
        using (var zip = ZipFile.OpenRead(package))
            foreach (var entry in zip.Entries)
            {
                using var input = entry.Open();
                using var buffer = new MemoryStream();
                input.CopyTo(buffer);
                original[entry.FullName] = buffer.ToArray();
            }
        string audioId = original.Keys.First(k => k.StartsWith("audio/"));
        string coverId = original.Keys.Single(k => k.StartsWith("covers/"));
        var catalog = JsonSerializer.Deserialize<Library>(original["catalog.json"])!;
        check(catalog.Trash[0].Original == null && catalog.Clips[0].Owned == null && catalog.Clips[0].ImportedFrom == null
            && catalog.Rules[0].Target == catalog.Clips[0].File, "no source file identities or stale play paths in catalog");

        void Pack(Dictionary<string,byte[]> entries)
        {
            using var stream = File.Create(broken);
            using var zip = new ZipArchive(stream,ZipArchiveMode.Create);
            foreach (var (name,bytes) in entries)
            {
                using var output = zip.CreateEntry(name).Open();
                output.Write(bytes);
            }
        }
        string[] State() => Directory.EnumerateFiles(root,"*",SearchOption.AllDirectories).Order()
            .Select(p => p + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(p)))).ToArray();
        var before = State();
        void Reject(string label, Action<Dictionary<string,byte[]>> damage)
        {
            var parts = original.ToDictionary(p => p.Key, p => p.Value.ToArray());
            damage(parts);
            Pack(parts);
            bool rejected = false;
            try { LibraryBackup.Restore(broken, root, []); } catch (InvalidDataException) { rejected = true; }
            check(rejected && before.SequenceEqual(State()), label + " rejected without touching existing library");
        }
        Reject("missing audio", p => p.Remove(audioId));
        Reject("missing cover", p => p.Remove(coverId));
        Reject("missing manifest", p => p.Remove("manifest.json"));
        Reject("changed catalog", p => p["catalog.json"][2] ^= 1);
        Reject("same-length corrupt payload", p => p[audioId][^1] ^= 1);
        Reject("duplicate entry", p => p.Add(audioId.ToUpperInvariant(), p[audioId]));
        Reject("unexpected path traversal", p => p.Add("../escape.wav", [5]));
        Reject("malformed legacy config", p => { p.Clear(); p["library.json"] = "{}"u8.ToArray(); });
        var legacy = original.Where(p=>p.Key.Contains('/')).ToDictionary();
        catalog.Rules[0] = source.Rules[0];
        legacy["library.json"] = JsonSerializer.SerializeToUtf8Bytes(catalog);
        Pack(legacy);
        var migrated = LibraryBackup.Restore(broken, Path.Combine(temp,"legacy"), []);
        check(migrated.UnlinkedRules == 1 && !migrated.Data.Rules[0].Enabled && migrated.Data.Rules[0].Target == ""
            && File.Exists(migrated.Data.Clips[0].File), "legacy archive keeps media and flags ambiguous play rule");
        byte[] crcDamage = File.ReadAllBytes(broken);
        int central = crcDamage.AsSpan().IndexOf(new byte[] { 0x50, 0x4b, 0x01, 0x02 });
        crcDamage[central + 16] ^= 0x10;
        File.WriteAllBytes(broken, crcDamage);
        bool badCrc = false;
        try { LibraryBackup.Restore(broken, root, []); } catch (InvalidDataException) { badCrc = true; }
        check(badCrc && before.SequenceEqual(State()), "legacy CRC mismatch rejected");
        Reject("invalid image", p => { p.Clear(); foreach(var x in legacy) p.Add(x.Key,x.Value); p[coverId]=[1,2,3,4]; });
        catalog.Clips[0].File = "audio/../escape.wav";
        Reject("path traversal in catalog", p => { p.Clear(); p["library.json"]=JsonSerializer.SerializeToUtf8Bytes(catalog); });
        File.WriteAllBytes(broken,saved[..(saved.Length/2)]);
        string emptyRoot = Path.Combine(temp,"reject-empty");
        bool truncated = false;
        try { LibraryBackup.Restore(broken, emptyRoot, []); } catch (InvalidDataException) { truncated = true; }
        check(truncated && !Directory.Exists(emptyRoot), "truncated zip leaves no destination");
        string locked = Path.Combine(temp, "cannot-commit");
        Directory.CreateDirectory(Path.Combine(locked,"library.json"));
        bool rollback = false;
        try { LibraryBackup.Restore(package, locked, []); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { rollback = true; }
        check(rollback && !Directory.EnumerateFiles(locked,"*",SearchOption.AllDirectories).Any(), "config commit failure rolls back imported files");

        bool selfOverwrite = false;
        try { LibraryBackup.WriteExport(config, root, stream => stream.WriteByte(1)); }
        catch (InvalidDataException) { selfOverwrite = true; }
        check(selfOverwrite && before.SequenceEqual(State()), "export cannot overwrite local data files");

        using var engine = new Engine(source) { Error = @"C:\private\raw-error" };
        var report = DiagnosticReport.Create(source, engine, new(true, false, false, false, 1));
        using var doc = JsonDocument.Parse(report);
        var fields = doc.RootElement.EnumerateObject().ToArray();
        const string allowed = "format version windowsBuild process64Bit clips trash rules customVoices assignedClipKeys registeredClipKeys clipKeysEnabled defaultOutput extensionInstalled busConnected sharing playing paused muted voiceEnabled listening monitoring recording engineError privateMiB workingSetMiB";
        check(fields.Select(f=>f.Name).Order().SequenceEqual(allowed.Split(' ').Order()) &&
            fields.All(p => p.Name=="version" ? p.Value.EnumerateArray().All(v=>v.ValueKind==JsonValueKind.Number) :
                p.Value.ValueKind is JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False), "diagnostic exact schema contains only numbers and flags");
        check(doc.RootElement.GetProperty("engineError").GetBoolean() &&
            new[]{kept.File, Path.GetFileName(kept.File),kept.Name,kept.Hotkey,kept.Notes,source.Panic,source.Output,
                source.Rules[0].Phrase,source.Rules[0].Aliases,source.Voices[0].Name,"private-game","Shift+F17","raw-error","secret-art.png"}
            .All(secret=>!report.Contains(secret)), "diagnostics redact paths, file names, device, speech, keys, rule scope and errors");
    }
}

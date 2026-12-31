namespace Ripple;

public partial class Shell
{
    public async Task Verify(string dir, bool panelsOnly = false)
    {
        string log = Path.Combine(dir, panelsOnly ? "panels.log" : "ui.log");
        File.WriteAllText(log, "");
        void Log(string m) => File.AppendAllText(log, m + "\n");
        void Require(bool ok, string name)
        {
            if (!ok)
                throw new Exception("FAIL " + name);
            Log("PASS " + name);
        }
        async Task Snap(string name)
        {
            await Task.Delay(550);
            Root.UpdateLayout();
            var b = new RenderTargetBitmap((int)Root.ActualWidth, (int)Root.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            b.Render(Root);
            var e = new PngBitmapEncoder();
            e.Frames.Add(BitmapFrame.Create(b));
            using var f = File.Create(Path.Combine(dir, name + ".png"));
            e.Save(f);
        }
        string temp = Path.Combine(Path.GetFullPath(dir), "ui-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        dataRoot = temp;
        try
        {
            lib.Appearance = "浅色";
            Restyle();
            if (panelsOnly)
            {
                await PanelCases(temp, Require, Snap);
                Log("PASS ALL");
                return;
            }
            Require(page == Screen.Dashboard && dashboardOutput != null && lib.Clips.Count == 0, "default tab is dashboard on a clean install");
            await Snap("dashboard-empty");
            Go(Screen.Library);
            await Snap("library");
            Require(lib.Clips.Count == 0 && tiles.Count == 0, "clean install contains no demo clips");
            var bus = Path.Combine(temp, "test.bin");
            using (var stream = File.Create(bus))
                stream.SetLength(262208);
            audio.TestBus = bus;
            var inputs = new List<string>();
            string[] demoNames = ["晨雾来信", "雨落窗边", "星际穿梭", "猫步轻敲", "夏夜晚风", "霓虹回声", "旧磁带", "月光倒带"];
            for (int i = 0; i < 8; i++)
            {
                string file = Path.Combine(temp, demoNames[i] + ".wav");
                WaveFileWriter.CreateWaveFile16(file, new NAudio.Wave.SampleProviders.SignalGenerator(48000, 1) { Frequency = 500 + i * 25, Gain = .02 }.Take(TimeSpan.FromSeconds(i == 2 ? .38 : 3.8)));
                inputs.Add(file);
            }
            await ImportAsync(inputs.ToArray());
            Require(lib.Clips.Count == 8 && lib.Clips.All(x => Managed(x) && x.File != x.ImportedFrom && File.ReadAllBytes(x.File).SequenceEqual(File.ReadAllBytes(x.ImportedFrom!))), "managed byte-for-byte copies");
            await ImportAsync([inputs[0]]);
            Require(lib.Clips.Count == 8 && Directory.GetFiles(Path.Combine(dataRoot, "Sounds")).Length == 8, "no duplicate copy");
            string moved = Path.Combine(temp, "source-moved.wav");
            File.Move(inputs[0], moved);
            Require(Ripple.Clip.From(lib.Clips[0].File).Duration > 3, "copy works after source moved");
            File.Move(moved, inputs[0]);
            string invalid = Path.Combine(temp, "corrupt.wav");
            File.WriteAllText(invalid, "bad audio");
            await ImportAsync([invalid]);
            Require(File.Exists(invalid) && lib.Clips.Count == 8 && Directory.GetFiles(Path.Combine(dataRoot, "Sounds")).Length == 8, "failed imports leave no copy");
            Toast.Visibility = Visibility.Collapsed;
            var origin = Path.Combine(temp, "legacy.json");
            var old = new Library { App = .45f, Clips = [new Clip { File = Path.Combine(AppContext.BaseDirectory, "01 气泡弹出.wav") }, new Clip { File = Path.Combine(temp, "01 气泡弹出.wav"), Hotkey = "F2" }] };
            old.Save(origin);
            var migrated = Library.Load(origin);
            Require(migrated.Clips.Count == 1 && migrated.Clips[0].Hotkey == "F2" && migrated.App == .45f, "legacy cleanup scoped to bundled paths");
            last = lib.Clips[0];
            Go(Screen.Library);
            await Task.Delay(650);
            Require(tiles.Count == 8 && waves.Values.All(w => w.Values != null), "test WAV decoding + waveforms");
            void ClickTip(DependencyObject root, string tip)
            {
                Root.UpdateLayout();
                FindVisual<Button>(root).Single(b => Equals(b.ToolTip, tip)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            void ClickText(DependencyObject root, string text)
            {
                Root.UpdateLayout();
                FindVisual<Button>(root).Single(b => FindVisual<TextBlock>(b).Any(t => t.Text == text)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            Require(lib.Clips.All(x => x.Cover == ""), "WAV without embedded art reports no cover");
            Fill();
            Require(lib.Clips.All(x => icons[x].Text == Symbols[0].Glyph) && waves.Values.All(w => w.Color == Accent), "no-cover clips use the unified music symbol and theme accent");
            string coverArt = Path.Combine(Path.GetFullPath(dir), "fixtures", "cover.png");
            var covered = lib.Clips[3];
            Require(SetClipCover(covered, coverArt) && HasCover(covered) && covered.Cover!.StartsWith(Path.Combine(dataRoot, "Covers"), StringComparison.OrdinalIgnoreCase), "custom cover copied into library");
            Fill();
            Require(waves[covered].Color == ClipColor(covered) && ClipColor(covered) != Accent, "waveform takes the dominant color from the cover");
            Require(coverOverlays.TryGetValue(covered, out var coverLayer) && coverLayer.Opacity == 0 && icons[covered].Text == "\uE768", "cover hides the play layer until hover");
            UpdateIcon(covered, true);
            await Snap("cover-hover");
            Require(coverLayer!.Opacity == 1 && icons[covered].Text == "\uE768", "hover reveals the play layer on the cover");
            UpdateIcon(covered, false);
            Require(coverLayer.Opacity == 0, "cover layer hides after the pointer leaves");
            var uncovered = lib.Clips[4];
            Properties(uncovered);
            Root.UpdateLayout();
            ClickTip(Overlay, "图标：游戏");
            ClickTip(Overlay, "颜色：" + UI.Colors[2]);
            ClickText(Overlay, "保存");
            Require(uncovered.Symbol == "game" && uncovered.Tint == UI.Colors[2] && icons[uncovered].Text == SymbolOf(uncovered).Glyph && waves[uncovered].Color == UI.Colors[2], "properties apply a custom symbol and tint");
            string look = Path.Combine(temp, "look.json");
            lib.Save(look);
            var lookSaved = Library.Load(look);
            Require(lookSaved.Clips[3].Cover == covered.Cover && lookSaved.Clips[4].Symbol == "game" && lookSaved.Clips[4].Tint == UI.Colors[2], "cover, symbol and tint persist");
            string oldCover = covered.Cover!;
            Properties(covered);
            Root.UpdateLayout();
            ClickText(Overlay, "移除封面");
            ClickText(Overlay, "保存");
            Require(covered.Cover == "" && !HasCover(covered) && icons[covered].Text == Symbols[0].Glyph && waves[covered].Color == Accent && !File.Exists(oldCover), "removing the cover falls back to the symbol and cleans the copy");
            Require(SetClipCover(covered, coverArt), "cover can be applied again");
            Fill();
            Require(bindings.ContainsKey(1), "RegisterHotKey panic");
            using var p = Process.GetCurrentProcess();
            async Task Perf(string mode, int duration)
            {
                p.Refresh();
                var start = p.TotalProcessorTime;
                var t = Stopwatch.StartNew();
                await Task.Delay(duration);
                p.Refresh();
                Log($"{mode}, {duration}ms CPU {(p.TotalProcessorTime - start).TotalMilliseconds * 100 / t.Elapsed.TotalMilliseconds / Environment.ProcessorCount:F3}% WS {p.WorkingSet64 / 1048576d:F1} MiB private {p.PrivateMemorySize64 / 1048576d:F1} MiB");
            }
            await Perf("Idle", 2000);
            lib.Mode = "仅耳机";
            lib.Monitor = .015f;
            lib.Repeat = true;
            Play(lib.Clips[5]);
            await Task.Delay(650);
            await Perf("UI + playback", 2000);
            StopAll();
            await Task.Delay(350);
            lib.Repeat = false;
            lib.Mode = "双路";
            last = lib.Clips[0];
            UpdatePlayer();
            Toast.Visibility = Visibility.Collapsed;
            await Snap("grid");
            search!.Text = "晨雾";
            Require(tiles.Count == 1, "search");
            search.Text = "";
            var c = lib.Clips[2];
            c.Star = true;
            filter = "星标音效";
            Fill();
            Require(tiles.Count == 1, "favorites");
            filter = "全部音效";
            Require(ribbon == null && meters.Count == 0, "library without sharing controls");
            c.Group = "夜色收藏";
            c.LastPlayed = 1;
            filter = "最近播放";
            Fill();
            Require(Filtered().SequenceEqual(new[] { lib.Clips[5], c }), "recent sorted newest first");
            groupFilter = c.Group;
            query = "星际";
            Go(Screen.Library);
            Require(tiles.Count == 1 && tiles.ContainsKey(c), "recent with group and search");
            filter = "星标音效";
            Fill();
            Require(tiles.Count == 1 && tiles.ContainsKey(c), "favorites with group and search");
            OpenLibrary();
            Require(tiles.Count == 8, "clear filters");
            compact = true;
            Go(Screen.Library);
            BeginCapture(c);
            CommitCapture("Ctrl+Shift+F10");
            Require(bindings.ContainsKey(102) && audio.Current == null, "quick key binding does not start playback");
            BeginCapture(lib.Clips[1]);
            CommitCapture(c.Hotkey);
            Require(capturing != null && lib.Clips[1].Hotkey == "", "reject duplicate binding");
            EndCapture();
            editing = c;
            last = c;
            MoveToTrash(c);
            var trashed = lib.Trash.Single();
            Require(trashed.Original != null && File.Exists(c.File) && !tiles.ContainsKey(c) && !bindings.ContainsKey(102) && last != c && editing == null, "trash keeps file, removes key and player references");
            var statePath = Path.Combine(temp, "trash.json");
            lib.Save(statePath);
            var savedTrash = Library.Load(statePath).Trash.Single();
            Require(savedTrash.Original == trashed.Original && savedTrash.Clip.Star && savedTrash.Clip.Hotkey == c.Hotkey, "trash persists across restart");
            var export = Path.Combine(temp, "export.json");
            lib.Export(export);
            Require(!File.ReadAllText(export).Contains("ImportedFrom") && !File.ReadAllText(export).Contains("Trash") && Library.Load(export).Clips.Count == 7, "export excludes trash");
            Go(Screen.Trash);
            Toast.Visibility = Visibility.Collapsed;
            await Snap("trash");
            AskDelete(trashed);
            await Snap("confirm");
            Dismiss();
            Require(File.Exists(c.File) && lib.Trash.Contains(trashed), "cancel permanent deletion");
            RestoreClip(trashed);
            Require(lib.Trash.Count == 0 && lib.Clips[2] == c && c.Star && bindings.ContainsKey(102), "restore original position, metadata and hotkey");
            string original = Path.Combine(temp, "delete-test.wav");
            File.Copy(c.File, original);
            await ImportAsync([original]);
            var disposable = lib.Clips[0];
            var copy = disposable.File;
            disposable.Name = "保留名称";
            MoveToTrash(disposable);
            await ImportAsync([original]);
            Require(lib.Clips[0] == disposable && lib.Trash.Count == 0, "reimport restores metadata, clears stale entry");
            MoveToTrash(disposable);
            var entry = lib.Trash.Single();
            Go(Screen.Trash);
            AskDelete(entry);
            var other = Path.Combine(temp, "replacement.wav");
            File.Copy(c.File, other);
            File.Move(other, copy, true);
            Dismiss();
            FinishDelete((entry, true));
            Require(File.Exists(copy) && lib.Trash.Contains(entry), "replacement protected even after confirmation opens");
            FinishDelete((entry, false));
            Require(File.Exists(copy) && lib.Trash.Count == 0, "clear record only");
            await ImportAsync([original]);
            var replacement = lib.Clips[0];
            copy = replacement.File;
            MoveToTrash(replacement);
            entry = lib.Trash.Single();
            using (var locked = File.OpenRead(copy))
                FinishDelete((entry, true));
            Require(File.Exists(copy) && lib.Trash.Contains(entry), "locked file preserves trash record");
            Go(Screen.Trash);
            AskDelete(entry);
            Root.UpdateLayout();
            Require(dialog && File.Exists(copy), "confirmation required before file deletion");
            var confirm = FindVisual<Button>(Overlay).Single(b => FindVisual<TextBlock>(b).Any(t => t.Text == "永久删除"));
            confirm.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Require(!dialog && !File.Exists(copy) && lib.Trash.Count == 0 && File.Exists(original) && File.Exists(c.File), "permanent delete removes only selected copy");
            var missing = new Clip { File = copy, Name = "missing" };
            lib.Clips.Add(missing);
            MoveToTrash(missing);
            Go(Screen.Trash);
            AskDelete(lib.Trash.Single());
            Root.UpdateLayout();
            var clear = FindVisual<Button>(Overlay).Single(b => FindVisual<TextBlock>(b).Any(t => t.Text == "仅清除记录"));
            clear.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Require(!dialog && lib.Trash.Count == 0, "missing file only offers clear record");
            var external = Ripple.Clip.From(original);
            external.Owned = AudioIdentity.Inspect(original);
            lib.Clips.Add(external);
            MoveToTrash(external);
            entry = lib.Trash.Single();
            FinishDelete((entry, true));
            Require(File.Exists(original) && lib.Trash.Count == 1, "legacy external paths cannot be deleted");
            FinishDelete((entry, false));
            var folder = Path.Combine(temp, "inputs");
            Directory.CreateDirectory(folder);
            var samples = new[] { "a.wav", "b.wav", "c.wav" }.Select(n => Path.Combine(folder, n)).ToArray();
            foreach (var sample in samples)
                File.Copy(original, sample);
            await ImportAsync([folder]);
            var batch = lib.Clips.Take(3).ToArray();
            Require(batch.All(x => Managed(x) && x.ImportedFrom != null && samples.Contains(x.ImportedFrom)), "folder import managed copies");
            foreach (var clip in batch)
                MoveToTrash(clip);
            Go(Screen.Trash);
            Toast.Visibility = Visibility.Collapsed;
            void ClickLabel(DependencyObject root, string label)
            {
                Root.UpdateLayout();
                var b = FindVisual<Button>(root).Single(b => FindVisual<TextBlock>(b).Any(t => t.Text == label));
                b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            ClickLabel(Surface, "全选");
            Require(trashSelection.Count == 3, "select all");
            ClickLabel(Surface, "取消全选");
            foreach (var control in FindVisual<Button>(Surface).Where(b => b.ToolTip is string tip && tip.StartsWith("选择 ")).Take(2).ToArray())
                control.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Require(trashSelection.Count == 2, "select individual rows");
            await Snap("batch");
            ClickLabel(Surface, "批量删除");
            await Snap("confirm-batch");
            ClickLabel(Overlay, "取消");
            Require(lib.Trash.Count == 3 && batch.All(x => File.Exists(x.File)), "cancel batch deletion");
            ClickLabel(Surface, "批量删除");
            ClickLabel(Overlay, "永久删除");
            Require(samples.All(File.Exists) && lib.Trash.Count == 1 && batch.Count(x => File.Exists(x.File)) == 1 && File.Exists(lib.Trash.Single().Clip.File), "only selected copies deleted");
            ClickLabel(Surface, "全选");
            ClickLabel(Surface, "批量删除");
            ClickLabel(Overlay, "永久删除");
            Require(samples.All(File.Exists) && lib.Trash.Count == 0, "all copies removed, original files untouched");
            await ImportAsync([], [new Clip { File = original, Name = "合并测试" }]);
            var merged = lib.Clips.Last();
            Require(Managed(merged) && merged.File != original && merged.Name == "合并测试", "merged lists copy audio");
            MoveToTrash(merged);
            FinishDelete((lib.Trash.Single(), true));
            var sources = Enumerable.Range(0, ChunkSize + 1).Select(i =>
            {
                var dirName = Path.Combine(folder, i.ToString());
                Directory.CreateDirectory(dirName);
                var file = Path.Combine(dirName, "同名.wav");
                File.Copy(inputs[2], file);
                return file;
            }).ToArray();
            await ImportAsync(sources);
            var many = lib.Clips.Take(sources.Length).ToList();
            Require(many.All(x => Managed(x) && x.Name == "同名") && many.Select(x => x.File).Distinct().Count() == sources.Length, "same file names in different directories");
            lib.Clips.RemoveRange(0, many.Count);
            lib.Trash.AddRange(many.Select(x => new TrashEntry(x, DateTime.UtcNow, 0, x.Owned)));
            Go(Screen.Trash);
            ClickLabel(Surface, "全选");
            trashPage = 1;
            Go(Screen.Trash);
            Require(trashSelection.Count == many.Count && trashSelection.Any(e => e.Clip == many.Last()), "selection persists across pages");
            ClickLabel(Surface, "批量删除");
            using (var locked = File.OpenRead(many[0].File))
                ClickLabel(Overlay, "永久删除");
            Require(lib.Trash.Single().Clip == many[0] && many.Skip(1).All(x => !File.Exists(x.File)) && sources.All(File.Exists), "batch retains locked copy and deletes remaining copies across pages");
            ClickLabel(Surface, "批量删除");
            ClickLabel(Overlay, "永久删除");
            Require(!File.Exists(many[0].File) && sources.All(File.Exists) && lib.Trash.Count == 0, "retry locked copy");
            RegisterKeys();
            lib.Mode = "仅耳机";
            lib.Monitor = .02f;
            filter = "最近播放";
            Go(Screen.Library);
            lib.Clips[0].LastPlayed = 2;
            var order = Filtered().ToArray();
            last = order[0];
            Step(1);
            Step(1);
            Require(last == order[2] && Filtered().First() == last, "recent skips follow original order while view refreshes");
            StopAll();
            OpenLibrary();
            Toast.Visibility = Visibility.Collapsed;
            covered = lib.Clips[3];
            Play(covered);
            await Task.Delay(160);
            Require(coverOverlays.TryGetValue(covered, out var playingLayer) && playingLayer.Opacity == 1 && icons[covered].Text == "\uE769", "playing a covered clip shows its pause layer");
            StopAll();
            await Task.Delay(80);
            Require(playingLayer!.Opacity == 0, "pause layer hides once playback stops");
            var longClip = lib.Clips[5];
            CardClick(longClip);
            await Task.Delay(360);
            Require(icons[longClip].Text == "\uE769" && audio.Position > .1, "instant pause icon without hover");
            CardClick(longClip);
            double paused = audio.Position;
            await Task.Delay(220);
            Require(icons[longClip].Text == "\uE768" && audio.Paused && audio.Position == paused, "click pause");
            CardClick(longClip);
            await Task.Delay(350);
            Require(!audio.Paused && audio.Position > paused, "click resume");
            lib.ClickPause = false;
            CardClick(longClip);
            Require(!audio.Paused && audio.Position < .15 && icons[longClip].Text != "\uE769", "restart mode icon and cursor");
            StopAll();
            lib.ClickPause = true;
            Toast.Visibility = Visibility.Collapsed;
            foreach (int tab in new[] { 1, 2, 3, 4, 5 })
            {
                Go((Screen)tab);
                bool keyHandled = false;
                Messages(hwnd, 0x312, 102, 0, ref keyHandled);
                await Task.Delay(190);
                Require(keyHandled && audio.Current == c && trackName.Text == c.Name && timeline.Value > 0 && playIcon.Text == "\uE769", "hotkey transport on tab " + tab);
                await Task.Delay(360);
                Require(audio.Current == null && timeline.Value == 0 && playIcon.Text == "\uE768" && trackSub.Text == "待播放", "reset on short clip end " + tab);
                last = longClip;
                Toggle();
                await Task.Delay(240);
                Log($"tab {tab} frame {audio.Snapshot()} bar={timeline.Value}, name={trackName.Text}, timer={pulse.IsEnabled} {pulse.Interval}, error={audio.Error} {Notice.Text}");
                Require(timeline.Value > 0 && Math.Abs(timeline.Value - audio.Position) < .11 && trackName.Text == longClip.Name, "bottom player on tab " + tab);
                StopAll();
            }
            lib.Appearance = "深色";
            lib.Palette = "蜜桃橙";
            Go(Screen.Library);
            Restyle();
            Toast.Visibility = Visibility.Collapsed;
            Require(Theme.Dark && Theme.Current.Name == "蜜桃橙", "dark palette");
            Require(HasCover(lib.Clips[3]) && waves[lib.Clips[3]].Color == ClipColor(lib.Clips[3]), "cover and adaptive waveform color follow the dark theme");
            await Snap("list-dark");
            var menu = BuildMenu(("播放", () => { }
            ), ("设置热键", () => { }
            ), ("编辑音效", () => { }
            ), ("剪辑与导出", () => { }
            ), ("移到垃圾箱", () => { }
            ));
            menu.Measure(new Size(300, 500));
            menu.Arrange(new Rect(menu.DesiredSize));
            menu.UpdateLayout();
            Require(menu.Items.Count == 6 && menu.ActualHeight > 100, "rounded icon menu layout");
            var mb = new RenderTargetBitmap((int)Math.Ceiling(menu.ActualWidth), (int)Math.Ceiling(menu.ActualHeight), 96, 96, PixelFormats.Pbgra32);
            mb.Render(menu);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(mb));
            using (var mf = File.Create(Path.Combine(dir, "menu.png")))
                png.Save(mf);
            Go(Screen.Settings);
            await Snap("dark");
            lib.Appearance = "跟随系统";
            Restyle();
            Require(Theme.Dark == Theme.SystemDark, "Windows appearance");
            lib.Appearance = "浅色";
            lib.Palette = "鸢尾紫";
            Restyle();
            using (var signal = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--test-tone 960 7300") { UseShellExecute = false, CreateNoWindow = true })!)
            {
                targetName = "Ripple · 测试声源";
                audio.Share(signal.Id);
                RefreshMeter();
                Go(Screen.Mixer);
                await Task.Delay(600);
                Require(audio.AppPeak > 0 && meters.Count == 1 && meters[0].bar.Peak > 0, "banner live process signal");
                await Snap("sharing");
                // Session and endpoint gain differ per machine. Check gain against a
                // measured reference from this process, without changing system volume.
                float reference = audio.AppPeak / lib.App;
                Require(reference > .0005f, "process loopback above measurement floor");
                var control = FindVisual<Slider>(Surface).Single(slider => Equals(slider.Tag, "ApplicationSend"));
                control.Value = 0;
                await Task.Delay(650);
                Require(lib.App == 0 && audio.AppPeak < reference * .02f, "live send volume mute");
                control.Value = .75;
                for (int i = 0; i < 40 && audio.AppPeak < reference * .68f; i++)
                    await Task.Delay(25);
                Log($"restore: reference={reference} volume={lib.App} peak={audio.AppPeak} active={audio.Active} pid={audio.Selected} signalEnded={signal.HasExited} status={Notice.Text} error={audio.Error}");
                Require(lib.App == .75f && Math.Abs(audio.AppPeak / reference - .75f) < .08f, "restore application send volume");
                Go(Screen.Dashboard);
                lib.Mode = "双路";
                Play(longClip);
                await Snap("dashboard");
                Require(meters.Count == 4 && meters.All(x => x.bar.Peak > 0), "separate app, clip, headphones and bus levels");
                lib.Appearance = "深色";
                lib.Palette = "松石绿";
                Restyle();
                await Snap("dashboard-dark");
                StopAll();
                await signal.WaitForExitAsync();
            }
            lib.Appearance = "浅色";
            lib.Palette = "鸢尾紫";
            Restyle();
            compact = false;
            Toast.Visibility = Visibility.Collapsed;
            lib.App = .75f;
            lib.Send = .7f;
            lib.Monitor = .65f;
            lib.Mode = "双路";
            Go(Screen.Dashboard);
            await Snap("dashboard-home");
            string json = Path.Combine(temp, "roundtrip.json");
            lib.Save(json);
            Require(Library.Load(json).Clips[2].Star, "settings round trip");
            string trim = Path.Combine(temp, "trim.wav");
            Cut(c, .1, .33, trim, true, true, .5f);
            Require(Math.Abs(Ripple.Clip.From(trim).Duration - .23) < .002, "trim reverse fade export");
            var items = await Task.Run(EnumerateApps);
            Require(items.Count > 0, "process enumeration " + items.Count);
            Go(Screen.Mixer);
            Require(ribbon != null && meters.Count == 1, "one sharing banner and meter on mixer");
            await Snap("mixer");
            Go(Screen.Studio);
            await Snap("studio");
            Require(FindVisual<TextBlock>(Surface).Any(t => t.Text == editing?.Name), "studio displays selected clip name");
            Go(Screen.Settings);
            await Snap("settings");
            Go(Screen.Library);
            Properties(c);
            await Snap("properties");
            Dismiss();
            RegisterKeys();
            Width = 960;
            Height = 682;
            await Snap("small");
            for (int i = 0; i < 70; i++)
                lib.Clips.Add(new Clip { File = c.File, Name = "test" + i });
            Fill();
            Require(tiles.Count == 32, "large library bounded cards");
            lib.Clips.RemoveRange(8, 70);
            Fill();
            lib.Mode = "仅耳机";
            lib.Monitor = .04f;
            lib.Repeat = true;
            bool handled = false;
            Messages(hwnd, 0x312, 102, 0, ref handled);
            Require(audio.Current == c && handled, "dispatch hotkey");
            Play(lib.Clips[5]);
            await Task.Delay(800);
            Require(audio.Position > 0 && audio.Error == null && audio.Active, "local output");
            Toggle();
            await Task.Delay(300);
            Require(audio.Paused && !audio.Active, "pause + idle release");
            Toggle();
            await Task.Delay(450);
            Require(audio.Position > .9, "resume");
            StopAll();
            await Task.Delay(250);
            Require(!audio.Active, "stop + release");
            using (var proc = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--test-tone 960 2500") { UseShellExecute = false, CreateNoWindow = true })!)
            {
                await Task.Delay(550);
                var running = await Task.Run(EnumerateApps);
                Require(running.Any(a => a.Id == proc.Id && a.Sound), "active audio session PID");
                var record = new MemoryStream();
                using var cap = new WasapiLoopbackCapture();
                using (var file = new WaveFileWriter(new NAudio.Utils.IgnoreDisposeStream(record), cap.WaveFormat))
                {
                    var done = new TaskCompletionSource();
                    cap.DataAvailable += (_, e) => file.Write(e.Buffer, 0, e.BytesRecorded);
                    cap.RecordingStopped += (_, _) => done.TrySetResult();
                    cap.StartRecording();
                    await Task.Delay(820);
                    cap.StopRecording();
                    await done.Task.WaitAsync(TimeSpan.FromSeconds(3));
                }
                record.Position = 0;
                using var wav = new WaveFileReader(record);
                Require(wav.TotalTime.TotalSeconds > .5, "loopback capture WAV in RAM");
                await proc.WaitForExitAsync();
            }
            string fixture = Path.Combine(Path.GetFullPath(dir), "fixtures", "album-cover.mp3");
            if (!File.Exists(fixture))
                throw new Exception("missing cover fixture " + fixture);
            await ImportAsync([fixture]);
            var song = lib.Clips[0];
            Require(song.Cover is string && song.Cover.Length > 0 && HasCover(song), "embedded album cover extracted on import");
            song.Cover = null;
            await BackfillCovers();
            Require(HasCover(song), "existing tracks gain their embedded cover on first scan");
            Require(ClipColor(song) != Accent && ClipColor(song).StartsWith("#"), "cover tint supplies the track accent");
            Require(waves[song].Color == ClipColor(song) && coverOverlays.ContainsKey(song), "embedded cover drives the waveform and overlay");
            string stereo = Path.Combine(temp, "stereo.wav");
            {
                int frames = 48000 * 3;
                var stereoSamples = new float[frames * 2];
                for (int i = 0; i < frames; i++)
                {
                    double t = i / 48000d;
                    stereoSamples[2 * i] = (float)(.02 * Math.Sin(2 * Math.PI * 440 * t));
                    stereoSamples[2 * i + 1] = (float)(.02 * Math.Sin(2 * Math.PI * 1320 * t));
                }
                using var w = new WaveFileWriter(stereo, new WaveFormat(48000, 16, 2));
                w.WriteSamples(stereoSamples, 0, stereoSamples.Length);
            }
            await ImportAsync([stereo]);
            var stereoClip = lib.Clips[0];
            Require(stereoClip.Name == "stereo" && Managed(stereoClip) && stereoClip.Cover == "", "stereo clip imported");
            string stereoCut = Path.Combine(temp, "stereo-cut.wav");
            Cut(stereoClip, .1, .35, stereoCut, true, true, .5f);
            using (var sw = new WaveFileReader(stereoCut))
                Require(sw.WaveFormat.Channels == 2 && Math.Abs(sw.TotalTime.TotalSeconds - .25) < .01, "stereo cut keeps both channels");
            lib.Mode = "双路";
            lib.Normalize = true;
            lib.Repeat = false;
            lib.Monitor = .5f;
            lib.Send = .7f;
            stereoClip.Gain = 1;
            StopAll();
            await Task.Delay(150);
            var mon = new List<float>();
            var snd = new List<float>();
            audio.MonitorProbe = b => { lock (mon) mon.AddRange(MemoryMarshal.Cast<byte, float>(b.AsSpan())); };
            audio.Probe = p => { lock (snd) snd.AddRange(p); };
            Play(stereoClip);
            await Task.Delay(1250);
            StopAll();
            await Task.Delay(160);
            audio.MonitorProbe = null;
            audio.Probe = null;
            float[] m, s;
            lock (mon)
                m = mon.ToArray();
            lock (snd)
                s = snd.ToArray();
            int monitorFrames = m.Length / 2;
            double l440 = Tone(m, 2, 0, 440, monitorFrames), l1320 = Tone(m, 2, 0, 1320, monitorFrames), r440 = Tone(m, 2, 1, 440, monitorFrames), r1320 = Tone(m, 2, 1, 1320, monitorFrames), sendRms = Rms(s, 1, 0);
            Log($"monitor frames={monitorFrames} L440={l440:F5} L1320={l1320:F5} R440={r440:F5} R1320={r1320:F5} sendRMS={sendRms:F5} unnormalizedSendRMS={.02 * .5 * .7:F5}");
            Require(monitorFrames > 24000 && l440 > .0075 && r1320 > .0075 && l1320 < .0012 && r440 < .0012, "headphone monitor keeps the stereo channels separated");
            Require(Math.Abs(l440 - .010) < .002, "headphone monitor keeps original dynamics without normalization");
            Require(sendRms > .0085, "microphone send is normalized independently");
            await ReviewCases(temp, song, stereoClip, Require, Log);
            lib.Appearance = "浅色";
            Restyle();
            await VoiceCases(temp, Require, Snap);
            await PanelCases(temp, Require, Snap);
            Log("PASS ALL");
        }
        catch (Exception e) { Log(e.ToString()); Application.Current.Shutdown(1); }
        finally
        {
            if (IsLoaded) Close();
            // Cancelled preview workers release their file handles off the UI thread.
            for (int retry = 0; ; retry++)
            {
                try { Directory.Delete(temp, true); break; }
                catch (IOException) when (retry < 20) { Thread.Sleep(50); }
            }
        }
    }
    static IEnumerable<T> FindVisual<T>(DependencyObject root) where T : DependencyObject
    {
        if (root is T s)
            yield return s;
        for (int j = 0; j < VisualTreeHelper.GetChildrenCount(root); j++)
        foreach (var child in FindVisual<T>(VisualTreeHelper.GetChild(root, j)))
            yield return child;
    }
    static double Tone(float[] data, int channels, int channel, int hz, int frames)
    {
        frames = Math.Min(frames, Math.Max(0, data.Length / channels));
        double re = 0, im = 0;
        for (int i = 0; i < frames; i++)
        {
            double a = data[i * channels + channel], t = i * 2 * Math.PI * hz / 48000;
            re += a * Math.Cos(t);
            im += a * Math.Sin(t);
        }
        return 2 * Math.Sqrt(re * re + im * im) / Math.Max(1, frames);
    }
    static double Rms(float[] data, int channels, int channel)
    {
        int frames = Math.Max(0, data.Length / channels);
        double sum = 0;
        for (int i = 0; i < frames; i++)
        {
            double a = data[i * channels + channel];
            sum += a * a;
        }
        return Math.Sqrt(sum / Math.Max(1, frames));
    }
}

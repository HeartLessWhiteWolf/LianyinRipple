namespace Ripple;

public partial class Shell
{
    ClipPreview? cutPreview;
    Action? toggleCut, resetCut;
    Action<bool>? editHistory;
    bool HandleEditKey(Key key, ModifierKeys modifiers)
    {
        if (page != Screen.Studio || editHistory == null || key != Key.Z ||
            (modifiers != ModifierKeys.Control && modifiers != (ModifierKeys.Control | ModifierKeys.Shift)))
            return false;
        editHistory(modifiers.HasFlag(ModifierKeys.Shift));
        return true;
    }
    void StopCutPreview()
    {
        if (cutPreview == null)
            return;
        cutPreview.Cancel();
        cutPreview = null;
        resetCut?.Invoke();
    }

    WasapiCapture? recording;
    DateTime recordStart;
    WaveFileWriter? writer;
    string recordFile = "";
    readonly object recordingGate = new();
    string RecordingPath()
    {
        string dir = Path.Combine(dataRoot, "Recordings");
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + "-" + Guid.NewGuid().ToString("N") + ".wav");
    }
    void StartRecord(bool desktop)
    {
        try
        {
            StopCutPreview();
            recordFile = RecordingPath();
            recording = desktop ? new WasapiLoopbackCapture() : new WasapiCapture();
            writer = new WaveFileWriter(recordFile, recording.WaveFormat);
            recording.DataAvailable += (sender, e) => { lock (recordingGate) if (sender == recording) writer?.Write(e.Buffer, 0, e.BytesRecorded); };
            recording.RecordingStopped += (sender, e) => { if (e.Exception != null) Dispatcher.BeginInvoke(() => { if (recording == sender) { EndRecord(false); Info(e.Exception.Message); } }); };
            recordStart = DateTime.Now;
            recording.StartRecording();
            RefreshMeter();
            Go(Screen.Studio);
        }
        catch (Exception e) { EndRecord(false); Info(e.Message); }
    }
    void EndRecord(bool persist, bool stay = false)
    {
        if (recording == null)
            return;
        var src = recording;
        recording = null;
        src.StopRecording();
        src.Dispose();
        lock (recordingGate)
        {
            writer?.Dispose();
            writer = null;
        }
        if (persist)
            try
            {
                AddRecording(recordFile, "录音 " + recordStart.ToString("HH.mm.ss"));
                if (!stay || page == Screen.Studio && !closing)
                    Go(Screen.Studio);
            }
            catch (Exception e) { Info(e.Message); }
    }
    void AddRecording(string path, string name)
    {
        var clip = Ripple.Clip.From(path, "录音与创作");
        clip.Name = name;
        clip.Owned = AudioIdentity.Inspect(path);
        clip.Cover = "";
        if (clip.Duration <= 0)
            throw new InvalidDataException("没有录到声音");
        lib.Clips.Insert(0, clip);
        editing = clip;
        last = audio.Current ?? clip;
        Save();
        RegisterKeys();
        UpdatePlayer();
        Info("已保存到音效库");
    }
    sealed class History(ClipEdit edit)
    {
        public ClipEdit Value = edit;
        public Stack<ClipEdit> Past = new(), Future = new();
        public bool Loop;
        public double Zoom = 1;
    }
    readonly Dictionary<Clip, History> drafts = new();
    UIElement Studio()
    {
        counter = Txt("00:00", 17, "#D94769", true);
        var rec = recording == null ? Row(Pill("录制电脑声音", () => StartRecord(true), true, "\uE7F8"), Pill("录制默认麦克风", () => StartRecord(false), false, "\uE720").M(10)) :
         Row(counter.M(0, 0, 16), Pill("完成并保存", () => EndRecord(true), true, "\uE71A"));
        var top = Section("快速录制", rec.M(0, 5, 0, 8));
        editing ??= last;
        if (editing == null)
            return Page("录音与剪辑", top, Section("剪辑", Pill("导入音效", PickFiles)));
        var c = editing;
        var picker = new ComboBox { ItemsSource = lib.Clips, DisplayMemberPath = "Name", SelectedItem = c, Width = 235 };
        picker.SelectionChanged += (_, _) => { if (picker.SelectedItem is Clip x && x != editing) { editing = x; Go(Screen.Studio); } };
        var wave = new Wave { Height = 66, Detailed = true, Color = ClipColor(c) };
        wave.Load(c);
        Slider start = new Slider { Maximum = c.Duration }, end = new Slider { Maximum = c.Duration, Value = c.Duration };
        TextBlock a = Txt("0.000 s"), z = Txt($"{c.Duration:F3} s");
        if (!drafts.TryGetValue(c, out var h))
            drafts[c] = h = new(new(c, 0, c.Duration, false, false, 1));
        var d = h.Value;
        bool reverse = d.Reverse, fade = d.Fade;
        float gain = d.Volume;
        int fadeMs = d.FadeMs;
        start.Value = d.Start;
        end.Value = d.End;
        ClipEdit Selection() => new(c, start.Value, end.Value, reverse, fade, gain, fadeMs);
        Button Tool(string icon, string name, Action action)
        {
            var button = IBtn(icon, name, action, Accent).Size(38, 38);
            button.Background = B(Soft);
            System.Windows.Automation.AutomationProperties.SetName(button, name);
            ToolTipService.SetShowOnDisabled(button, true);
            return button;
        }
        var undo = Tool("\uE7A7", "撤销  Ctrl+Z", () => editHistory?.Invoke(false));
        var redo = Tool("\uE7A6", "重做  Ctrl+Shift+Z", () => editHistory?.Invoke(true));
        void UpdateHistory()
        {
            undo.IsEnabled = h.Past.Count > 0;
            redo.IsEnabled = h.Future.Count > 0;
        }
        UpdateHistory();
        bool restoring = false, dragging = false;
        // A drag produces many ValueChanged events but only one undo step.
        void TrackDrag(UIElement element)
        {
            element.GotMouseCapture += (_, _) => dragging = true;
            element.LostMouseCapture += (_, _) =>
            {
                if (!dragging) return;
                dragging = false;
                Remember();
            };
        }
        TrackDrag(wave);
        TrackDrag(start);
        TrackDrag(end);
        void Remember()
        {
            if (restoring || dragging)
                return;
            var next = Selection();
            if (next == h.Value)
                return;
            if (h.Past.Count >= 200)
            {
                var recent = h.Past.Take(100).Reverse().ToArray();
                h.Past.Clear();
                foreach (var edit in recent)
                    h.Past.Push(edit);
            }
            h.Past.Push(h.Value);
            h.Future.Clear();
            h.Value = next;
            UpdateHistory();
        }
        var play = Pill("试听选区", () => toggleCut?.Invoke(), true, "\uE768");
        play.Width = 122;
        play.ToolTip = "空格键试听或暂停，仅使用监听设备";
        var stop = Tool("\uE71A", "停止试听", StopCutPreview);
        var clock = Txt("", 12, Ink, true);
        var status = Txt("仅本地试听", 12, Sub);
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
        string Time(double seconds) => TimeSpan.FromSeconds(seconds).ToString(@"mm\:ss\.ff");
        void DrawTime(double seconds)
        {
            clock.Text = Time(seconds) + "  /  " + Time(end.Value - start.Value);
        }
        void Refresh()
        {
            var session = cutPreview;
            bool active = session != null;
            bool paused = session?.Paused == true;
            bool preparing = active && !session!.Playing;
            string label = preparing ? "准备中" : !active ? "试听选区" : paused ? "继续试听" : "暂停试听";
            play.Content = Row(Icon(active && !paused && !preparing ? "\uE769" : "\uE768", 15, "White").M(0, 0, 8),
                Txt(label, 13, "White", true));
            play.IsEnabled = recording == null && !preparing;
            stop.IsEnabled = active;
            status.Text = recording != null ? "录制完成后可试听" : preparing ? "正在处理选区…" : paused ? "试听已暂停" : "仅本地试听";
        }
        void Reset()
        {
            timer.Stop();
            wave.CursorPosition = null;
            wave.InvalidateVisual();
            DrawTime(0);
            Refresh();
        }
        resetCut = Reset;
        timer.Tick += (_, _) =>
        {
            if (cutPreview is not { } session)
            {
                timer.Stop();
                return;
            }
            if (!play.IsEnabled && session.Playing)
                Refresh();
            if (session.Paused && wave.CursorPosition != null)
            {
                timer.Stop();
                return;
            }
            double seconds = Math.Min(session.Position / 48000d, end.Value - start.Value);
            DrawTime(seconds);
            wave.CursorPosition = (reverse ? end.Value - seconds : start.Value + seconds) / Math.Max(.001, c.Duration);
            wave.InvalidateVisual();
        };
        async void TogglePreview()
        {
            if (recording != null)
                return;
            if (cutPreview is { } active)
            {
                if (active.Playing)
                {
                    active.Paused = !active.Paused;
                    if (active.Paused && wave.CursorPosition != null)
                        timer.Stop();
                    else
                        timer.Start();
                    Refresh();
                }
                return;
            }
            var session = new ClipPreview(Selection(), lib.Output);
            cutPreview = session;
            Refresh();
            timer.Start();
            try
            {
                await session.PlayAsync();
                if (h.Loop && cutPreview == session && !closing)
                {
                    cutPreview = null;
                    TogglePreview();
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { if (cutPreview == session && !closing) Info("试听失败 · " + ex.Message); }
            finally
            {
                if (cutPreview == session)
                {
                    cutPreview = null;
                    Reset();
                }
                session.Dispose();
            }
        }
        toggleCut = TogglePreview;
        Reset();
        void SelectionChanged()
        {
            StopCutPreview();
            Remember();
            a.Text = $"{start.Value:F3} s";
            z.Text = $"{end.Value:F3} s";
            wave.Progress = start.Value / Math.Max(.001, c.Duration);
            wave.SelectionEnd = end.Value / Math.Max(.001, c.Duration);
            wave.InvalidateVisual();
            DrawTime(0);
        }
        start.ValueChanged += (_, _) => { start.Value = Math.Min(start.Value, Math.Max(0, end.Value - .01)); SelectionChanged(); };
        end.ValueChanged += (_, _) => { end.Value = Math.Max(end.Value, Math.Min(c.Duration, start.Value + .01)); SelectionChanged(); };
        SelectionChanged();
        var zoom = new ScrollViewer { Content = wave, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };
        void Scale() => wave.Width = Math.Max(1, zoom.ActualWidth - 2) * h.Zoom;
        zoom.SizeChanged += (_, _) => Scale();
        zoom.ScrollChanged += (_, _) =>
        {
            wave.VisibleStart = zoom.HorizontalOffset;
            wave.VisibleWidth = zoom.ViewportWidth;
            wave.InvalidateVisual();
        };
        zoom.ToolTip = "滚轮缩放波形，拖动调整选区";
        zoom.PreviewMouseWheel += (_, e) =>
        {
            e.Handled = true;
            double next = Math.Clamp(h.Zoom * Math.Pow(1.2, e.Delta / 120d), 1, 32);
            if (next == h.Zoom) return;
            double x = Math.Clamp(e.GetPosition(zoom).X, 0, zoom.ViewportWidth);
            double offset = (zoom.HorizontalOffset + x) * next / h.Zoom - x;
            h.Zoom = next;
            Scale();
            zoom.ScrollToHorizontalOffset(offset);
        };
        Slider edge = start;
        double At(MouseEventArgs e) => Math.Clamp(e.GetPosition(wave).X / Math.Max(1, wave.ActualWidth), 0, 1) * c.Duration;
        wave.MouseLeftButtonDown += (_, e) =>
        {
            var t = At(e);
            edge = Math.Abs(t - start.Value) <= Math.Abs(t - end.Value) ? start : end;
            wave.CaptureMouse();
            edge.Value = t;
        };
        wave.MouseMove += (_, e) => { if (wave.IsMouseCaptured) edge.Value = At(e); };
        wave.MouseLeftButtonUp += (_, _) => wave.ReleaseMouseCapture();
        async void Trim()
        {
            try
            {
                var (l, r) = await Task.Run(() =>
                {
                    using var file = new AudioFileReader(c.File);
                    float[] buf = new float[8192];
                    long first = -1, last = -1, total = 0;
                    int n;
                    while ((n = file.Read(buf, 0, buf.Length)) > 0)
                    {
                        for (int i = 0; i < n; i++)
                            if (Math.Abs(buf[i]) > .005f)
                            {
                                if (first < 0)
                                    first = total + i;
                                last = total + i;
                            }
                        total += n;
                    }
                    double hz = file.WaveFormat.SampleRate * file.WaveFormat.Channels;
                    return (first / hz, last / hz);
                });
                if (!wave.IsLoaded)
                    return;
                if (l < 0)
                {
                    Info("未找到有效声音");
                    return;
                }
                restoring = true;
                try
                {
                    start.Value = 0;
                    end.Value = Math.Min(c.Duration, r + .04);
                    start.Value = Math.Max(0, l - .04);
                }
                finally { restoring = false; }
                Remember();
            }
            catch (Exception ex) { Info(ex.Message); }
        }
        var opts = Row(Txt("反向", 13, Sub), Switch(reverse, b => { StopCutPreview(); reverse = b; Remember(); }, out var setReverse).M(9, 0, 16),
            Txt("淡入淡出", 13, Sub), Switch(fade, b => { StopCutPreview(); fade = b; Remember(); }, out var setFade).M(9, 0, 18),
            Txt("音量", 13, Sub), Volume(gain, v => { StopCutPreview(); gain = (float)v; Remember(); }, 125, out var gainSlider).M(9));
        var ramp = Adjust("渐变时长", 1, 3000, fadeMs, " ms", v => { StopCutPreview(); fadeMs = v; Remember(); }, out var fadeSlider);
        TrackDrag(gainSlider);
        TrackDrag(fadeSlider);
        void RestoreEdit(Stack<ClipEdit> from, Stack<ClipEdit> to)
        {
            if (!from.TryPop(out var edit))
                return;
            StopCutPreview();
            to.Push(h.Value);
            restoring = true;
            try
            {
                start.Value = 0;
                end.Value = edit.End;
                start.Value = edit.Start;
                setReverse(reverse = edit.Reverse);
                setFade(fade = edit.Fade);
                gainSlider.Value = gain = edit.Volume;
                fadeSlider.Value = fadeMs = edit.FadeMs;
                h.Value = edit;
                SelectionChanged();
            }
            finally { restoring = false; }
        }
        editHistory = forward =>
        {
            if (dragging) return;
            if (forward) RestoreEdit(h.Future, h.Past);
            else RestoreEdit(h.Past, h.Future);
            UpdateHistory();
        };
        var extra = Row(Pill("裁去首尾静音", Trim),
            Txt("循环", 12, Sub).M(10), Switch(h.Loop, v => h.Loop = v).M(6));
        var cuts = GridOf([58, -1, 90, 58, -1, 88]);
        cuts.Add(Txt("起点", 13, Sub));
        cuts.Add(start, 1);
        cuts.Add(a.M(9), 2);
        cuts.Add(Txt("终点", 13, Sub), 3);
        cuts.Add(end, 4);
        cuts.Add(z.M(9), 5);
        var transport = GridOf([0, -1, 0]);
        transport.Add(Row(play, stop.M(8), undo.M(16), redo.M(6)));
        transport.Add(clock.M(12), 1);
        transport.Add(Row(Icon("\uE7F6", 14, Sub).M(0, 0, 6), status), 2);
        async void Export(bool library)
        {
            StopCutPreview();
            var selection = Selection();
            string file = RecordingPath();
            if (!library)
            {
                var dialogSave = new Microsoft.Win32.SaveFileDialog { Filter = "PCM WAV|*.wav", FileName = "Ripple-clip.wav" };
                if (dialogSave.ShowDialog(this) != true)
                    return;
                file = dialogSave.FileName;
            }
            try
            {
                await Task.Run(() => Cut(selection, file));
                if (library)
                {
                    AddRecording(file, c.Name + " · 剪辑");
                    Go(Screen.Studio);
                }
                else
                    Info("已导出 WAV");
            }
            catch (Exception ex) { Info(ex.Message); }
        }
        var controls = GridOf([-1, 0]);
        controls.Add(picker.Align());
        controls.Add(Row(Pill("导出 WAV", () => Export(false)), Pill("另存到音效库", () => Export(true), true).M(8)), 1);
        return Page("录音与剪辑", top, Section("波形剪辑", controls, Box(zoom, "#F4F4FF", 12, 10).M(0, 12, 0, 10), transport, cuts.M(0, 10), opts.M(0, 10, 0, 5), extra.M(0, 6), ramp));
    }
}

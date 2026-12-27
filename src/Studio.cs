namespace Ripple;

public partial class Shell
{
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
    void EndRecord(bool persist)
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
        var wave = new Wave { Height = 82, Detailed = true, Color = ClipColor(c) };
        wave.Load(c);
        Slider start = new Slider { Maximum = c.Duration }, end = new Slider { Maximum = c.Duration, Value = c.Duration };
        TextBlock a = Txt("0.000 s"), z = Txt($"{c.Duration:F3} s");
        start.ValueChanged += (_, _) => { start.Value = Math.Min(start.Value, Math.Max(0, end.Value - .01)); a.Text = $"{start.Value:F3} s"; wave.Progress = start.Value / Math.Max(.01, c.Duration); wave.InvalidateVisual(); };
        end.ValueChanged += (_, _) => { end.Value = Math.Max(end.Value, Math.Min(c.Duration, start.Value + .01)); z.Text = $"{end.Value:F3} s"; };
        var cuts = GridOf([58, -1, 90, 58, -1, 88]);
        cuts.Add(Txt("起点", 13, Sub));
        cuts.Add(start, 1);
        cuts.Add(a.M(9), 2);
        cuts.Add(Txt("终点", 13, Sub), 3);
        cuts.Add(end, 4);
        cuts.Add(z.M(9), 5);
        bool reverse = false, fade = false;
        float gain = 1;
        var opts = Row(Txt("反向", 13, Sub), Switch(false, b => reverse = b).M(9, 0, 16), Txt("淡入淡出", 13, Sub), Switch(false, b => fade = b).M(9, 0, 18), Txt("音量", 13, Sub), Volume(1, v => gain = (float)v, 125).M(9));
        async void Export(bool library)
        {
            string file = RecordingPath();
            if (!library)
            {
                var dialogSave = new Microsoft.Win32.SaveFileDialog { Filter = "PCM WAV|*.wav", FileName = "Ripple-clip.wav" };
                if (dialogSave.ShowDialog(this) != true)
                    return;
                file = dialogSave.FileName;
            }
            double x = start.Value, y = end.Value;
            try
            {
                await Task.Run(() => Cut(c, x, y, file, reverse, fade, gain));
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
        return Page("录音与剪辑", top, Section("波形剪辑", controls, Box(wave, "#F4F4FF", 12, 14).M(0, 14, 0, 10), cuts, opts.M(0, 15, 0, 7)));
    }
}

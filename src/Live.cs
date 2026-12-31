namespace Ripple;

sealed class MonitorDsp : IDisposable
{
    [DllImport("RippleCapture")] static extern IntPtr CreateMonitor();
    [DllImport("RippleCapture")] static extern void FreeMonitor(IntPtr handle);
    [DllImport("RippleCapture")] static extern void ProcessMonitor(IntPtr handle, [In, Out] float[] data, int count, long word, long extra, int rate);
    IntPtr handle = CreateMonitor();
    public void Apply(float[] data, int count, long word, long extra, int rate = 48000)
    {
        if (handle == IntPtr.Zero)
            throw new OutOfMemoryException();
        if ((uint)count > data.Length)
            throw new ArgumentOutOfRangeException(nameof(count));
        ProcessMonitor(handle, data, count, word, extra, rate);
    }
    public void Dispose()
    {
        FreeMonitor(handle);
        handle = IntPtr.Zero;
    }
}

public partial class Shell
{
    CancellationTokenSource? ear;
    volatile Ripple.Tone monitorTone = new();
    void StatusUpdate()
    {
        syncBar?.Invoke();
        if (ear != null)
            monitorTone = lib.ToneNow;
        string text = string.Join("    ·    ", new[] {
            recording == null ? "" : "● 录音 " + Clock((DateTime.Now-recordStart).TotalSeconds),
            micName == "未绑定麦克风" ? "未绑定 · 点此配置" :
              Masked ? (audio.Connected ? audio.Muted ? "已屏蔽说话声" : "发送时屏蔽人声" : "屏蔽未确认") :
              audio.Voice == 0 ? "麦克风原声" : lib.VoiceName(lib.Preset),
            ear == null ? "" : "变声耳返", speech == null ? "" : dryRun ? "口令测试中" : "口令监听中",
            audio.Selected == 0 ? "" : "共享 " + targetName,
            audio.PttDown ? "按住 " + lib.Ptt : "",
            audio.Connected ? "发送缓冲已连接" : ""
        }.Where(x => x != ""));
        if (StatusLine.Text == text && StatusLine.Foreground == B(Masked || recording != null ? "#D94769" : Sub))
            return;
        StatusLine.Text = text;
        StatusLine.ToolTip = text + "\n点击检查设备";
        StatusLine.Foreground = B(Masked || recording != null ? "#D94769" : Sub);
        if (tray != null)
            tray.Text = "涟音 Ripple · " + text[..Math.Min(90, text.Length)];
    }

    UIElement BlockRows() => Col(
        SelectRow("屏蔽我的说话声", "队友仍能听到音效和共享应用，耳返和语音触发照常工作", LiveSwitch(() => audio.Muted, _ => Mute())),
        SelectRow("共享应用时屏蔽我的说话声", "从开始共享到停止共享，应用静音时也会屏蔽", Switch(lib.BlockApp ?? lib.Block, v => lib.BlockApp = v)),
        SelectRow("发送音效时屏蔽我的说话声", "仅在向队友播放音效时生效，选择「仅自己」时不屏蔽", Switch(lib.BlockFx ?? lib.Block, v => lib.BlockFx = v)));
    void Mute()
    {
        if (!audio.Muted && micName == "未绑定麦克风")
        {
            RefreshVoiceUi();
            CheckPanel();
            return;
        }
        audio.SetMute(!audio.Muted);
        RefreshMeter();
        RefreshVoiceUi();
        Info(audio.Muted ? "仅屏蔽经 Ripple 处理的人声，直接读取原始麦克风的应用仍能听到你" : "已解除手动静音");
    }
    UIElement EarControls(bool compact)
    {
        var toggle = LiveSwitch(() => ear != null, _ => ToggleReturn());
        toggle.Tag = "VoiceReturn";
        toggle.ToolTip = "只在耳机中听当前音色，不改变通话声音";
        var title = Row(Icon("\uE7F6", 17, Accent).M(0, 0, 9), Txt("变声耳返", 15, Ink, true));
        var level = Txt("", 13, Accent, true).Align(HorizontalAlignment.Right);
        var slider = new Slider
        {
            Tag = "ReturnVolume",
            Minimum = 0,
            Maximum = 100,
            TickFrequency = 1,
            IsSnapToTickEnabled = true,
            Value = Math.Round(lib.ReturnVolume * 100),
            ToolTip = "耳返音量 · 只影响本地耳机"
        };
        System.Windows.Automation.AutomationProperties.SetName(slider, "耳返音量");
        System.Windows.Automation.AutomationProperties.SetName(toggle, "变声耳返");
        level.Text = $"{slider.Value:0}%";
        slider.ValueChanged += (_, _) =>
        {
            lib.ReturnVolume = (float)(slider.Value / 100);
            level.Text = $"{slider.Value:0}%";
            Save();
        };
        var volume = GridOf([70, -1, 50]);
        volume.Add(Txt("耳返音量", 13, Sub));
        volume.Add(slider, 1);
        volume.Add(level, 2);
        var hint = Txt("只在本地听当前音色，开启前请戴好耳机", 12, Sub);
        if (compact)
        {
            var row = GridOf([118, 52, 30, -1]);
            row.Add(title);
            row.Add(toggle.Align(), 1);
            row.Add(volume, 3);
            return Box(Col(row, hint.M(0, 6)), "White", 16, 16, true).M(0, 0, 0, 12);
        }
        var heading = GridOf([-1, 0]);
        heading.Height = 38;
        heading.Add(title);
        heading.Add(toggle, 1);
        heading.ToolTip = hint.Text;
        return Col(heading, volume.M(0, 6));
    }

    UIElement LiveTools()
    {
        var names = lib.VoiceChoices().ToList();
        var select = new ComboBox { Height = 36, ItemsSource = names, SelectedItem = names.Find(v => v.Id == lib.Preset), ToolTip = "选择通话和耳返使用的音色" };
        select.SelectionChanged += (_, _) => { if (select.SelectedItem is VoiceChoice t && t.Id != lib.Preset) ChooseVoice(t.Id); };
        syncTone += () => select.SelectedItem = names.Find(v => v.Id == lib.Preset);
        var voice = GridOf([94, -1, 49, 42]);
        voice.Height = 38;
        voice.Add(Row(Icon("\uE720", 17, Accent).M(0, 0, 9), Txt("通话变声", 15, Ink, true)));
        voice.Add(select, 1);
        var tune = IBtn("\uE9E9", "打开实时变声，编辑音色", () => Go(Screen.Voice), Accent);
        tune.Background = B(Soft);
        System.Windows.Automation.AutomationProperties.SetName(tune, "编辑音色");
        voice.Add(tune.Align(HorizontalAlignment.Center), 2);
        var enabled = LiveSwitch(() => audio.Voice != 0, EnableVoice);
        System.Windows.Automation.AutomationProperties.SetName(enabled, "通话变声");
        enabled.ToolTip = "让队友听到所选音色，关闭后仍可在耳机中试听";
        voice.Add(enabled, 3);
        var divider = new Border { Background = B(Line), Height = 1 };
        var grid = GridOf([-1, 14, -1]);
        grid.Add(Box(Col(voice, divider.M(0, 10, 0, 8), EarControls(false)), "White", 16, 18, true));
        grid.Add(SpeechCard(), 2);
        return grid.M(0, 0, 0, 12);
    }

    UIElement QuickSounds()
    {
        var sounds = lib.Clips.Where(c => c.Pinned || c.Star || c.LastPlayed > 0)
            .OrderByDescending(c => c.Pinned ? 2 : c.Star ? 1 : 0).ThenByDescending(c => c.Pinned ? 0 : c.LastPlayed).Take(4).ToArray();
        if (sounds.Length == 0)
            return new Grid();
        var pads = GridOf([-1, 12, -1], [0, 0]);
        for (int i = 0; i < sounds.Length; i++)
        {
            var c = sounds[i];
            var row = GridOf([28, -1, 0]);
            row.Add(Icon("\uE768", 14, Accent).Align());
            row.Add(Txt(c.Name, 13, Ink), 1);
            row.Add(Txt(c.Hotkey, 12, Sub).M(8), 2);
            var pad = Btn(row, () => CardClick(c), Soft, c.Name);
            pad.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            pads.Add(pad.M(0, 4, 0, 4), i % 2 * 2, i / 2);
        }
        return Section("常用音效", pads);
    }
    bool probing;
    void CheckPanel()
    {
        UpdateDevice();
        var list = new StackPanel();
        void Check(string title, bool ok, string text) => list.Add(Txt((ok ? "✓   " : "!    ") + title + "    " + text, 13, ok ? Ink : "#D94769").M(0, 5, 0, 5));
        try
        {
            var id = Devices.Installed;
            Check("发送设备", micName != "未绑定麦克风", micName);
            Check("变声扩展", VoiceAvailable(), VoiceAvailable() ? "已安装 V2" : "请安装或更新");
            Check("发送缓冲", File.Exists(Devices.Bus) && new FileInfo(Devices.Bus).Length == 262208, audio.Connected ? "已连接" : "待连接");
            using var e = new MMDeviceEnumerator();
            var output = Devices.All(DataFlow.Render).FirstOrDefault(d => d.Id == lib.Output || lib.Output == "");
            Check("监听输出", output != null, lib.Output == "" ? "跟随系统" : output?.Name ?? "已断开");
            var permission = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone", "Value", null) as string;
            Check("麦克风权限", permission == "Allow", permission == "Allow" ? "用户已允许，实际访问以试听为准" : "请检查 Windows 隐私设置");
            int missing = lib.Clips.Select((c, i) => c.Hotkey != "" && !bindings.ContainsKey(100 + i)).Count(x => x);
            Check("音效热键", !lib.ClipHotkeys || missing == 0, lib.ClipHotkeys ? $"{missing} 个未注册" : "已在总控台关闭");
            if (id != "")
            {
                using var device = e.GetDevice("{0.0.1.00000000}." + id);
                bool raw = device.Properties[new PropertyKey(new Guid("8943b373-388c-4395-b557-bc6dbaffafdb"), 2)]?.Value is true;
                Check("RAW 原声", raw, raw ? "支持" : "此设备无法使用原声监听");
            }
        }
        catch (Exception ex) { Check("设备检测", false, ex.Message); }
        var probe = Txt("仅读取输入帧数，不保存或播放录音。", 12, Sub);
        async void ProbeInput()
        {
            if (probing)
                return;
            probing = true;
            probe.Text = "正在等待麦克风数据…";
            try
            {
                int frames = await Task.Run(() =>
                {
                    using var mic = new RawMic(2);
                    var samples = new float[8192];
                    int total = 0;
                    var time = Stopwatch.StartNew();
                    while (total < 12000 && time.ElapsedMilliseconds < 2000)
                        total += mic.Read(samples);
                    return total;
                });
                probe.Text = frames > 0 ? $"收到 {frames} 帧 · 通道有数据，不代表队友已听到" : "未收到音频帧 · 请检查 USB 连接及系统重启提示";
            }
            catch (Exception ex) { probe.Text = ex.Message; }
            finally { probing = false; }
        }
        ShowPanel("通话前自检", Col(Txt("先绑定麦克风，再在游戏中选择同一设备。建议佩戴耳机。", 13, Sub), list.M(0, 12), SelectRow("检查实际输入", "短暂读取绑定麦克风", Pill("检测输入", ProbeInput)), probe,
          Row(Pill("设备设置", () => { Dismiss(); Go(Screen.Settings); }, true),
              Pill("更新扩展", () => { Dismiss(); RequestUpdate(); }).M(8),
              Pill("变声设置", () => { Dismiss(); Go(Screen.Voice); }).M(8)).M(0, 15)), 540);
    }

    void StopReturn()
    {
        ear?.Cancel();
        ear = null;
    }
    async void ToggleReturn()
    {
        if (ear != null)
        {
            StopReturn();
            RefreshVoiceUi();
            return;
        }
        using var stop = new CancellationTokenSource();
        ear = stop;
        monitorTone = lib.ToneNow;
        RefreshMeter();
        RefreshVoiceUi();
        try
        {
            await Task.Run(() => MonitorLoop(stop.Token));
        }
        catch (Exception e) { if (!stop.IsCancellationRequested) Info("耳返已停 · " + e.Message); }
        finally { if (ear == stop) { StopReturn(); RefreshVoiceUi(); StatusUpdate(); } }
    }
#if RIPPLE_TESTS
    int returnedFrames;
#endif
    void MonitorLoop(CancellationToken token)
    {
        using var devices = new MMDeviceEnumerator();
        string id = lib.Output;
        using var target = id == "" ? devices.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia) : devices.GetDevice(id);
        using var player = new WasapiOut(target, AudioClientShareMode.Shared, true, 30);
        var wave = new BufferedWaveProvider(WaveFormat.CreateIeeeFloatWaveFormat(48000, 1)) { BufferDuration = TimeSpan.FromMilliseconds(160) };
        player.Init(wave);
        using var dsp = new MonitorDsp();
        var samples = new float[8192];
        var bytes = new byte[samples.Length * 4];
        long checkedAt = 0;
        void CheckOutput()
        {
            if (Environment.TickCount64 < checkedAt)
                return;
            checkedAt = Environment.TickCount64 + 250;
            using var current = id == "" ? devices.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia) : devices.GetDevice(id);
            if (current.ID != target.ID || current.State != DeviceState.Active)
                throw new IOException("输出设备已切换");
        }
        using (var input = new RawMic(1))
        {
            if (token.IsCancellationRequested)
                return;
            CheckOutput();
            player.Play();
            long lastData = Environment.TickCount64;
            Ripple.Tone? prior = null;
            long word = 0, extra = 0;
            while (!token.IsCancellationRequested)
            {
                CheckOutput();
                int n = input.Read(samples);
                if (token.IsCancellationRequested)
                    return;
                if (n == 0)
                {
                    if (Environment.TickCount64 - lastData > 2000)
                        throw new IOException("未收到音频帧，请检查 USB 连接及系统重启提示");
                    continue;
                }
                lastData = Environment.TickCount64;
                if (player.PlaybackState != PlaybackState.Playing)
                    throw new IOException("耳机已断开");
                var t = monitorTone;
                if (prior != t)
                {
                    word = t.Pack();
                    extra = t.Extra();
                    prior = t;
                }
                dsp.Apply(samples, n, word, extra);
                float vol = Math.Clamp(lib.ReturnVolume, 0, 1);
                for (int i = 0; i < n; i++)
                    samples[i] = Math.Clamp(samples[i] * vol, -1, 1);
                Buffer.BlockCopy(samples, 0, bytes, 0, n * 4);
                if (wave.BufferedBytes + n * 4 > wave.BufferLength)
                    wave.ClearBuffer();
                wave.AddSamples(bytes, 0, n * 4);
#if RIPPLE_TESTS
                Interlocked.Add(ref returnedFrames, n);
#endif
            }
        }
    }
    void Advanced()
    {
        var t = lib.ToneNow;
        void Set(Ripple.Tone next)
        {
            lib.SetTone(next);
            monitorTone = next;
            if (audio.Voice != 0)
                audio.SetVoice(next.Pack(), next.Extra());
            Save();
        }
        ShowPanel("音色精调", Col(
            Adjust("低频", -12, 12, t.Low, " dB", v => Set(lib.ToneNow with { Low = v })),
            Adjust("中频", -12, 12, t.Mid, " dB", v => Set(lib.ToneNow with { Mid = v })),
            Adjust("高频", -12, 12, t.High, " dB", v => Set(lib.ToneNow with { High = v })),
            Adjust("弱声降噪", 0, 100, t.Clean, "%", v => Set(lib.ToneNow with { Clean = v })),
            Adjust("噪声门", 0, 100, t.Gate, "%", v => Set(lib.ToneNow with { Gate = v })),
            Adjust("压缩", 0, 100, t.Compress, "%", v => Set(lib.ToneNow with { Compress = v })),
            Adjust("混响", 0, 100, t.Room, "%", v => Set(lib.ToneNow with { Room = v })),
            Adjust("湿声比例", 0, 100, t.Mix, "%", v => Set(lib.ToneNow with { Mix = v })),
            Row(Pill("撤销本次调整", () => { Set(t); Dismiss(); syncTone?.Invoke(); }), Pill("完成", () => { Dismiss(); syncTone?.Invoke(); }, true).M(10)).M(0, 10)), 500);
    }
}

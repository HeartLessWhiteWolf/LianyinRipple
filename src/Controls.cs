using Microsoft.Win32;
using NAudio.CoreAudioApi.Interfaces;
namespace Ripple;

public partial class Shell
{
    TextBlock? counter;
    static Border PttNote()
    {
        var text = Txt("开启后，向麦克风发送音效或共享应用时，涟音会模拟按住发言键，全部发送结束后松开。共享期间即使应用静音也会一直开麦。选择「仅自己」播放音效时不会触发。切换窗口前请先停止共享，避免按键影响其他应用。", 13, Ink);
        text.TextWrapping = TextWrapping.Wrap;
        text.LineHeight = 21;
        return Box(text, Soft, 10, 12).M(0, 4, 0, 5);
    }
    void Dismiss()
    {
        dialog = false;
        Overlay.Children.Clear();
        Overlay.Visibility = Visibility.Collapsed;
        Keyboard.ClearFocus();
    }
    void ShowPanel(string title, UIElement content, int width = 480)
    {
        Overlay.Children.Clear();
        Overlay.Visibility = Visibility.Visible;
        dialog = true;
        var bar = new Grid();
        bar.Add(Txt(title, 20, Ink, true));
        bar.Add(IBtn("\uE8BB", "关闭", Dismiss).Align(HorizontalAlignment.Right));
        var viewport = Scroll(content);
        viewport.MaxHeight = Math.Max(180, ActualHeight - 136);
        var wrap = Box(Col(bar.M(0, 0, 0, 14), viewport), "White", 20, 24).Align(HorizontalAlignment.Center);
        wrap.Width = width;
        Overlay.Add(wrap);
        Appear(wrap, lib.Motion, 24);
    }
    static Grid SelectRow(string title, string hint, UIElement control)
    {
        var cell = GridOf([-1, 0]);
        var line = Txt(hint, 12, Sub).M(0, 5);
        line.TextWrapping = TextWrapping.Wrap;
        var label = Col(Txt(title, 14, Ink, true), line);
        cell.Add(label.Align(HorizontalAlignment.Stretch).M(0, 0, 10));
        cell.Add(control, 1);
        return cell.M(0, 7, 0, 7);
    }
    static Border Section(string name, params UIElement[] children)
    {
        var box = Col(Txt(name, 16, Ink, true).M(0, 0, 0, 9));
        foreach (var c in children)
            box.Add(c);
        var border = Box(box, "White", 16, 0, true);
        border.Padding = new(22, 16, 22, 12);
        return border.M(0, 0, 0, 12);
    }
    static StackPanel Volume(double initial, Action<double> change, int width = 220) =>
        Volume(initial, change, width, out _);
    static StackPanel Volume(double initial, Action<double> change, int width, out Slider slider)
    {
        var s = slider = new Slider { Maximum = 1.5, Value = initial, Width = width };
        var v = Txt($"{initial:P0}", 13, Accent, true);
        v.Width = 60;
        v.TextAlignment = TextAlignment.Right;
        s.ValueChanged += (_, _) => { change(s.Value); v.Text = $"{s.Value:P0}"; };
        return Row(s, v);
    }
    Button LiveSwitch(Func<bool> read, Action<bool> change)
    {
        var control = Switch(read(), change, out var sync);
        syncLive += () => sync(read());
        return control;
    }
    Button Switch(bool state, Action<bool> change) => Switch(state, change, out _);
    Button Switch(bool state, Action<bool> change, out Action<bool> sync)
    {
        var t = new TranslateTransform(state ? 18 : 0, 0);
        var knob = Box(new Grid(), "Paper", 10).Size(18, 18).Align().M(3);
        knob.RenderTransform = t;
        var bg = Box(knob, state ? Accent : "#BCC3D9", 13).Size(42, 24);
        void Set(bool value)
        {
            if (state == value)
                return;
            state = value;
            bg.Background = B(state ? Accent : "#BCC3D9");
            Animate(t, TranslateTransform.XProperty, t.X, state ? 18 : 0, lib.Motion ? 180 : 1);
        }
        sync = Set;
        var b = Btn(bg, () => { Set(!state); change(state); Save(); });
        b.Padding = new(0);
        return b;
    }
    UIElement Page(string name, params UIElement[] all)
    {
        var p = GridOf(null, [65, -1]);
        p.Add(Header(name));
        p.Add(Scroll(Col(all)), 0, 1);
        return p;
    }
    Grid ShareBanner()
    {
        var hero = GridOf([-1, 0]);
        ribbon = hero.Add(new Ribbon());
        Grid.SetColumnSpan(ribbon, 2);
        var detail = hero.Add(new Border().Align(HorizontalAlignment.Stretch).M(26));
        void SyncBanner()
        {
            bool live = audio.Selected != 0;
            var tag = Row(Box(new Grid(), live ? "#7AF5D7" : "#BDBEFF", 5).Size(7, 7).M(0, 0, 8), Txt(live ? "正在共享   ·   PID " + audio.Selected : "仅采集所选应用及其子进程", 12, "#F0EFFF", true));
            var heading = Txt(live ? targetName : "和队友分享应用声音", 23, "White", true).M(0, 6, 0, 12);
            heading.MaxWidth = 430;
            heading.HorizontalAlignment = HorizontalAlignment.Left;
            var choice = Btn(Row(Icon("\uE8B5", 15, Accent).M(0, 0, 8), Txt(live ? "更换应用" : "选择应用", 13, Accent, true)), ChooseApp, "White");
            choice.Background = Brushes.White;
            ((TextBlock)((StackPanel)choice.Content).Children[0]).Foreground = B(Theme.Current.Button);
            ((TextBlock)((StackPanel)choice.Content).Children[1]).Foreground = B(Theme.Current.Button);
            choice.Padding = new(14, 7, 14, 7);
            choice.Height = 35;
            var actions = Row(choice);
            if (live)
            {
                var stop = Btn(Row(Icon("\uE71A", 14, "White").M(0, 0, 8), Txt("停止共享", 13, "White", true)), StopShare, "#33FFFFFF");
                stop.Padding = new(14, 7, 14, 7);
                stop.Height = 35;
                actions.Add(stop.M(10));
            }
            detail.Child = Col(tag, heading, actions);
        }
        SyncBanner();
        syncShare += SyncBanner;
        hero.Height = 160;
        hero.Add(BannerControls().Align(HorizontalAlignment.Right).M(10, 0, 22), 1);
        return hero.M(0, 0, 0, 12);
    }
    UIElement Mixer()
    {
        return Page("应用混音", ShareBanner(),
         Section("混音台",
          SelectRow("音效发送", "队友听到的音效音量", Volume(lib.Send, v => { lib.Send = (float)v; Save(); })),
          SelectRow("耳机监听", "你自己听到的音效音量", Volume(lib.Monitor, v => { lib.Monitor = (float)v; Save(); }))),
         Section("麦克风", SelectRow(micName, "在游戏或语音应用中选择同一输入设备", Pill("设备设置", () => Go(Screen.Settings))),
          BlockRows()));
    }
    record AppItem(int Id, string Name, string Title, bool Sound, float Peak = 0);
    static List<AppItem> EnumerateApps()
    {
        var ids = new Dictionary<int, float>();
        var list = new List<AppItem>();
        using var e = new MMDeviceEnumerator();
        foreach (var d in e.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
            using (d)
                try
                {
                    var sessions = d.AudioSessionManager.Sessions;
                    for (int i = 0; i < sessions.Count; i++)
                    {
                        using var s = sessions[i];
                        if (s.State == AudioSessionState.AudioSessionStateActive)
                        {
                            int pid = (int)s.GetProcessID;
                            ids[pid] = Math.Max(ids.GetValueOrDefault(pid), s.AudioMeterInformation.MasterPeakValue);
                        }
                    }
                }
                catch (COMException) { }
        foreach (var p in Process.GetProcesses())
            using (p)
                try
                {
                    if (p.Id < 5 || p.Id == Environment.ProcessId || p.SessionId == 0)
                        continue;
                    list.Add(new(p.Id, p.ProcessName, p.MainWindowTitle, ids.ContainsKey(p.Id), ids.GetValueOrDefault(p.Id)));
                }
                catch { }
        return list.OrderByDescending(x => x.Sound).ThenByDescending(x => x.Title != "").ThenBy(x => x.Name).ToList();
    }
    async void ChooseApp()
    {
        if (micName == "未绑定麦克风")
        {
            Go(Screen.Settings);
            Info("请先绑定发送设备");
            return;
        }
        var input = new TextBox { Height = 39, ToolTip = "搜索进程名、标题或 PID" };
        var list = new StackPanel();
        var hint = Txt("正在读取本机会话…", 12, Sub);
        var sc = Scroll(list).Size(double.NaN, 310);
        var box = Col(Txt("搜索应用名称、窗口标题或 PID", 13, Sub).M(0, 0, 0, 8), input, hint.M(0, 12, 0, 8), sc, Txt("只共享所选进程及其子进程。请避开正在通话的应用，以免回声。", 12, Sub).M(0, 12));
        ShowPanel("选择要共享的应用", box, 550);
        input.Focus();
        List<AppItem> items;
        try
        {
            items = await Task.Run(EnumerateApps);
        }
        catch (Exception ex) { hint.Text = ex.Message; return; }
        if (!dialog)
            return;
        items = items.OrderByDescending(x => lib.Favorites.Contains(x.Name)).ThenByDescending(x => x.Name == lib.LastApp).ThenByDescending(x => x.Peak).ThenByDescending(x => x.Sound).ToList();
        int limit = 35;
        var expanded = new HashSet<string>();
        void ShowList()
        {
            list.Children.Clear();
            var q = input.Text.Trim();
            var selected = items.Where(x => (x.Name + " " + x.Title + " " + x.Id + (x.Name.StartsWith("cloudmusic", StringComparison.OrdinalIgnoreCase) ? " 网易云音乐" : "")).Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
            hint.Text = $"{selected.Count} 个进程   ·   收藏、上次共享、当前电平优先   ·   点击数量展开";
            var counts = selected.GroupBy(x => x.Name).ToDictionary(g => g.Key, g => g.Count());
            selected = selected.Where(x => expanded.Contains(x.Name) || selected.Find(y => y.Name == x.Name) == x).ToList();
            foreach (var it in selected.Take(limit))
            {
                var line = GridOf([42, -1, 86]);
                var row = GridOf([-1, 52, 38]);
                if (counts[it.Name] > 1)
                    row.Add(Btn(Txt(expanded.Contains(it.Name) ? "−" : "×" + counts[it.Name], 12, Accent), () =>
                    {
                        if (!expanded.Add(it.Name))
                            expanded.Remove(it.Name);
                        ShowList();
                    }), 1);
                row.Add(IBtn(lib.Favorites.Contains(it.Name) ? "\uE735" : "\uE734", "收藏应用", () =>
                {
                    if (!lib.Favorites.Remove(it.Name))
                        lib.Favorites.Add(it.Name);
                    Save();
                    ShowList();
                }), 2);
                ImageSource? art = null;
                try
                {
                    using var proc = Process.GetProcessById(it.Id);
                    if (proc.MainModule?.FileName is string path && !path.StartsWith(@"\\"))
                    {
                        using var ico = System.Drawing.Icon.ExtractAssociatedIcon(path);
                        if (ico != null)
                            art = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(ico.Handle, Int32Rect.Empty, BitmapSizeOptions.FromWidthAndHeight(24, 24));
                    }
                }
                catch { }
                if (art != null)
                    line.Add(new Image { Source = art, Width = 24, Height = 24 });
                else
                    line.Add(Box(Icon(it.Sound ? "\uE995" : "\uECAA", 16, it.Sound ? Accent : Sub), it.Sound ? Soft : "#F4F6FA", 10).Size(32, 32).Align());
                line.Add(Col(Txt(it.Name + (lib.LastApp == it.Name ? "  ·  上次共享" : ""), 14, Ink, true), Txt(it.Title == "" ? "后台进程" : it.Title, 12, Sub)).Align(HorizontalAlignment.Stretch), 1);
                line.Add(Txt("PID " + it.Id, 12, it.Sound ? Accent : Sub).Align(HorizontalAlignment.Right), 2);
                var btn = Btn(line, () =>
                {
                    try
                    {
                        using var current = Process.GetProcessById(it.Id);
                        if (current.ProcessName != it.Name)
                            throw new InvalidOperationException();
                    }
                    catch { Info("进程已退出，请刷新"); return; }
                    Dismiss();
                    targetName = lib.LastApp = it.Name;
                    lib.App = Math.Clamp(lib.AppLevels.GetValueOrDefault(it.Name, lib.App), 0, 1.5f);
                    Save();
                    audio.Share(it.Id);
                    RefreshMeter();
                    ShareChanged();
                    Info("已开始共享 · " + it.Name);
                });
                btn.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                row.Add(btn);
                list.Add(row);
            }
            if (selected.Count > limit)
                list.Add(Pill("显示更多", () => { limit += 45; ShowList(); }));
        }
        input.TextChanged += (_, _) => { limit = 35; sc.ScrollToTop(); ShowList(); };
        ShowList();
    }
    UIElement Settings()
    {
        var capture = Devices.All(DataFlow.Capture);
        var playback = Devices.All(DataFlow.Render);
        var id = Devices.Installed;
        var current = capture.FirstOrDefault(c => id != "" && c.Id.EndsWith(id, StringComparison.OrdinalIgnoreCase));
        var mic = new ComboBox { ItemsSource = capture, SelectedItem = current ?? capture.FirstOrDefault(), IsEnabled = id == "", Width = 285 };
        playback.Insert(0, new("", "跟随系统默认输出"));
        var output = new ComboBox { ItemsSource = playback, SelectedItem = playback.Find(d => d.Id == lib.Output) ?? playback[0], Width = 285 };
        output.SelectionChanged += (_, _) => { if (output.SelectedItem is Device d) { StopReturn(); lib.Output = d.Id; Save(); } };
        var action = Pill(id == "" ? "安装扩展" : "卸载扩展", () =>
        {
            if (id == "" && mic.SelectedItem == null)
                return;
            string dest = id == "" ? ((Device)mic.SelectedItem!).Id : id;
            var msg = Txt("该操作需要管理员权限，将短暂重启 Windows 音频服务。请先结束通话，保存正在录制的音频。", 14, Ink);
            msg.TextWrapping = TextWrapping.Wrap;
            ShowPanel("确认" + (id == "" ? "安装" : "卸载"), Col(msg, Row(Pill("取消", Dismiss), Pill("继续", async () =>
            {
                Dismiss();
                StopAll();
                EndRecord(true);
                try
                {
                    using var p = Devices.Setup(id == "" ? "Install" : "Remove", dest)!;
                    await p.WaitForExitAsync();
                    UpdateDevice();
                    Go(Screen.Settings);
                    Info(p.ExitCode == 0 ? "麦克风设置已更新" : "操作未完成，请查看 RippleMic 的 setup.log");
                }
                catch (Exception e) { Info(e.Message); }
            }, true).M(8)).Align(HorizontalAlignment.Right).M(0, 20)));
        });
        TextBox SystemKey(bool isPanic)
        {
            var input = HotkeyBox(isPanic ? lib.Panic : lib.Ptt, !isPanic);
            input.Width = 162;
            bool restoring = false;
            input.TextChanged += (_, _) =>
            {
                if (restoring)
                    return;
                string old = isPanic ? lib.Panic : lib.Ptt, key = input.Text;
                void Undo()
                {
                    restoring = true;
                    input.Text = old;
                    restoring = false;
                }
                if (Conflicts(key, panic: isPanic, ptt: !isPanic))
                {
                    Undo();
                    Info("该热键已被使用");
                    return;
                }
                if (isPanic)
                    lib.Panic = key;
                else
                    lib.Ptt = key;
                RegisterKeys();
                if (isPanic && key != "" && !bindings.ContainsKey(1))
                {
                    lib.Panic = old;
                    Undo();
                    RegisterKeys();
                    Info("停止键被占用，保留原设置");
                    return;
                }
                Save();
            };
            return input;
        }
        var panic = SystemKey(true);
        var ptt = SystemKey(false);
        return Page("偏好设置", AppearancePanel(), Section("声音设备", SelectRow("配置向导", "检查麦克风、扩展和耳机", Pill("立即自检", CheckPanel)), SelectRow("发送麦克风", "音效和应用声音将混入此设备", mic),
         SelectRow("Ripple Mic", id == "" ? "安装后可向麦克风发送声音" : "已安装 · 保留设备原有端点效果", action),
         SelectRow("监听设备", "切换时保持应用共享，设备不可用时回退到系统默认输出", output)),
         Section("播放与快捷键", SelectRow("动作快捷键", "设置静音、变声和播放控制", Pill("管理", ActionPanel)), SelectRow("再次点击暂停或继续", "关闭后，重复点击同一条音效会从头播放。热键始终从头播放。", Switch(lib.ClickPause, v => lib.ClickPause = v)), SelectRow("发送音量均衡", "仅调节发给队友的音效响度，耳机保留原始动态", Switch(lib.Normalize, v => lib.Normalize = v)),
          SelectRow("全部停止", "全局快捷键，按退格键清除", panic),
          SelectRow("自动按住游戏发言键", "例如游戏按 T 说话，就在这里按 T。按退格清除。", ptt),
          PttNote()),
         Section("数据与诊断", SelectRow("完整备份", "包含音频、封面、热键、规则、音色和设置；可在另一台电脑恢复", Row(Pill("导出", ExportBackup), Pill("恢复", ImportBackup).M(8))),
          SelectRow("脱敏诊断", "只保存状态与数量，不包含文件名、路径、设备 ID 或口令", Pill("导出摘要", ExportDiagnostic))),
         Section("桌面体验", SelectRow("界面动效", "页面转场、波形与悬停动画", Switch(lib.Motion, v => lib.Motion = v)),
          SelectRow("关闭后留在托盘", "右键托盘图标可完全退出", Switch(lib.Tray, v => lib.Tray = v)),
          SelectRow("本地数据", "Ripple 1.6   ·   作者 HeartLessWhiteWolf\n导入副本保存在 Sounds 文件夹", Pill("打开目录", () => { Directory.CreateDirectory(Library.Root); Process.Start(new ProcessStartInfo("explorer.exe", Library.Root) { UseShellExecute = true }); }))));
    }
    [DllImport("user32", SetLastError = true)] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint key);
    [DllImport("user32")] static extern bool UnregisterHotKey(IntPtr h, int id);
    IntPtr Messages(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if (msg == Program.RestoreId && msg != 0 && !testing)
        {
            Restore();
            handled = true;
        }
        if (msg == 0x312 && bindings.TryGetValue(w.ToInt32(), out var fn))
        {
            handled = true;
            if (!dialog || w.ToInt32() == 1)
                fn();
        }
        return IntPtr.Zero;
    }
    void UnregisterKeys(bool keepPanic = false)
    {
        foreach (var key in bindings.Keys.ToArray())
        {
            if (keepPanic && key == 1)
                continue;
            UnregisterHotKey(hwnd, key);
            bindings.Remove(key);
        }
    }
    static byte VKey(string text) => Enum.TryParse<Key>(text, out var k) && Enum.IsDefined(k) ? (byte)KeyInterop.VirtualKeyFromKey(k) : (byte)0;
    void RegisterKeys()
    {
        if (hwnd == IntPtr.Zero)
            return;
        UnregisterKeys();
        void Bind(int id, string hotkey, Action fn)
        {
            if (string.IsNullOrWhiteSpace(hotkey))
                return;
            var a = hotkey.Split('+');
            var code = VKey(a[^1]);
            var m = 0x4000u | (a.Contains("Ctrl") ? 2u : 0) | (a.Contains("Alt") ? 1u : 0) | (a.Contains("Shift") ? 4u : 0);
            if (code != 0 && RegisterHotKey(hwnd, id, m, code))
                bindings[id] = fn;
            else
                Info("快捷键被占用或无效 · " + hotkey);
        }
        Bind(1, lib.Panic, StopAll);
        int actionId = 2;
        if (!suspended)
        foreach (var pair in Commands())
        {
            if (lib.Actions.TryGetValue(pair.Key, out var k) && k != null)
                Bind(actionId++, k.Key, () => ActionPress(pair.Key, k, pair.Value));
        }
        if (lib.ClipHotkeys)
        {
            int n = 100;
            foreach (var c in lib.Clips)
                Bind(n++, c.Hotkey, () => Play(c));
        }
        audio.PttKey = VKey(lib.Ptt);
        syncHotkeys?.Invoke();
    }
    TextBox HotkeyBox(string value, bool single = false)
    {
        var box = new TextBox { Text = value, IsReadOnly = true, ToolTip = "聚焦后按键录入，退格清除" };
        box.GotKeyboardFocus += (_, _) => UnregisterKeys(true);
        box.LostKeyboardFocus += (_, _) => RegisterKeys();
        box.PreviewKeyDown += (_, e) =>
        {
            e.Handled = true;
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key == Key.Back || key == Key.Delete)
            {
                box.Text = "";
                return;
            }
            if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin or Key.Escape)
                return;
            var m = Keyboard.Modifiers;
            box.Text = (single ? "" : (m.HasFlag(ModifierKeys.Control) ? "Ctrl+" : "") + (m.HasFlag(ModifierKeys.Alt) ? "Alt+" : "") + (m.HasFlag(ModifierKeys.Shift) ? "Shift+" : "")) + key;
        };
        return box;
    }
    void Properties(Clip c)
    {
        var name = new TextBox { Text = c.Name };
        var group = new TextBox { Text = c.Group };
        var hot = HotkeyBox(c.Hotkey);
        double gain = c.Gain;
        string? chosenSymbol = c.Symbol, chosenTint = c.Tint, pendingSource = null;
        bool coverDirty = false;
        var preview = new Border { Width = 58, Height = 58, CornerRadius = new(14) };
        var symbolRow = new StackPanel { Orientation = Orientation.Horizontal };
        var colorRow = new StackPanel { Orientation = Orientation.Horizontal };
        var coverHint = Txt("", 12, Sub);
        Button? removeBtn = null;
        var chooseBtn = Btn(Row(Icon("\uE722", 14, Accent).M(0, 0, 7), Txt("选择图片", 13, Accent, true)), () =>
        {
            var dlg = new OpenFileDialog { Filter = "图片|*.png;*.jpg;*.jpeg;*.bmp;*.gif|全部文件|*.*" };
            if (dlg.ShowDialog(this) != true)
                return;
            if (LoadPicture(dlg.FileName, 96) == null)
            {
                Info("无法读取这张图片，请选择 PNG、JPG、BMP 或 GIF 文件");
                return;
            }
            pendingSource = dlg.FileName;
            coverDirty = true;
            Refresh();
        }, Soft, "选择一张本地图片作为封面");
        chooseBtn.Padding = new(12, 6, 12, 6);
        chooseBtn.Height = 34;
        removeBtn = Btn(Row(Icon("\uE74D", 13, Sub).M(0, 0, 7), Txt("移除封面", 13, Sub, true)), () => { pendingSource = null; coverDirty = true; Refresh(); }, "Transparent", "移除封面，改用图标");
        removeBtn.Padding = new(10, 6, 10, 6);
        removeBtn.Height = 34;
        void Refresh()
        {
            symbolRow.Children.Clear();
            colorRow.Children.Clear();
            var img = coverDirty ? (pendingSource == null ? null : LoadPicture(pendingSource, 96)) : (CoverImage(c.Cover) as BitmapImage);
            string symbolKey = Symbols.Any(s => s.Key == chosenSymbol) ? chosenSymbol! : "music";
            if (img != null)
            {
                preview.Background = new ImageBrush(img) { Stretch = Stretch.UniformToFill };
                preview.Child = null;
            }
            else
            {
                string color = chosenTint ?? Accent;
                preview.Background = B(Theme.TintBackground(color));
                preview.Child = Icon(SymbolOfKey(symbolKey).Glyph, 25, color);
            }
            bool has = img != null;
            if (removeBtn != null)
            {
                removeBtn.IsEnabled = has;
                removeBtn.Opacity = has ? 1 : .4;
            }
            coverHint.Text = has ? "卡片显示封面；悬停或播放时，封面上显示播放 / 暂停按钮" : "没有封面时使用所选图标；波形颜色跟随封面主色或自定义色";
            foreach (var opt in Symbols)
            {
                bool sel = symbolKey == opt.Key;
                var b = Btn(Icon(opt.Glyph, 18, sel ? Accent : Sub), () => { chosenSymbol = opt.Key; Refresh(); }, sel ? Soft : "#F6F7FD", "图标：" + opt.Label);
                b.Width = 36;
                b.Height = 36;
                b.Padding = new(0);
                b.Margin = new(0, 0, 6, 0);
                symbolRow.Children.Add(b);
            }
            bool auto = chosenTint == null;
            var follow = Btn(Row(Icon("\uE8D6", 13, auto ? Accent : Sub).M(0, 0, 5), Txt("跟随封面", 12, auto ? Accent : Sub, true)), () => { chosenTint = null; Refresh(); }, auto ? Soft : "#F6F7FD", "颜色：跟随封面主色");
            follow.Padding = new(10, 5, 10, 5);
            follow.Height = 32;
            follow.Margin = new(0, 0, 6, 0);
            colorRow.Children.Add(follow);
            foreach (var col in UI.Colors)
            {
                bool sel = chosenTint == col;
                var dot = Box(sel ? Icon("\uE73E", 13, "Paper") : new Grid(), col, 12).Size(24, 24);
                var ring = Box(dot, "Transparent", 16, 2);
                ring.BorderBrush = sel ? B(Accent) : Brushes.Transparent;
                ring.BorderThickness = new Thickness(sel ? 1.5 : 0);
                var sw = Btn(ring, () => { chosenTint = col; Refresh(); }, "Transparent", "颜色：" + col);
                sw.Padding = new(0);
                sw.Margin = new(0, 0, 4, 0);
                colorRow.Children.Add(sw);
            }
        }
        UIElement Field(string label, FrameworkElement ctrl) => Col(Txt(label, 13, Sub), ctrl.M(0, 6, 0, 0));
        var top = GridOf([-2, 14, -1]);
        top.Add(Field("显示名称", name), 0);
        top.Add(Field("分组", group), 2);
        var mid = GridOf([-1, 14, -1]);
        mid.Add(Field("全局热键   ·   按退格键清除", hot), 0);
        mid.Add(Col(Txt("单条音量", 13, Sub), Volume(c.Gain, v => gain = v, 160).M(0, 4, 0, 0)), 2);
        var coverRow = Row(Box(preview, "Transparent", 14), Col(Row(chooseBtn, removeBtn.M(10)), coverHint.M(0, 8, 0, 0)).M(14, 0, 0, 0));
        var body = Col(top.M(0, 0, 0, 14), mid.M(0, 0, 0, 10),
         Txt("封面与外观", 13, Sub).M(0, 8, 0, 8), coverRow,
         Txt("图标", 12, Sub).M(0, 12, 0, 6), symbolRow,
         Txt("颜色", 12, Sub).M(0, 10, 0, 6), colorRow,
         Row(Pill("取消", Dismiss), Pill("保存", () =>
         {
             if (name.Text.Trim() == "" || group.Text.Trim() == "")
                 return;
             string? stored = null;
             if (coverDirty)
             {
                 if (pendingSource != null)
                 {
                     stored = StoreCover(pendingSource);
                     if (stored == null)
                     {
                         Info("无法读取这张图片");
                         return;
                     }
                 }
                 else
                     stored = "";
             }
             if (!TryChangeKey(c, hot.Text))
             {
                 if (stored != null)
                     ReleaseCover(stored);
                 return;
             }
             c.Name = name.Text.Trim();
             c.Group = group.Text.Trim();
             c.Gain = gain;
             c.Symbol = chosenSymbol == "music" ? null : chosenSymbol;
             c.Tint = string.IsNullOrWhiteSpace(chosenTint) ? null : chosenTint;
             if (coverDirty)
             {
                 string old = c.Cover ?? "";
                 c.Cover = stored ?? "";
                 if (old != c.Cover)
                     ReleaseCover(old);
             }
             Dismiss();
             RegisterKeys();
             Save();
             RefreshHotbar();
             if (groupFilter != null && !lib.Clips.Any(x => x.Group == groupFilter))
                 groupFilter = null;
             Go(Screen.Library);
         }, true).M(9)).Align(HorizontalAlignment.Right).M(0, 18, 0, 0));
        Refresh();
        ShowPanel("音效属性", body, 540);
    }
    void PickFiles()
    {
        var pick = new OpenFileDialog { Multiselect = true, Filter = "音频文件|*.mp3;*.wav;*.aac;*.m4a;*.flac;*.wma;*.mp4;*.ogg;*.opus;*.aiff|全部文件|*.*" };
        if (pick.ShowDialog(this) == true)
            Import(pick.FileNames);
    }
    void LibraryMenu() => Menu(("批量整理与播放", Organize), ("导入文件夹", () =>
    {
        var pick = new OpenFolderDialog();
        if (pick.ShowDialog(this) == true)
            Import([pick.FolderName]);
    }
    ), ("导出音效列表", () =>
    {
        var save = new SaveFileDialog { Filter = "Ripple 列表|*.json", FileName = "Ripple.json" };
        if (save.ShowDialog(this) == true)
            try
            {
                lib.Export(save.FileName);
            }
            catch (Exception e) { Info(e.Message); }
    }
    ), ("合并音效列表", async () =>
    {
        var pick = new OpenFileDialog { Filter = "Ripple 列表|*.json" };
        if (pick.ShowDialog(this) != true)
            return;
        try
        {
            await ImportAsync([], Library.Load(pick.FileName).Clips);
        }
        catch (Exception e) { Info(e.Message); }
    }
    ));
}

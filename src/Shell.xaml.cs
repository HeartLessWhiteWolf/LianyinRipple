using Forms = System.Windows.Forms;
namespace Ripple;

public partial class Shell : Window
{
    Library lib;
    readonly LibraryWriter storage = new(Library.Config);
    bool closing;
    readonly Engine audio;
    readonly Forms.NotifyIcon? tray;
    readonly DispatcherTimer pulse = new() { Interval = TimeSpan.FromMilliseconds(50) }, toastTimer = new() { Interval = TimeSpan.FromSeconds(3.2) };
    readonly DispatcherTimer searchTimer = new() { Interval = TimeSpan.FromMilliseconds(120) };
    readonly DispatcherTimer saveTimer = new() { Interval = TimeSpan.FromMilliseconds(300) };
    readonly bool testing;
    bool leaving, busyTick, compact, dialog;
    string? groupFilter;
    enum Screen
    {
        Library, Mixer, Studio, Settings, Dashboard, Trash, Voice, Speech
    }
    Screen page; string filter = "全部音效", query = "", targetName = "", micName = "未绑定麦克风";
    Clip? last, editing, observed; int observedPid, shownGeneration = -1; bool shownPause;
    readonly Dictionary<Clip, TextBlock> icons = new();
    readonly Dictionary<Clip, Button> stars = new();
    readonly Dictionary<Clip, Button> shortcuts = new();
    Border? empty;
    List<Clip>? recentQueue;
    TextBlock trackName = null!, trackSub = null!, timeLabel = null!, modeLabel = null!, playIcon = null!;
    Slider timeline = null!;
    Button loopBtn = null!;
    TextBox? search;
    ScrollViewer? libraryScroll;
    Panel? board; TextBlock? countLabel, pageLabel;
    int pageIndex; const int ChunkSize = 32; StackPanel? paging;
    Ribbon? ribbon;
    Border? activeCard;
    readonly Dictionary<Clip, Border> tiles = new();
    readonly Dictionary<Clip, Wave> waves = new();
    readonly Dictionary<int, Action> bindings = new();
    IntPtr hwnd;
    HwndSource? source;
    public Shell(Library data, bool test = false)
    {
        lib = data;
        audio = new(lib);
        testing = test;
        compact = lib.ListMode;
        Theme.Set(lib);
        InitializeComponent();
        ApplyResources();
        last = lib.Clips.FirstOrDefault();
        UpdateDevice();
        SystemButtons.Add(IBtn("\uE923", "浮动快捷栏", Hotbar, Sub, 15));
        SystemButtons.Add(IBtn("\uE718", "窗口置顶", () => { Topmost = !Topmost; Info(Topmost ? "已置顶" : "已取消置顶"); }, Sub, 14));
        SystemButtons.Add(IBtn("\uE921", "最小化", () => WindowState = WindowState.Minimized, Sub, 13));
        SystemButtons.Add(IBtn("\uE922", "最大化 / 还原", () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized, Sub, 13));
        SystemButtons.Add(IBtn("\uE8BB", "关闭", Close, Sub, 13));
        StateChanged += (_, _) => { Root.Margin = WindowState == WindowState.Maximized ? new(7) : new(0); };
        StatusLine.MouseLeftButtonUp += (_, _) => CheckPanel();
        BuildPlayer();
        Go(Screen.Dashboard);
        if (!test)
            Loaded += (_, _) => { if (lib.RecoveryMessage != null) Info(lib.RecoveryMessage); _ = BackfillCovers(); if (!lib.SetupSeen && Devices.Installed == "") { lib.SetupSeen = true; CheckPanel(); Save(); } };
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += SystemThemeChanged;
        Closed += (_, _) => Microsoft.Win32.SystemEvents.UserPreferenceChanged -= SystemThemeChanged;
        if (!test)
        {
            System.Drawing.Icon trayIcon;
            try
            {
                trayIcon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? System.Drawing.SystemIcons.Application;
            }
            catch { trayIcon = System.Drawing.SystemIcons.Application; }
            tray = new()
            {
                Icon = trayIcon,
                Visible = true,
                Text = "涟音 Ripple"
            };
            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add("打开涟音", null, (_, _) => Restore());
            menu.Items.Add("全部停止（含语音监听和变声）", null, (_, _) => StopAll());
            menu.Items.Add("退出", null, (_, _) => { leaving = true; Close(); });
            tray.ContextMenuStrip = menu;
            tray.DoubleClick += (_, _) => Restore();
        }
        SourceInitialized += (_, _) => { hwnd = new WindowInteropHelper(this).Handle; source = HwndSource.FromHwnd(hwnd); source?.AddHook(Messages); RegisterKeys(); };
        pulse.Tick += (_, _) => Tick();
        audio.TransportChanged = QueueFrame;
        IsVisibleChanged += (_, _) => TrackVisibility();
        StateChanged += (_, _) => TrackVisibility();
        Deactivated += (_, _) => EndCapture();
        toastTimer.Tick += (_, _) => { Toast.Visibility = Visibility.Collapsed; toastTimer.Stop(); };
        searchTimer.Tick += (_, _) => { searchTimer.Stop(); Fill(); };
        saveTimer.Tick += (_, _) => { saveTimer.Stop(); SaveNow(); };
        DragOver += (_, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
        Drop += (_, e) => { if (e.Data.GetData(DataFormats.FileDrop) is string[] files) Import(files); };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                if (capturing != null)
                    EndCapture();
                else if (dialog)
                    Dismiss();
                else
                {
                    StopAll();
                    importCancel?.Cancel();
                }
                e.Handled = true;
                return;
            }
            if (capturing != null)
            {
                CaptureKey(e);
                return;
            }
            if (dialog || Keyboard.FocusedElement is TextBox { IsReadOnly: true })
                return;
            if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
            {
                Go(Screen.Library);
                search?.Focus();
                e.Handled = true;
                return;
            }
            if (Keyboard.FocusedElement is TextBox)
                return;
            if (HandleEditKey(e.Key, Keyboard.Modifiers))
            {
                e.Handled = true;
                return;
            }
            if (e.Key == Key.Space)
            {
                if (page == Screen.Studio && toggleCut != null)
                    toggleCut();
                else
                    Toggle();
                e.Handled = true;
            }
        };
        Closing += (_, e) =>
        {
            StopCutPreview();
            if (importing)
            {
                e.Cancel = true;
                importCancel?.Cancel();
                Info("正在取消导入，稍后可退出");
                return;
            }
            if (recording != null)
                EndRecord(true);
            EndCapture();
            if (!testing && lib.Tray && !leaving)
            {
                e.Cancel = true;
                Hide();
                tray?.ShowBalloonTip(1600, "涟音正在后台运行", speech != null ? "语音触发仍在监听。右键托盘图标可全部停止。" : "双击托盘图标恢复，右键可完全退出。", Forms.ToolTipIcon.Info);
                return;
            }
            closing = true;
            audio.TransportChanged = null;
            pulse.Stop();
            saveTimer.Stop();
            StopAll();
            EndRecord(false);
            audio.Dispose();
            UnregisterKeys();
            tray?.Dispose();
            if (!testing)
                storage.Queue(lib, ex => Debug.WriteLine(ex)).GetAwaiter().GetResult();
        };
    }
    public void Restore()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }
    void UpdateDevice()
    {
        voiceInstalled = null;
        var id = Devices.Installed;
        var found = id == "" ? null : Devices.All(DataFlow.Capture).Find(d => d.Id.EndsWith(id, StringComparison.OrdinalIgnoreCase));
        micName = found == null ? "未绑定麦克风" : found.Name.Replace("麦克风 (", "").TrimEnd(')');
    }
    int framePending;
    void QueueFrame()
    {
        if (Interlocked.Exchange(ref framePending, 1) != 0 || Dispatcher.HasShutdownStarted)
            return;
        Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(() =>
        {
            Interlocked.Exchange(ref framePending, 0);
            if (IsLoaded)
                Tick();
        }));
    }
    void TrackVisibility()
    {
        audio.ForegroundUpdates = IsVisible && WindowState != WindowState.Minimized;
        if (IsLoaded)
            Tick();
    }
    void RefreshMeter()
    {
        pulse.Interval = TimeSpan.FromMilliseconds(250);
        pulse.Start();
    }
    void Save()
    {
        saveTimer.Stop();
        saveTimer.Start();
    }
    void SaveNow()
    {
        saveTimer.Stop();
        if (testing || closing)
            return;
        _ = storage.Queue(lib, e => Dispatcher.InvokeAsync(() => { if (!closing) Info("保存失败 · " + e.Message); }));
    }
    void Info(string s)
    {
        Notice.Text = s;
        Toast.Visibility = Visibility.Visible;
        toastTimer.Stop();
        toastTimer.Start();
        Appear(Toast, lib.Motion, 8);
    }
    // These callbacks belong to the mounted page only. Replace them on navigation.
    Action? syncLive, syncTone, syncShare, syncRules, syncNav, syncLibrary, syncTrash, syncHotkeys;
    void Navigate()
    {
        syncNav = null;
        Nav.Children.Clear();
        NavBottom.Children.Clear();
        void Entry(StackPanel group, string label, string code, Screen p)
        {
            bool on = p == page;
            var color = on ? Accent : "#606987";
            bool hasStatus = p is Screen.Mixer or Screen.Speech or Screen.Voice;
            var content = GridOf(hasStatus ? [0, -1, 24] : [0, -1]);
            content.Add(Icon(code, 17, color).M(0, 0, 13));
            content.Add(Txt(label, 14, color, on), 1);
            var btn = Btn(content, () => { if (page != p) Go(p); }, on ? Soft : "Transparent", label);
            if (hasStatus)
            {
                // Reserve the slot even when inactive so fractional DPI rounding cannot clip the dot.
                var dot = content.Add(new System.Windows.Shapes.Ellipse
                {
                    Width = 8, Height = 8, Fill = B("#0BB693"),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    IsHitTestVisible = false
                }, 2);
                syncNav += () =>
                {
                    bool live = p == Screen.Mixer ? audio.Selected != 0 :
                        p == Screen.Speech ? speech != null : audio.Voice != 0 || ear != null;
                    dot.Visibility = live ? Visibility.Visible : Visibility.Collapsed;
                    btn.ToolTip = live && p == Screen.Mixer ? "正在共享 · " + targetName : label;
                };
            }
            btn.Height = 40;
            btn.Padding = new(16, 0, 8, 0);
            btn.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            group.Add(btn.M(0, 0, 0, 4));
        }
        Nav.Add(Txt("工作台", 12, Sub).M(15, 0, 0, 10));
        Entry(Nav, "总控台", "\uE80F", Screen.Dashboard);
        Entry(Nav, "音效库", "\uE8F1", Screen.Library);
        Entry(Nav, "应用混音", "\uE9D9", Screen.Mixer);
        Entry(Nav, "实时变声", "\uE9E9", Screen.Voice);
        Entry(Nav, "语音触发", "\uE720", Screen.Speech);
        Entry(Nav, "录音与剪辑", "\uE7C8", Screen.Studio);
        Entry(NavBottom, "垃圾箱", "\uE74D", Screen.Trash);
        Entry(NavBottom, "偏好设置", "\uE713", Screen.Settings);
        var s = Col(Txt("发送设备", 11, Sub), Txt(micName.Replace(" Podcast Microphone", ""), 12, Ink, true).M(0, 4));
        s.Width = 100;
        var status = Btn(Row(Icon("\uE720", 17, micName == "未绑定麦克风" ? Sub : "#0BA78F").M(0, 0, 8), s), () => Go(Screen.Settings), "#F5F7FB", micName);
        NavBottom.Add(status.M(0, 9));
        syncNav?.Invoke();
    }
    void Go(Screen p)
    {
        StopCutPreview();
        resetCut = toggleCut = null;
        editHistory = null;
        if (page == p && p == Screen.Library && board != null && search != null && search.Text == query && shownFilter != null && syncLibrary != null)
        {
            searchTimer.Stop();
            recentQueue = null;
            syncLibrary();
            Fill();
            UpdatePlayer();
            return;
        }
        searchTimer.Stop();
        EndCapture();
        recentQueue = null;
        if (p != Screen.Trash)
            trashSelection.Clear();
        bool entering = page != p || Surface.Children.Count == 0;
        // Structural changes (e.g. theme, record or editing target) may still need a new view.
        double offset = !entering && p != Screen.Library && Surface.Children[0] is Grid prior
            ? prior.Children.OfType<ScrollViewer>().FirstOrDefault()?.VerticalOffset ?? 0 : 0;
        syncLive = syncTone = syncShare = syncRules = syncLibrary = syncTrash = syncHotkeys = null;
        page = p;
        Navigate();
        ribbon?.Motion(false);
        Surface.Children.Clear();
        ribbon = null;
        board = null;
        libraryScroll = null;
        search = null;
        meters.Clear();
        counter = null;
        tiles.Clear();
        waves.Clear();
        icons.Clear();
        shortcuts.Clear();
        stars.Clear();
        coverOverlays.Clear();
        empty = null;
        activeCard = null;
        hitLabel = null;
        dashboardOutput = null;
        UIElement v = p switch
        {
            Screen.Library => Home(entering),
            Screen.Mixer => Mixer(),
            Screen.Studio => Studio(),
            Screen.Speech => SpeechPage(),
            Screen.Voice => VoicePage(),
            Screen.Dashboard => Dashboard(),
            Screen.Trash => TrashView(),
            _ => Settings()
        };
        Surface.Add(v);
        if (entering)
            Appear((FrameworkElement)v, lib.Motion);
        else if (offset > 0 && v is Grid next)
            next.Children.OfType<ScrollViewer>().FirstOrDefault()?.ScrollToVerticalOffset(offset);
        UpdatePlayer();
        UpdateLevels();
    }
    Grid Header(string name, params UIElement[] right)
    {
        var h = new Grid();
        h.Add(Txt(name, 26, Ink, true).Align());
        h.Add(Row(right).Align(HorizontalAlignment.Right));
        return h;
    }
    void OpenLibrary()
    {
        filter = "全部音效";
        groupFilter = null;
        query = "";
        pageIndex = 0;
        Go(Screen.Library);
    }
    string? shownFilter, shownGroup;
    Grid Home(bool animateTiles)
    {
        shownFilter = filter;
        shownGroup = groupFilter;
        var g = GridOf(null, [56, 64, -1]);
        search = new TextBox { Text = query, Width = 225, Height = 38, Padding = new(34, 0, 10, 0), ToolTip = "搜索名称、分组或快捷键  Ctrl + F" };
        var find = new Grid();
        find.Add(search);
        find.Add(Icon("\uE721", 14).Align().M(12));
        var hint = Txt("搜索音效                      Ctrl F", 12, Sub).Align().M(35);
        hint.IsHitTestVisible = false;
        find.Add(hint);
        hint.Visibility = query == "" ? Visibility.Visible : Visibility.Hidden;
        search.TextChanged += (_, _) => { query = search.Text; recentQueue = null; pageIndex = 0; hint.Visibility = query == "" ? Visibility.Visible : Visibility.Hidden; searchTimer.Stop(); if (lib.Clips.Count <= ChunkSize || query == "") Fill(); else searchTimer.Start(); };
        search.KeyDown += (_, e) => { if (e.Key == Key.Enter && Filtered().FirstOrDefault() is Clip c) { Play(c); e.Handled = true; } };
        g.Add(Header("音效库", find.M(0, 0, 12), Pill("导入音效", PickFiles, true, "\uE710")));
        var toolbar = g.Add(new Border(), 0, 1);
        void UpdateToolbar()
        {
            var bar = GridOf([-1, 0]);
            countLabel = Txt("", 12, Sub).M(6);
            Button Tab(string name, string code)
            {
                bool selected = filter == name;
                var color = selected ? Accent : Sub;
                var tab = Btn(Row(Icon(code, 14, color).M(0, 0, 7), Txt(name, 13, color, true)), () => { filter = name; pageIndex = 0; Go(Screen.Library); }, selected ? Soft : "Transparent");
                tab.Padding = new(11, 6, 11, 6);
                tab.Height = 32;
                return tab;
            }
            var tabs = Box(Row(Tab("全部音效", "\uE8F1"), Tab("星标音效", "\uE734"), Tab("最近播放", "\uE823")), "White", 12, 3, true);
            var group = Txt(groupFilter ?? "全部分组", 13, groupFilter == null ? Sub : Accent, true);
            group.MaxWidth = 84;
            var category = Btn(Row(group, Icon("\uE70D", 11).M(7)), GroupMenu, "Transparent", groupFilter ?? "全部分组");
            category.Padding = new(8, 6, 8, 6);
            bar.Add(Row(tabs, category.M(8), countLabel).Align());
            pageLabel = Txt("", 12, Sub);
            paging = Row(IBtn("\uE76B", "上一页", () => { pageIndex--; Fill(); libraryScroll?.ScrollToTop(); }), pageLabel, IBtn("\uE76C", "下一页", () => { pageIndex++; Fill(); libraryScroll?.ScrollToTop(); }));
            bar.Add(Row(paging, IBtn("\uECAA", "网格视图", () => { compact = lib.ListMode = false; Save(); Go(Screen.Library); }, !compact ? Accent : Sub), IBtn("\uE8FD", "列表视图", () => { compact = lib.ListMode = true; Save(); Go(Screen.Library); }, compact ? Accent : Sub), IBtn("\uE712", "更多操作", LibraryMenu)).Align(HorizontalAlignment.Right), 1);
            toolbar.Child = bar;
        }
        UpdateToolbar();
        Panel NewBoard() => compact ? new StackPanel() : new UniformGrid { Columns = 4, VerticalAlignment = VerticalAlignment.Top };
        board = NewBoard();
        var sc = libraryScroll = Scroll(board);
        g.Add(sc.M(-6, 0, -6), 0, 2);
        empty = g.Add(Box(new Grid(), "White", 16, 0, true), 0, 2);
        syncLibrary = () =>
        {
            bool layoutChanged = (board is StackPanel) != compact;
            if (!layoutChanged && filter == shownFilter && groupFilter == shownGroup)
                return;
            shownFilter = filter;
            shownGroup = groupFilter;
            UpdateToolbar();
            if (layoutChanged)
                sc.Content = board = NewBoard();
            sc.ScrollToTop();
        };
        Fill(animateTiles);
        return g;
    }
    IEnumerable<Clip> Filtered()
    {
        string term = query.Trim();
        bool Matches(string value) => value.Contains(term, StringComparison.OrdinalIgnoreCase);
        var all = lib.Clips.Where(c => (groupFilter == null || c.Group == groupFilter) &&
         (term.Length == 0 || Matches(c.Name) || Matches(c.Group) || Matches(c.Hotkey) || Matches(c.Notes ?? "")));
        return filter switch
        {
            "星标音效" => all.Where(c => c.Star),
            "最近播放" => all.Where(c => c.LastPlayed > 0).OrderByDescending(c => c.LastPlayed),
            _ => all
        };
    }
    void Fill(bool animateTiles = false)
    {
        if (board == null)
            return;
        EndCapture();
        board.Children.Clear();
        tiles.Clear();
        waves.Clear();
        icons.Clear();
        shortcuts.Clear();
        stars.Clear();
        coverOverlays.Clear();
        activeCard = null;
        var clips = Filtered().ToList();
        countLabel!.Text = clips.Count.ToString();
        if (empty != null)
        {
            empty.Visibility = clips.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (clips.Count == 0)
                empty.Child = EmptyLibraryContent();
        }
        if (clips.Count == 0)
        {
            paging!.Visibility = Visibility.Collapsed;
            return;
        }
        int pages = Math.Max(1, (clips.Count + ChunkSize - 1) / ChunkSize);
        pageIndex = Math.Clamp(pageIndex, 0, pages - 1);
        pageLabel!.Text = $"{pageIndex + 1} / {pages}";
        paging!.Visibility = pages > 1 ? Visibility.Visible : Visibility.Collapsed;
        Border Media(Clip c)
        {
            if (HasCover(c))
            {
                var glyph = icons[c] = Icon("\uE768", 13, "White");
                var overlay = new Grid { Background = B("#26000000") };
                overlay.Children.Add(Box(glyph, "#80111827", 13).Size(26, 26).Align());
                var host = new Grid();
                host.Children.Add(new Border { Width = 40, Height = 40, CornerRadius = new(10), Background = new ImageBrush(CoverImage(c.Cover)!) { Stretch = Stretch.UniformToFill } });
                host.Children.Add(overlay);
                coverOverlays[c] = overlay;
                return Box(host, "Transparent", 10).Size(40, 40).Align();
            }
            return Box(icons[c] = Icon(SymbolOf(c).Glyph, 18, ClipColor(c)), ClipBackdrop(c), 11).Size(40, 40).Align();
        }
        foreach (var c in clips.Skip(pageIndex * ChunkSize).Take(ChunkSize))
        {
            string color = ClipColor(c);
            var cell = compact ? GridOf([44, -1, 136, 110, 64, 36, 36]) : GridOf(null, [42, 33, 32]);
            var play = Media(c);
            var star = stars[c] = IBtn(c.Star ? "\uE735" : "\uE734", c.Star ? "取消星标" : "添加星标", () =>
            {
                c.Star = !c.Star;
                Save();
                if (filter == "星标音效")
                    Fill();
                else if (stars.TryGetValue(c, out var button))
                {
                    button.Content = Icon(c.Star ? "\uE735" : "\uE734", 15, c.Star ? "#F5A727" : "#A0A8BD");
                    button.ToolTip = c.Star ? "取消星标" : "添加星标";
                }
            }, c.Star ? "#F5A727" : "#A0A8BD", 15);
            var more = IBtn("\uE712", "音效选项", () => ClipMenu(c), Sub, 17);
            var title = Txt(c.Name, 15, Ink, true);
            title.ToolTip = c.File;
            var wave = new Wave { Color = color, Height = 23 };
            waves[c] = wave;
            wave.Load(c);
            var len = Txt(c.Duration < 10 ? $"{c.Duration:0.00} s" : Clock(c.Duration), 12, Sub);
            var key = shortcuts[c] = KeyChip(c);
            if (compact)
            {
                cell.Add(play);
                cell.Add(title, 1);
                cell.Add(wave.M(8, 0, 16), 2);
                cell.Add(key.Align(), 3);
                cell.Add(len, 4);
                cell.Add(star, 5);
                cell.Add(more, 6);
            }
            else
            {
                var top = GridOf([42, -1, 65]);
                top.Add(play);
                top.Add(key.Align(HorizontalAlignment.Right).M(0, 0, 4), 1);
                top.Add(Row(star, more).M(0, 0, -7), 2);
                cell.Add(top);
                var line = GridOf([-1, 0]);
                line.Add(title);
                if (c.Hotkey != "")
                {
                    var badge = Txt(c.Hotkey, 11, Sub);
                    badge.MaxWidth = 86;
                    line.Add(badge.M(5), 1);
                }
                cell.Add(line, 0, 1);
                var bot = GridOf([-1, 0]);
                bot.Add(wave.M(0, 0, 12));
                bot.Add(len, 1);
                cell.Add(bot, 0, 2);
            }
            var card = Box(cell, "White", 15, 0, true).M(6, 0, 6, 12);
            card.Padding = compact ? new(13, 8, 10, 8) : new(16, 13, 14, 12);
            card.Cursor = Cursors.Hand;
            tiles[c] = card;
            var move = new TranslateTransform();
            card.RenderTransform = move;
            card.MouseEnter += (_, _) => { UpdateIcon(c, true); card.BorderBrush = B("#BFBEFF"); if (lib.Motion) Animate(move, TranslateTransform.YProperty, move.Y, -2, 150); };
            card.MouseLeave += (_, _) => { UpdateIcon(c, false); card.BorderBrush = B(audio.Current == c ? Accent : Line); if (lib.Motion) Animate(move, TranslateTransform.YProperty, move.Y, 0, 200); };
            Point? drag = null;
            card.MouseLeftButtonDown += (_, e) => drag = e.GetPosition(card);
            card.MouseMove += (_, e) =>
            {
                if (e.LeftButton != MouseButtonState.Pressed)
                {
                    drag = null;
                    return;
                }
                if (drag is not Point start || (e.GetPosition(card) - start).Length < 8)
                    return;
                drag = null;
                DragDrop.DoDragDrop(card, new DataObject("Ripple.Clip", c), DragDropEffects.Move);
            };
            card.AllowDrop = true;
            card.DragOver += (_, e) => { if (e.Data.GetDataPresent("Ripple.Clip")) { e.Effects = DragDropEffects.Move; e.Handled = true; } };
            card.Drop += (_, e) =>
            {
                if (e.Data.GetData("Ripple.Clip") is not Clip source || source == c || !lib.Clips.Contains(source))
                    return;
                e.Handled = true;
                int index = lib.Clips.IndexOf(c);
                lib.Clips.Remove(source);
                lib.Clips.Insert(index, source);
                RegisterKeys();
                Save();
                RefreshHotbar();
                Fill();
            };
            card.MouseLeftButtonUp += (_, e) => { if (!e.Handled && capturing == null) { CardClick(c); e.Handled = true; } };
            card.MouseRightButtonUp += (_, e) => { ClipMenu(c); e.Handled = true; };
            board.Add(card);
            if (lib.Motion && animateTiles && tiles.Count <= 12)
            {
                card.BeginAnimation(OpacityProperty, new DoubleAnimation(.18, 1, TimeSpan.FromMilliseconds(170 + tiles.Count * 18)) { FillBehavior = FillBehavior.Stop });
                var drift = new TranslateTransform();
                cell.RenderTransform = drift;
                Animate(drift, TranslateTransform.YProperty, 7, 0, 200 + tiles.Count * 16);
            }
        }
        Mark();
    }
    void UpdateIcon(Clip c, bool hover)
    {
        if (!icons.TryGetValue(c, out var glyph))
            return;
        var current = audio.Current == c;
        var playing = current && !audio.Paused;
        glyph.ToolTip = playing ? (lib.ClickPause ? "暂停" : "从头播放") : (current ? "继续播放" : "播放");
        if (coverOverlays.TryGetValue(c, out var overlay))
        {
            glyph.Text = playing ? (lib.ClickPause ? "\uE769" : "\uE72C") : "\uE768";
            overlay.Opacity = current || hover ? 1 : 0;
        }
        else
            glyph.Text = playing ? (lib.ClickPause ? "\uE769" : "\uE72C") : (current || hover ? "\uE768" : SymbolOf(c).Glyph);
    }
    void CardClick(Clip c)
    {
        if (lib.ClickPause && audio.Current == c)
            Toggle();
        else
            Play(c);
    }
    void Mark()
    {
        if (activeCard != null)
        {
            activeCard.BorderBrush = B(Line);
            activeCard.Background = B("White");
            activeCard = null;
        }
        if (audio.Current is Clip c && tiles.TryGetValue(c, out activeCard))
        {
            activeCard.BorderBrush = B(Accent);
            activeCard.Background = B("#F8F8FF");
        }
        foreach (var pair in tiles)
            UpdateIcon(pair.Key, pair.Value.IsMouseOver);
    }
    void GroupMenu()
    {
        void Select(string? group)
        {
            groupFilter = group;
            pageIndex = 0;
            Go(Screen.Library);
        }
        var options = new List<(string, Action)> { ("全部分组", () => Select(null)) };
        foreach (var group in lib.Clips.Select(c => c.Group).Distinct().Order())
            options.Add((group, () => Select(group)));
        Menu(options.ToArray());
    }
    void ClipMenu(Clip c) => Menu((audio.Current == c ? (audio.Paused ? "继续播放" : "暂停") : "播放", () => { if (audio.Current == c) Toggle(); else Play(c); }), ("仅本地试听", () => LocalPlay(c)), (c.Pinned ? "取消固定" : "固定到快捷栏", () => { c.Pinned = !c.Pinned; Save(); RefreshHotbar(); }), ("设置热键", () => BeginCapture(c)), ("编辑音效", () => Properties(c)), ("剪辑与导出", () => { editing = c; Go(Screen.Studio); }), ("移到垃圾箱", () => MoveToTrash(c)));
    void BuildPlayer()
    {
        trackName = Txt("", 14, Ink, true);
        trackSub = Txt("", 12, Sub).M(0, 3);
        var left = GridOf([56, -1]);
        left.Add(Box(Icon("\uE9D9", 22, Accent), Soft, 14).Size(44, 44).Align());
        left.Add(Col(trackName, trackSub).Align(HorizontalAlignment.Stretch), 1);
        Player.Add(left);
        playIcon = Icon("\uE768", 19, "White");
        var toggle = Btn(playIcon, Toggle, "Primary", "播放 / 暂停  Space").Size(44, 44);
        toggle.Padding = new(0);
        Player.Add(Row(IBtn("\uE892", "上一条", () => Step(-1), Ink, 17), toggle.M(6, 0, 6), IBtn("\uE893", "下一条", () => Step(1), Ink, 17)), 1);
        timeline = new Slider { Maximum = 1, ToolTip = "播放进度" };
        timeline.ValueChanged += (_, _) => { if (!busyTick && audio.Current != null) { audio.Seek(timeline.Value); ShowTime(timeline.Value, audio.Current?.Duration ?? 0); } };
        timeLabel = Txt("00:00 / 00:00", 12, Sub);
        var seek = GridOf([-1, 0]);
        seek.Add(timeline.M(4, 0, 12));
        seek.Add(timeLabel, 1);
        Player.Add(seek, 2);
        loopBtn = IBtn("\uE8EE", "单曲循环", () => { lib.Repeat = !lib.Repeat; UpdatePlayer(); Save(); });
        Player.Add(loopBtn, 3);
        modeLabel = Txt("", 12, Ink, true);
        var route = Btn(Row(Icon("\uE8F1", 15, Accent).M(0, 0, 6), modeLabel, Icon("\uE70D", 11).M(7)),
            () => Menu((BothAudience, () => SetAudience(OutputRoute.Both)),
                       (SelfAudience, () => SetAudience(OutputRoute.Headphones)),
                       (TeamAudience, () => SetAudience(OutputRoute.Microphone))),
            "#F4F5FB", "选择谁能听到音效，不影响应用共享或麦克风人声");
        route.Padding = new Thickness(9, 8, 9, 8);
        Player.Add(route.Align(HorizontalAlignment.Center), 4);
        Player.Add(Btn(Row(Icon("\uE71A", 14, "#DB4863").M(0, 0, 7), Txt("全部停止", 13, "#D9435F", true)), StopAll, "#FFF0F3", "停止音效、应用共享、变声和语音监听").Align(HorizontalAlignment.Right), 5);
        UpdatePlayer();
    }
    const string BothAudience = "自己和队友", SelfAudience = "仅自己", TeamAudience = "仅队友";
    void SetAudience(OutputRoute route)
    {
        lib.Route = route;
        UpdatePlayer();
        Save();
    }
    void ShowTime(double pos, double total)
    {
        static string Stamp(double t, bool fine) => fine ? TimeSpan.FromSeconds(Math.Max(0, t)).ToString(@"mm\:ss\.ff") : Clock(t);
        timeLabel.Text = Stamp(pos, total < 10) + " / " + Stamp(total, total < 10);
    }
    void UpdatePlayer()
    {
        SyncPlayer(audio.Snapshot(), true);
        StatusUpdate();
    }
    void SyncPlayer(Engine.Transport state, bool force = false)
    {
        Clip? c = state.Item;
        if (c != null)
            last = c;
        bool changed = observed != c || shownGeneration != state.Generation || shownPause != state.Paused;
        if (force || changed)
        {
            if (observed != null && waves.TryGetValue(observed, out var prior))
            {
                prior.Progress = 0;
                prior.InvalidateVisual();
            }
            observed = c;
            shownPause = state.Paused;
            shownGeneration = state.Generation;
            trackName.Text = last?.Name ?? "尚未选择";
            trackSub.Text = c != null ? (state.Paused ? "已暂停" : "正在播放") : last == null ? "导入音效开始使用" : "待播放";
            modeLabel.Text = "音效 · " + (lib.Route switch
            {
                OutputRoute.Headphones => SelfAudience,
                OutputRoute.Microphone => TeamAudience,
                _ => BothAudience
            });
            loopBtn.Background = B(lib.Repeat ? Soft : "Transparent");
            loopBtn.Content = Icon("\uE8EE", 17, lib.Repeat ? Accent : Sub);
            playIcon.Text = c != null && !state.Paused ? "\uE769" : "\uE768";
            Mark();
        }
        double total = last?.Duration ?? 0, pos = c == null ? 0 : state.Time;
        if (!timeline.IsMouseCaptureWithin)
        {
            busyTick = true;
            timeline.Maximum = Math.Max(.01, total);
            timeline.Value = pos;
            timeline.IsEnabled = c != null;
            busyTick = false;
            if (force || changed || c != null)
                ShowTime(pos, total);
        }
        if (c != null && waves.TryGetValue(c, out var wave))
        {
            wave.Progress = pos / Math.Max(.01, total);
            wave.InvalidateVisual();
        }
    }
    void Play(Clip c)
    {
        recentQueue = null;
        if (!lib.Clips.Contains(c))
            return;
        if (!File.Exists(c.File))
        {
            Info("文件已移动或丢失");
            return;
        }
        last = c;
        upcoming.Clear();
        c.LastPlayed = DateTime.UtcNow.Ticks;
        Save();
        audio.Play(c);
        RefreshMeter();
        UpdatePlayer();
        if (board != null && filter == "最近播放")
        {
            if (pageIndex == 0 && tiles.TryGetValue(c, out var card))
            {
                if (board.Children.IndexOf(card) > 0)
                {
                    board.Children.Remove(card);
                    board.Children.Insert(0, card);
                }
            }
            else
            {
                pageIndex = 0;
                Fill();
            }
        }
    }
    void Step(int d)
    {
        // Playing moves an entry to the top of Recents. Keep a stable order for consecutive skips.
        var queue = recentQueue ?? Filtered().ToList();
        if (queue.Count == 0)
            return;
        int i = queue.IndexOf(last!);
        Play(queue[i < 0 ? (d > 0 ? 0 : queue.Count - 1) : (i + d + queue.Count) % queue.Count]);
        if (filter == "最近播放")
            recentQueue = queue;
    }
    void Toggle()
    {
        if (audio.Current != null)
        {
            audio.Pause();
            RefreshMeter();
            UpdatePlayer();
        }
        else if (last != null)
            Play(last);
        else
            PickFiles();
    }
    void ShareChanged()
    {
        observedPid = audio.Selected;
        syncShare?.Invoke();
        syncNav?.Invoke();
        StatusUpdate();
        UpdateLevels();
        if (page == Screen.Voice && voiceMasked != Masked)
            RefreshVoiceUi();
    }
    void StopShare()
    {
        audio.Share(0);
        ShareChanged();
        Info("已停止应用共享");
    }
    void StopAll()
    {
        StopCutPreview();
        bool voiceLive = speech != null || audio.Voice != 0 || ear != null;
        StopReturn();
        upcoming.Clear();
        held.Clear();
        bool hadRecording = recording != null;
        StopSpeech();
        audio.Stop();
        EndRecord(true, true);
        if ((voiceLive || page is Screen.Voice or Screen.Dashboard) && !closing)
            RefreshVoiceUi();
        UpdatePlayer();
        Mark();
        if (!closing && observedPid != 0)
        {
            ShareChanged();
        }
        if (!hadRecording)
            Info(audio.Muted ? "已停止所有任务 · 仍保持软件静音" : "已停止所有任务 · 麦克风恢复原声");
    }
    Window? mini;
    void RefreshHotbar()
    {
        if (mini != null)
        {
            mini.Close();
            Hotbar();
        }
    }
    [DllImport("user32", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr ReadStyle(IntPtr window, int index);
    [DllImport("user32", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr UpdateStyle(IntPtr window, int index, IntPtr value);
    bool clickThrough;
    void MiniPassthrough(bool value)
    {
        if (mini == null)
            return;
        var handle = new WindowInteropHelper(mini).Handle;
        long bits = ReadStyle(handle, -20).ToInt64();
        UpdateStyle(handle, -20, (IntPtr)(value ? bits | 32 : bits & ~32L));
        clickThrough = value;
        if (value)
            Info("已开启鼠标穿透 · 点击主窗口右上角快捷栏按钮恢复");
    }
    void Hotbar()
    {
        if (mini != null)
        {
            if (clickThrough)
                MiniPassthrough(false);
            mini.Activate();
            return;
        }
        var clips = lib.Clips.OrderByDescending(c => c.Pinned ? 2 : c.Star ? 1 : 0).ThenByDescending(c => c.Pinned ? 0 : c.LastPlayed).Take(12).ToArray();
        mini = new Window { Owner = this, AllowsTransparency = true, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, SizeToContent = SizeToContent.Height, Width = 376, ShowInTaskbar = false, Topmost = true, Background = B("#F6F7FC"), WindowStartupLocation = WindowStartupLocation.CenterOwner };
        foreach (var k in Resources.Keys)
            mini.Resources[k] = Resources[k];
        var title = GridOf([-1, 0, 0]);
        title.Add(Txt("Ripple   /   快捷栏", 14, Ink, true).M(9));
        title.Add(Pill("全部停止", StopAll), 1);
        title.Add(IBtn("\uE8BB", "收起", () => mini?.Close()), 2);
        title.MouseLeftButtonDown += (_, _) =>
        {
            if (lib.MiniLock || mini == null)
                return;
            mini.DragMove();
            var area = SystemParameters.WorkArea;
            if (Math.Abs(mini.Left - area.Left) < 20)
                mini.Left = area.Left;
            if (Math.Abs(mini.Left + mini.ActualWidth - area.Right) < 20)
                mini.Left = area.Right - mini.ActualWidth;
            if (Math.Abs(mini.Top - area.Top) < 20)
                mini.Top = area.Top;
            lib.MiniX = mini.Left;
            lib.MiniY = mini.Top;
            Save();
        };
        var pads = new UniformGrid { Columns = 3 };
        foreach (var c in clips)
        {
            string color = ClipColor(c);
            var text = Txt(c.Name, 13, color, true);
            text.MaxWidth = 88;
            UIElement art = HasCover(c) ? new Border { Width = 30, Height = 30, CornerRadius = new(8), Background = new ImageBrush(CoverImage(c.Cover)!) { Stretch = Stretch.UniformToFill }, Margin = new(0, 0, 0, 5), HorizontalAlignment = HorizontalAlignment.Center }
             : Icon(SymbolOf(c).Glyph, 18, color).M(0, 0, 0, 5);
            pads.Add(Btn(Col(art, text.Align(HorizontalAlignment.Center)), () => Play(c), ClipBackdrop(c), c.Name + " " + c.Hotkey).M(3, 3, 3, 3));
        }
        var tools = Row(Pill("变声", () => EnableVoice(audio.Voice == 0)),
            Pill("耳返", ToggleReturn).M(6),
            IBtn(lib.MiniLock ? "\uE72E" : "\uE785", "锁定位置", () => { lib.MiniLock = !lib.MiniLock; Save(); RefreshHotbar(); }),
            IBtn(lib.MiniSmall ? "\uE70D" : "\uE70E", "展开或折叠", () => { lib.MiniSmall = !lib.MiniSmall; Save(); RefreshHotbar(); }));
        tools.Add(IBtn("\uE7C9", "鼠标穿透 · 主窗口快捷栏按钮恢复", () => MiniPassthrough(true)));
        var body = Col(title.M(0, 0, 0, 6), tools);
        mini.Opacity = Math.Clamp(lib.MiniAlpha, .35, 1);
        if (!lib.MiniSmall)
        {
            body.Add(pads);
            body.Add(Row(Txt("音效发送", 12, Sub), Volume(lib.Send, v => { lib.Send = (float)v; Save(); }, 170).M(12)));
            body.Add(Adjust("透明度", 35, 100, (int)(mini.Opacity * 100), "%", v => { if (mini != null) mini.Opacity = lib.MiniAlpha = v * .01; Save(); }));
        }
        mini.Content = body.M(10, 10, 10, 10);
        if (lib.MiniX is double x && lib.MiniY is double y)
        {
            mini.WindowStartupLocation = WindowStartupLocation.Manual;
            mini.Left = Math.Clamp(x, SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 376);
            mini.Top = Math.Clamp(y, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 100);
        }
        mini.Closed += (_, _) => { clickThrough = false; mini = null; };
        mini.Show();
    }
    void Tick()
    {
        if (closing)
            return;
        if (audio.Error is string error)
        {
            audio.Error = null;
            Info(error);
        }
        if (audio.Current == null && upcoming.Count > 0)
        {
            while (upcoming.TryDequeue(out var item))
            {
                if (!lib.Clips.Contains(item) || !File.Exists(item.File))
                    continue;
                var rest = upcoming.ToArray();
                Play(item);
                foreach (var next in rest)
                    upcoming.Enqueue(next);
                break;
            }
        }
        StatusUpdate();
        bool active = ear != null || speech != null || audio.Active || audio.Current != null || audio.Selected > 0 || recording != null;
        double ms = active && IsVisible && WindowState != WindowState.Minimized ? 250 : 450;
        if (pulse.Interval.TotalMilliseconds != ms)
            pulse.Interval = TimeSpan.FromMilliseconds(ms);
        if (voiceBadge != (audio.Voice != 0) || page == Screen.Voice && voiceMasked != Masked)
            RefreshVoiceUi();
        if (observedPid != audio.Selected)
            ShareChanged();
        if (audio.ForegroundUpdates || !active)
        {
            SyncPlayer(audio.Snapshot());
            UpdateLevels();
        }
        ribbon?.Motion((audio.Active || speech != null) && lib.Motion && IsVisible && WindowState != WindowState.Minimized);
        if (!active || ear == null && speech == null && audio.Paused && !audio.Active && audio.Selected == 0 && recording == null)
        {
            pulse.Stop();
            return;
        }
        if (!IsVisible || WindowState == WindowState.Minimized)
            return;
        if (counter != null && recording != null)
            counter.Text = Clock((DateTime.Now - recordStart).TotalSeconds);

    }
}

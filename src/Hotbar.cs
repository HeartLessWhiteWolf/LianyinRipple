namespace Ripple;

public partial class Shell
{
    Action? syncBar;
    Slider? pageSend, barSend;

    void SetSend(double value)
    {
        if (lib.Send == (float)value) return;
        lib.Send = (float)value;
        if (pageSend != null) pageSend.Value = value;
        if (barSend != null) barSend.Value = value;
        Save();
    }

    void OpenHotbar(Clip? reveal)
    {
        if (mini != null)
        {
            if (clickThrough) MiniPassthrough(false);
            mini.Activate();
            return;
        }
        var window = mini = new Window
        {
            Title = "涟音 · 浮动快捷栏", Owner = this, Topmost = true, ShowInTaskbar = false,
            AllowsTransparency = true, Background = Brushes.Transparent, WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize, SizeToContent = SizeToContent.Height, Width = 396,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, FontFamily = FontFamily,
            UseLayoutRounding = true, Opacity = Math.Clamp(lib.MiniAlpha, .35, 1)
        };
        foreach (var k in Resources.Keys) window.Resources[k] = Resources[k];
        var clips = lib.Clips.OrderByDescending(c => c.Pinned ? 2 : c.Star ? 1 : 0)
            .ThenByDescending(c => c.Pinned ? 0 : c.LastPlayed)
            .Take(Math.Max(12, lib.Clips.Count(c => c.Pinned))).ToArray();

        var title = GridOf([30, -1, 32, 32, 32, 32]);
        title.Background = Brushes.Transparent;
        title.Add(new Image { Source = Icon, Width = 22, Height = 22 });
        title.Add(Txt("快捷栏", 15, Ink, true).M(6), 1);
        var details = Col();
        details.Visibility = Visibility.Collapsed;
        var content = Col();
        var settings = title.Add(IBtn("\uE713", "浮窗设置", () =>
        {
            details.Visibility = details.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        }, Sub, 15), 2);
        details.IsVisibleChanged += (_, _) => settings.Background = B(details.IsVisible ? Soft : "Transparent");
        var position = title.Add(new Button { Padding = new(0), Background = Brushes.Transparent }, 3);
        var collapse = title.Add(new Button { Padding = new(0), Background = Brushes.Transparent }, 4);
        position.Click += (_, _) => { lib.MiniLock = !lib.MiniLock; Layout(); Save(); };
        collapse.Click += (_, _) => { lib.MiniSmall = !lib.MiniSmall; Layout(); Save(); };
        title.Add(IBtn("\uE8BB", "关闭快捷栏", window.Close, Sub, 15), 5);
        foreach (var b in title.Children.OfType<Button>()) b.Width = b.Height = 30;
        void Layout()
        {
            position.Content = Icon(lib.MiniLock ? "\uE72E" : "\uE785", 15, lib.MiniLock ? Accent : Sub);
            position.ToolTip = lib.MiniLock ? "解锁位置" : "锁定位置";
            collapse.Content = Icon(lib.MiniSmall ? "\uE70D" : "\uE70E", 14);
            collapse.ToolTip = lib.MiniSmall ? "展开" : "折叠";
            content.Visibility = lib.MiniSmall ? Visibility.Collapsed : Visibility.Visible;
            if (lib.MiniSmall) details.Visibility = Visibility.Collapsed;
        }
        Layout();
        title.MouseLeftButtonDown += (_, _) =>
        {
            if (lib.MiniLock) return;
            window.DragMove();
            var area = SystemParameters.WorkArea;
            if (Math.Abs(window.Left - area.Left) < 20) window.Left = area.Left;
            if (Math.Abs(window.Left + window.ActualWidth - area.Right) < 20) window.Left = area.Right - window.ActualWidth;
            if (Math.Abs(window.Top - area.Top) < 20) window.Top = area.Top;
            lib.MiniX = window.Left;
            lib.MiniY = window.Top;
            Save();
        };

        var tools = GridOf([-1, 8, -1, 8, -1]);
        Button Tool(string glyph, string label, Action click, int column, bool stop = false)
        {
            string color = stop ? "#D9435F" : Ink;
            var b = Btn(Row(Icon(glyph, 14, color).M(0, 0, 7), Txt(label, 13, color, true)),
                click, stop ? "#FFF0F3" : "#F6F7FC");
            b.Height = 34;
            b.Padding = new(0);
            return tools.Add(b, column);
        }
        var voice = Tool("\uE720", "变声", () => EnableVoice(audio.Voice == 0), 0);
        var monitor = Tool("\uE7F6", "耳返", ToggleReturn, 2);
        Tool("\uE71A", "全部停止", StopAll, 4, true).ToolTip = "停止音效、应用共享、变声和语音监听";
        details.Add(Adjust("透明度", 35, 100, (int)(window.Opacity * 100), "%", v =>
        {
            window.Opacity = lib.MiniAlpha = v * .01;
            Save();
        }));
        details.Add(Pill("开启鼠标穿透 · 从主窗口右上角恢复", () =>
        {
            details.Visibility = Visibility.Collapsed;
            MiniPassthrough(true);
        }, false, "\uE7C9"));

        var list = Col();
        var rows = new Dictionary<Clip, Action<bool, bool>>();
        foreach (var clip in clips)
        {
            var row = GridOf([34, -1, 0, 0]);
            var art = Box(Icon(SymbolOf(clip).Glyph, 15, Accent), Soft, 8).Size(30, 30);
            if (CoverImage(clip.Cover) is ImageSource cover)
            {
                art.Background = new ImageBrush(cover) { Stretch = Stretch.UniformToFill };
                art.Child = null;
            }
            var slot = row.Add(new Grid());
            slot.Add(art);
            var play = slot.Add(Box(Icon("\uE768", 14, "White"), "Primary", 8).Size(30, 30));
            play.Visibility = Visibility.Hidden;
            var name = row.Add(Txt(clip.Name, 13, Ink, true).M(8, 0, 10), 1);
            if (clip.Pinned) row.Add(Icon("\uE718", 12, Accent).M(0, 0, 8), 2);
            else if (clip.Star) row.Add(Icon("\uE735", 12, Sub).M(0, 0, 8), 2);
            if (clip.Hotkey.Length > 0)
            {
                var badge = Box(Txt(clip.Hotkey, 11, lib.ClipHotkeys ? Accent : Sub, true), Soft, 6);
                badge.Padding = new(7, 3, 7, 3);
                badge.MaxWidth = 112;
                row.Add(badge.Align(), 3);
            }
            else row.Add(Txt(Clock(clip.Duration), 12, Sub), 3);
            var button = Btn(row, () => CardClick(clip), "Transparent", (clip.Name + "  " + clip.Hotkey).Trim());
            button.Tag = clip;
            button.Height = 42;
            button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            button.Padding = new(7, 0, 10, 0);
            list.Add(button);
            bool selected = false;
            void OverlayIcon() => play.Visibility = selected || button.IsMouseOver ? Visibility.Visible : Visibility.Hidden;
            button.MouseEnter += (_, _) => OverlayIcon();
            button.MouseLeave += (_, _) => OverlayIcon();
            rows[clip] = (active, paused) =>
            {
                selected = active;
                button.Background = B(active ? Soft : "Transparent");
                name.Foreground = B(active ? Accent : Ink);
                ((TextBlock)play.Child).Text = active && !paused && lib.ClickPause ? "\uE769" : "\uE768";
                OverlayIcon();
            };
            if (clip == reveal) button.Loaded += (_, _) => button.BringIntoView();
        }
        if (clips.Length == 0)
            list.Add(Txt("在音效库中右键固定常用音效", 13, Sub).Align(HorizontalAlignment.Center).M(0, 22, 0, 22));
        var scroll = Scroll(list);
        scroll.MaxHeight = 8 * 42;
        content.Add(Box(scroll, "#F6F7FC", 13, 4).M(0, 10, 0, 0));
        var send = GridOf([76, -1, 46]);
        send.Add(Txt("音效发送", 12, Ink, true));
        var slider = barSend = send.Add(new Slider { Maximum = 1.5, Value = lib.Send, Height = 28 }, 1);
        var level = send.Add(Txt($"{lib.Send:P0}", 12, Accent, true).Align(HorizontalAlignment.Right), 2);
        slider.ValueChanged += (_, _) => { level.Text = $"{slider.Value:P0}"; SetSend(slider.Value); };
        content.Add(send.M(6, 8, 6, 0));

        Clip? prior = null;
        bool? paused = null, voiced = null, listening = null;
        void Paint(Button b, bool on)
        {
            b.Background = B(on ? "Primary" : "#F6F7FC");
            foreach (TextBlock t in ((StackPanel)b.Content).Children) t.Foreground = B(on ? "Paper" : Ink);
        }
        syncBar = () =>
        {
            var state = audio.Snapshot();
            if (prior != state.Item || paused != state.Paused)
            {
                if (prior != null && rows.TryGetValue(prior, out var clear)) clear(false, false);
                prior = state.Item;
                paused = state.Paused;
                if (prior != null && rows.TryGetValue(prior, out var focus)) focus(true, state.Paused);
            }
            bool voiceOn = audio.Voice != 0, earOn = ear != null;
            if (voiced != voiceOn) Paint(voice, voiceOn);
            if (listening != earOn) Paint(monitor, earOn);
            voiced = voiceOn;
            listening = earOn;
        };
        syncBar();
        window.Content = Box(Col(title.M(0, 0, 0, 9), tools, details, content), "White", 19, 13, true);
        if (lib.MiniX is double x && lib.MiniY is double y)
        {
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = Math.Clamp(x, SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - window.Width);
            window.Top = Math.Clamp(y, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 100);
        }
        window.SizeChanged += (_, e) =>
        {
            if (!window.IsLoaded || !e.HeightChanged) return;
            var area = SystemParameters.WorkArea;
            if (area.Contains(window.Left + window.Width / 2, window.Top + 12) && window.Top + e.NewSize.Height > area.Bottom)
                window.Top = Math.Max(area.Top, area.Bottom - e.NewSize.Height);
        };
        window.Closed += (_, _) => { clickThrough = false; mini = null; barSend = null; syncBar = null; };
        window.Show();
    }
}

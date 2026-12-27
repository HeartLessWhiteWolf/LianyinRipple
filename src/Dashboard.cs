namespace Ripple;

public partial class Shell
{
    TextBlock? dashboardTitle, dashboardState, dashboardOutput;
    readonly List<(Func<float> read, LevelBar bar, TextBlock label)> meters = new();
    void UpdateLevels()
    {
        foreach (var (read, bar, label) in meters)
        {
            var v = read();
            if (bar.Peak == v)
                continue;
            bar.Peak = v;
            bar.InvalidateVisual();
            var text = v < .0001f ? "−∞ dB" : $"{20 * Math.Log10(v):0.0} dB";
            if (text != label.Text)
                label.Text = text;
        }
        if (dashboardOutput != null)
            dashboardOutput.Text = audio.Connected ? "发送通道已连接" : audio.Selected != 0 ? "正在连接发送通道" : "等待发送";
    }
    Grid Meter(Func<float> read, string color = "#0BAE9B", bool onHero = false, bool blocks = false)
    {
        var g = GridOf([-1, 73]);
        var level = g.Add(new LevelBar { Brush = B(color), OnHero = onHero, Blocks = blocks, Height = blocks ? 17 : 7, VerticalAlignment = VerticalAlignment.Center });
        var db = g.Add(Txt("−∞ dB", 12, onHero ? "White" : Sub, true).Align(HorizontalAlignment.Right), 1);
        meters.Add((read, level, db));
        return g;
    }
    Border BannerControls()
    {
        var label = Txt($"{lib.App:P0}", 14, "White", true);
        var slider = new Slider { Tag = "ApplicationSend", Maximum = 1.5, Value = lib.App, ToolTip = "只调整队友听到的应用声音", Foreground = Brushes.White, Background = B("#50FFFFFF") };
        var muteIcon = Icon(lib.App > 0 ? "\uE767" : "\uE74F", 16, "White");
        var mute = Btn(muteIcon, () => { if (slider.Value > 0) { restoreApp = slider.Value; slider.Value = 0; } else slider.Value = restoreApp; }, "#23FFFFFF", "静音 / 恢复应用声音").Size(30, 30);
        mute.Padding = new(0);
        slider.ValueChanged += (_, _) => { lib.App = (float)slider.Value; label.Text = $"{lib.App:P0}"; muteIcon.Text = lib.App > 0 ? "\uE767" : "\uE74F"; Save(); };
        var row = GridOf([38, -1, 54]);
        row.Add(mute);
        row.Add(slider, 1);
        row.Add(label.Align(HorizontalAlignment.Right), 2);
        var meter = Meter(() => audio.AppPeak, "#72FFD9", true);
        meter.ToolTip = "共享应用的发送电平（数字峰值）";
        var panel = Box(Col(Txt("应用发送音量", 12, "#F0EFFF", true), row.M(0, 4, 0, 3), meter), "#66212A61", 15, 0);
        panel.Width = 296;
        panel.Padding = new(16, 10, 16, 10);
        panel.BorderBrush = B("#40FFFFFF");
        panel.BorderThickness = new(1);
        return panel;
    }
    double restoreApp = .55;
    UIElement Dashboard()
    {
        bool live = audio.Selected != 0;
        var heading = GridOf([-1, 0]);
        heading.Add(Txt("总控台", 26, Ink, true));
        var route = Row(Icon("\uE720", 15, Accent).M(0, 0, 8), Txt(micName, 13, Ink, true));
        route.MaxWidth = 330;
        heading.Add(Btn(route, () => Go(Screen.Settings), Soft, "更改发送设备").Align(HorizontalAlignment.Right), 1);
        var appTitle = Txt(live ? targetName : "选择一个应用", 19, Ink, true);
        appTitle.ToolTip = appTitle.Text;
        var appBtn = Row(Pill(live ? "更换应用" : "选择应用", ChooseApp, true, "\uE8B5"));
        if (live)
            appBtn.Add(Pill("停止共享", StopShare).M(8));
        var app = Col(Row(Icon("\uECAA", 16, Accent).M(0, 0, 8), Txt("共享应用", 13, Sub, true)), appTitle.M(0, 9, 0, 4), Txt(live ? "正在共享   ·   PID " + audio.Selected : "只发送选中进程及子进程的声音", 12, Sub), appBtn.M(0, 15));
        dashboardTitle = Txt("", 19, Ink, true);
        dashboardState = Txt("", 12, Sub);
        var clip = Col(Row(Icon("\uE8F1", 16, Accent).M(0, 0, 8), Txt("当前音效", 13, Sub, true)), dashboardTitle.M(0, 9, 0, 4), dashboardState,
          Row(Pill("打开音效库", OpenLibrary, true, "\uE8F1"), Pill("录音与剪辑", () => Go(Screen.Studio)).M(8)).M(0, 15));
        var top = GridOf([-1, 14, -1]);
        top.Add(Box(app, "White", 16, 18, true));
        top.Add(Box(clip, "White", 16, 18, true), 2);
        Grid Channel(string glyph, string name, string color, Func<float> read, double vol, Action<float> update)
        {
            var row = GridOf([40, 98, -1, 24, 235]);
            row.Add(Icon(glyph, 18, color).Align());
            row.Add(Txt(name, 14, Ink, true), 1);
            row.Add(Meter(read, color, false, true), 2);
            row.Add(Volume(vol, v => { update((float)v); Save(); }, 175), 4);
            return row.M(0, 10, 0, 10);
        }
        var mix = Section("音量与电平",
         Channel("\uECAA", "应用发送", "#0BAE9B", () => audio.AppPeak, lib.App, v => lib.App = v),
         Channel("\uE8F1", "音效发送", Accent, () => audio.ClipPeak, lib.Send, v => lib.Send = v),
         Channel("\uE7F5", "耳机监听", "#447BDC", () => audio.MonitorPeak, lib.Monitor, v => lib.Monitor = v));
        dashboardOutput = Txt("", 12, Sub);
        var status = GridOf([138, -1]);
        status.Add(dashboardOutput);
        status.Add(Meter(() => audio.SendPeak, Accent, false, true), 1);
        var bottom = Section("合并发送  ·  不含麦克风原声", status.M(0, 5, 0, 7),
         SelectRow("发送时屏蔽人声", "打开后仅发送应用和音效，关闭后可以同时说话", Switch(lib.Block, v => lib.Block = v)));
        var pageGrid = GridOf(null, [65, -1]);
        pageGrid.Add(heading);
        pageGrid.Add(Scroll(Col(top.M(0, 0, 0, 12), mix, bottom)), 0, 1);
        return pageGrid;
    }
    UIElement EmptyLibraryContent()
    {
        bool emptyLib = lib.Clips.Count == 0;
        var symbol = Box(Icon(emptyLib ? "\uE8B7" : "\uE721", 26, Accent), Soft, 18).Size(58, 58).Align(HorizontalAlignment.Center);
        string txt = emptyLib ? "添加你的第一段声音" : query != "" ? "没有找到匹配的音效" : filter == "最近播放" ? "还没有播放记录" : filter == "星标音效" ? "还没有星标音效" : "这里还没有音效";
        var title = Txt(txt, 18, Ink, true).Align(HorizontalAlignment.Center).M(0, 13, 0, 6);
        var sub = Txt(emptyLib ? "拖入文件或文件夹，也可以直接录制声音" : filter == "星标音效" && query == "" ? "点击音效卡片上的星形图标即可收藏" : "试试其他关键词或查看全部音效", 13, Sub).Align(HorizontalAlignment.Center);
        var actions = emptyLib ? Row(Pill("选择文件夹", PickFolder, false, "\uE8B7"), Pill("开始录制", () => Go(Screen.Studio), true, "\uE720").M(10)) :
          Row(Pill("查看全部", OpenLibrary));
        return Col(symbol, title, sub, actions.M(0, 18)).Align(HorizontalAlignment.Center);
    }
    void PickFolder()
    {
        var pick = new Microsoft.Win32.OpenFolderDialog();
        if (pick.ShowDialog(this) == true)
            Import([pick.FolderName]);
    }
}
sealed class LevelBar : FrameworkElement
{
    public float Peak = -1; public bool Blocks, OnHero;
    public Brush Brush = Brushes.Teal;
    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < 1)
            return;
        double ratio = Peak > 0 ? Math.Clamp(1 + 20 * Math.Log10(Peak) / 54, 0, 1) : 0;
        Brush bg = B(OnHero ? "#42FFFFFF" : "#E8EAF4");
        if (!Blocks)
        {
            dc.DrawRoundedRectangle(bg, null, new(0, 0, w, h), 4, 4);
            if (ratio > 0)
                dc.DrawRoundedRectangle(Brush, null, new(0, 0, w * ratio, h), 4, 4);
            return;
        }
        int n = Math.Max(1, (int)(w / 7));
        double dx = w / n;
        for (int i = 0; i < n; i++)
        {
            double x = i / (double)n;
            dc.DrawRoundedRectangle(x >= ratio ? bg : x > .96 ? B("#E95B6B") : x > .88 ? B("#F6A446") : Brush, null, new(i * dx, 0, Math.Max(1, dx - 2), h), 1.8, 1.8);
        }
    }
}

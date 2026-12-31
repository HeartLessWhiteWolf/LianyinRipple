namespace Ripple;

public partial class Shell
{
    void ClipKeyPanel()
    {
        FrameworkElement Field(string label, FrameworkElement control) => Col(Txt(label, 13, Sub), control.M(0, 6, 0, 0));
        var actions = Pill("动作快捷键", ActionPanel);
        if (lib.Clips.Count == 0)
        {
            ShowPanel("音效热键", Col(Txt("先导入音效，再为它设置播放热键。", 13, Sub),
                Row(Pill("打开音效库", () => { Dismiss(); OpenLibrary(); }, true), actions.M(8)).M(0, 16)));
            return;
        }
        var picker = new ComboBox { ItemsSource = lib.Clips, DisplayMemberPath = "Name", SelectedIndex = lib.Clips.Count - 1 };
        var key = HotkeyBox(lib.Clips[^1].Hotkey);
        key.Height = 36;
        key.ToolTip = "点击后按下新组合键，退格清除";
        picker.SelectionChanged += (_, _) => key.Text = (picker.SelectedItem as Clip)?.Hotkey ?? "";
        void Apply()
        {
            if (picker.SelectedItem is not Clip clip || !lib.Clips.Contains(clip) || !TryChangeKey(clip, key.Text))
                return;
            Save();
            Dismiss();
            Info(key.Text == "" ? "已清除音效热键" : lib.ClipHotkeys ? "已保存音效热键" : "已保存，开启热键触发后生效");
        }
        var footer = GridOf([-1, 0]);
        footer.Add(actions.Align());
        footer.Add(Row(Pill("取消", Dismiss), Pill("保存", Apply, true).M(8)), 1);
        ShowPanel("音效热键", Col(Field("选择音效", picker),
            Field("点击下方输入框后按下热键，退格清除", key).M(0, 14), footer.M(0, 20)));
    }

    Clip? capturing;
    Button KeyChip(Clip c)
    {
        var button = Btn("", () => BeginCapture(c), "#F4F5FB", "单击设置全局热键");
        button.Padding = new(compact ? 9 : 4, 4, compact ? 9 : 4, 4);
        button.Height = 27;
        button.MaxWidth = compact ? 105 : 40;
        button.LostKeyboardFocus += (_, _) => { if (capturing == c) EndCapture(); };
        PaintKey(button, c, false);
        return button;
    }
    void PaintKey(Button b, Clip c, bool active)
    {
        string caption = active ? "按下新按键" : c.Hotkey == "" ? "设置热键" : c.Hotkey;
        b.Content = compact ? Txt(caption, 12, active ? Accent : Sub, true) : Icon(active ? "\uE73C" : "\uE765", 15, active || c.Hotkey != "" ? Accent : Sub);
        b.ToolTip = active ? "Esc 取消，退格清除" : caption + " · 点击修改";
        b.Background = B(active || c.Hotkey != "" ? Soft : "#F4F5FB");
    }
    void BeginCapture(Clip c)
    {
        if (capturing == c)
        {
            EndCapture();
            return;
        }
        EndCapture();
        if (!shortcuts.TryGetValue(c, out var b))
            return;
        b.Focus();
        capturing = c;
        UnregisterKeys(true);
        PaintKey(b, c, true);
        Info("按下新热键  ·  退格清除  ·  Esc 取消");
    }
    void EndCapture()
    {
        var c = capturing;
        if (c == null)
            return;
        capturing = null;
        if (shortcuts.TryGetValue(c, out var b))
            PaintKey(b, c, false);
        Toast.Visibility = Visibility.Collapsed;
        RegisterKeys();
    }
    void CaptureKey(KeyEventArgs e)
    {
        e.Handled = true;
        if (e.IsRepeat)
            return;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin or Key.ImeProcessed)
            return;
        var m = Keyboard.Modifiers;
        if (m.HasFlag(ModifierKeys.Windows))
        {
            Info("请使用 Ctrl、Alt 或 Shift 组合键");
            return;
        }
        string hotkey = key is Key.Back or Key.Delete ? "" : (m.HasFlag(ModifierKeys.Control) ? "Ctrl+" : "") + (m.HasFlag(ModifierKeys.Alt) ? "Alt+" : "") + (m.HasFlag(ModifierKeys.Shift) ? "Shift+" : "") + key;
        CommitCapture(hotkey);
    }
    bool Conflicts(string key, Clip? except = null, bool panic = false, bool ptt = false)
    {
        if (key == "")
            return false;
        return lib.Actions.Values.Any(v=>v?.Key==key) || (!panic && lib.Panic == key) || (!ptt && lib.Ptt == key) || lib.Clips.Any(c => c != except && c.Hotkey == key);
    }
    bool TryChangeKey(Clip c, string key)
    {
        if (Conflicts(key, c))
        {
            Info("该热键已分配，请换一个按键");
            return false;
        }
        if (key == c.Hotkey)
            return true;
        string old = c.Hotkey;
        c.Hotkey = key;
        RegisterKeys();
        if (lib.ClipHotkeys && hwnd != IntPtr.Zero && key != "" && !bindings.ContainsKey(100 + lib.Clips.IndexOf(c)))
        {
            c.Hotkey = old;
            RegisterKeys();
            Info("系统热键已被占用，保留原设置");
            return false;
        }
        return true;
    }
    void CommitCapture(string hotkey)
    {
        var c = capturing;
        if (c == null || !TryChangeKey(c, hotkey))
            return;
        EndCapture();
        Save();
        Fill();
        Info(hotkey == "" ? "热键已清除" : $"{c.Name}  ·  {hotkey}");
    }
    static string MenuGlyph(string text) => text switch
    {
        "播放" or "继续播放" => "\uE768",
        "暂停" => "\uE769",
        "编辑音效" => "\uE70F",
        "设置热键" => "\uE765",
        "剪辑与导出" => "\uE8C6",
        "移到垃圾箱" => "\uE74D",
        "导入文件夹" => "\uE8B7",
        "导出音效列表" => "\uE898",
        "合并音效列表" => "\uE710",
        SelfAudience => "\uE77B",
        TeamAudience => "\uE716",
        BothAudience => "\uE995",
        _ => "\uE8F1"
    };
    ContextMenu BuildMenu(params (string, Action)[] entries)
    {
        var menu = new ContextMenu
        {
            Background = B("White"),
            Foreground = B(Ink),
            BorderBrush = B(Line),
            FontSize = 14,
            FontFamily = FontFamily,
            PlacementTarget = Root,
            Placement = PlacementMode.MousePoint,
            Template = (ControlTemplate)Resources["MenuFrame"],
            HasDropShadow = false
        };
        foreach (var (txt, action) in entries)
        {
            bool danger = txt == "移到垃圾箱";
            if (danger)
                menu.Items.Add(new Separator { Height = 1, Background = B(Line), Margin = new(9, 4, 9, 4) });
            var label = Txt(txt, 14, danger ? "#D9435F" : Ink, true);
            label.MaxWidth = 248;
            var entry = new MenuItem
            {
                Cursor = Cursors.Hand,
                Header = Row(Icon(MenuGlyph(txt), 16, danger ? "#D9435F" : Sub).M(0, 0, 14), label),
                Background = B(danger ? "#FFF0F3" : "Transparent"),
                Tag = B(danger ? "DangerHover" : Soft),
                Template = (ControlTemplate)Resources["MenuEntry"]
            };
            entry.Click += (_, _) => Dispatcher.BeginInvoke(action, DispatcherPriority.Input);
            menu.Items.Add(entry);
        }
        menu.Opened += (_, _) => { if (lib.Motion) Appear(menu, true, 6); };
        return menu;
    }
    void Menu(params (string, Action)[] entries) => BuildMenu(entries).IsOpen = true;
}

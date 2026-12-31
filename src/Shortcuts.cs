namespace Ripple;

public partial class Shell
{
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
        "编辑音效" or "重命名分组" => "\uE70F",
        "设置热键" => "\uE765",
        "剪辑与导出" => "\uE8C6",
        "移到垃圾箱" or "删除分组" => "\uE74D",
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
            bool danger = txt is "移到垃圾箱" or "删除分组";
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

namespace Ripple;

public sealed partial class Library
{
    public const string HomeGroup = "我的音效";
    public List<string> Groups { get; set; } = [];

    public string[] GroupNames() => (Groups ?? []).Concat(Clips.Select(c => c.Group).Distinct().Order())
        .Append(HomeGroup).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct().ToArray();
}

public partial class Shell
{
    Clip? draggingClip;
    string? draggingGroup;
    const string GroupFormat = "Ripple.LocalGroup";
    const string ClipFormat = "Ripple.LocalClip";

    void SelectGroup(string? group, string view = "全部音效", bool clearSearch = false)
    {
        groupFilter = group;
        filter = view;
        if (clearSearch) query = "";
        pageIndex = 0;
        Go(Screen.Library);
    }

    void EditGroup(Clip? source = null, string? rename = null)
    {
        if (rename == Library.HomeGroup) return;
        var name = new TextBox { Height = 38, MaxLength = 40, Text = rename ?? "" };
        var hint = Txt(rename != null ? "保留音效和分组顺序" : source == null ? "创建后可将音效拖到新标签上" : $"将「{source.Name}」移入新分组", 12, Sub);
        void Submit()
        {
            string value = name.Text.Trim();
            var groups = lib.GroupNames();
            if (value.Length == 0 || value is "全部音效" or "星标音效" or "最近播放"
                || groups.Any(g => g != rename && string.Equals(g, value, StringComparison.OrdinalIgnoreCase)))
            {
                hint.Text = value.Length == 0 ? "请填写分组名称" : "名称已使用，请换个名称";
                hint.Foreground = B("#D9435F");
                return;
            }
            if (rename != null)
            {
                ChangeGroup(rename, value);
                return;
            }
            lib.Groups = [.. groups, value];
            if (source != null && lib.Clips.Contains(source)) source.Group = value;
            Dismiss();
            Save();
            SelectGroup(value, clearSearch: true);
        }
        name.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Submit(); } };
        ShowPanel(rename == null ? "新建分组" : "重命名分组", Col(Field("分组名称", name), hint.M(0, 8),
            Row(Pill("取消", Dismiss), Pill(rename == null ? "创建" : "保存", Submit, true).M(8)).Align(HorizontalAlignment.Right).M(0, 18)), 396);
        name.Focus();
        name.SelectAll();
    }

    void ConfirmDeleteGroup(string group)
    {
        if (group == Library.HomeGroup) return;
        int count = lib.Clips.Count(c => c.Group == group);
        var title = Txt($"删除「{group}」？", 15, Ink, true);
        title.TextWrapping = TextWrapping.Wrap;
        var note = Txt(count == 0 ? "这是空分组，不会删除任何音效。" :
            $"{count} 条音效将移回「{Library.HomeGroup}」，文件、星标和热键都会保留。", 13, Sub);
        note.TextWrapping = TextWrapping.Wrap;
        var remove = Btn(Txt("删除分组", 13, "#D9435F", true), () => ChangeGroup(group, null), "#FFF0F3");
        remove.Height = 38;
        remove.Padding = new(16, 0, 16, 0);
        ShowPanel("删除分组", Col(title, note.M(0, 8),
            Row(Pill("取消", Dismiss), remove.M(8)).Align(HorizontalAlignment.Right).M(0, 18)), 408);
    }

    void ChangeGroup(string oldName, string? newName)
    {
        if (oldName == Library.HomeGroup || !lib.Groups.Contains(oldName)) return;
        if (importing) { Info("正在导入音效，请在导入完成后修改分组"); return; }
        string destination = newName ?? Library.HomeGroup;
        if (newName == null) lib.Groups.Remove(oldName);
        else lib.Groups[lib.Groups.IndexOf(oldName)] = newName;
        // Restoring a trashed clip must not recreate a retired group.
        foreach (var clip in lib.Clips.Concat(lib.Trash.Select(t => t.Clip)))
            if (clip.Group == oldName) clip.Group = destination;
        Dismiss();
        Save();
        if (groupFilter == oldName) SelectGroup(destination);
        else Go(Screen.Library);
        Info(newName == null ? "已删除分组，音效保留在「我的音效」" : "已重命名分组");
    }

    bool PlaceGroup(string source, string target, bool after)
    {
        var groups = lib.Groups;
        if (source == target || !groups.Contains(target) || !groups.Remove(source)) return false;
        groups.Insert(groups.IndexOf(target) + (after ? 1 : 0), source);
        Save();
        Go(Screen.Library);
        return true;
    }

    void WireGroupDrag(Button tab, string group)
    {
        Point? down = null;
        tab.PreviewMouseLeftButtonDown += (_, e) => down = e.GetPosition(tab);
        tab.LostMouseCapture += (_, _) => down = null;
        tab.PreviewMouseMove += (_, e) =>
        {
            if (e.LeftButton != MouseButtonState.Pressed || down is not Point origin || !tab.IsMouseCaptured) return;
            var delta = e.GetPosition(tab) - origin;
            if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            tab.ReleaseMouseCapture();
            e.Handled = true;
            draggingGroup = group;
            tab.Opacity = .55;
            try { DragDrop.DoDragDrop(tab, new DataObject(GroupFormat, "move"), DragDropEffects.Move); }
            finally { draggingGroup = null; tab.Opacity = 1; }
        };
        bool After(DragEventArgs e) => e.GetPosition(tab).X >= tab.ActualWidth / 2;
        void ResetMarker()
        {
            tab.BorderThickness = new(0);
            tab.Padding = new(9, 4, 9, 4);
        }
        tab.BorderBrush = B(Accent);
        tab.DragOver += (_, e) =>
        {
            if (draggingGroup == null || !e.Data.GetDataPresent(GroupFormat)) return;
            e.Handled = true;
            e.Effects = draggingGroup == group ? DragDropEffects.None : DragDropEffects.Move;
            if (draggingGroup == group) return;
            bool after = After(e);
            tab.BorderThickness = after ? new(0, 0, 3, 0) : new(3, 0, 0, 0);
            tab.Padding = after ? new(9, 4, 6, 4) : new(6, 4, 9, 4);
        };
        tab.DragLeave += (_, _) => ResetMarker();
        tab.Drop += (_, e) =>
        {
            ResetMarker();
            if (draggingGroup is not string source || !e.Data.GetDataPresent(GroupFormat)) return;
            e.Handled = true;
            e.Effects = PlaceGroup(source, group, After(e)) ? DragDropEffects.Move : DragDropEffects.None;
        };
    }

    UIElement GroupTabs(string[] groups)
    {
        lib.Groups = [.. groups];
        var strip = Row();
        Button? current = null;
        Button Tab(string text, string glyph, string? group = null)
        {
            bool selected = groupFilter == group && (group != null || filter == text);
            string color = selected ? Accent : Sub;
            var label = Txt(text, 13, color, true);
            label.MaxWidth = 132;
            var b = Btn(Row(Icon(glyph, 14, color).M(0, 0, 6), label),
                () => SelectGroup(group, group == null ? text : "全部音效"),
                selected ? Soft : "Transparent", group == null ? text : $"{text} · 拖到这里移动音效");
            b.Height = 32;
            b.Padding = new(9, 4, 9, 4);
            if (draggingGroup == null ? selected : group == draggingGroup) current = b;
            if (group != null)
            {
                DropTarget(b, c => MoveToGroup(c, group));
                WireGroupDrag(b, group);
                b.ToolTip = group == Library.HomeGroup ? "我的音效 · 默认分组，可拖动排序" : $"{group} · 拖动排序，右键管理";
                if (group != Library.HomeGroup)
                    b.ContextMenu = BuildMenu(("重命名分组", () => EditGroup(rename: group)),
                        ("删除分组", () => ConfirmDeleteGroup(group)));
            }
            return strip.Add(b);
        }
        Tab("全部音效", "\uE8F1");
        DropTarget(Tab("星标音效", "\uE734"), c =>
        {
            c.Star = true;
            Save();
            Fill();
            RefreshHotbar();
            Info("已添加星标");
        });
        Tab("最近播放", "\uE823");
        foreach (string group in groups) Tab(group, "\uE8B7", group);

        var scroll = new ScrollViewer { Content = strip, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, PanningMode = PanningMode.HorizontalOnly };
        scroll.PreviewMouseWheel += (_, e) =>
        {
            scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset - Math.Sign(e.Delta) * 126);
            e.Handled = true;
        };
        var panel = GridOf([0, -1, 0, 0]);
        Button Arrow(int direction)
        {
            void Slide() => scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset + direction * 144);
            var arrow = IBtn(direction < 0 ? "\uE76B" : "\uE76C", direction < 0 ? "向左滚动" : "向右滚动", Slide, Accent, 12).Size(24, 32);
            arrow.Visibility = Visibility.Collapsed;
            long next = 0;
            arrow.AllowDrop = true;
            arrow.DragOver += (_, e) =>
            {
                if ((draggingClip == null && draggingGroup == null) || Environment.TickCount64 < next) return;
                next = Environment.TickCount64 + 380;
                Slide();
            };
            return arrow;
        }
        var left = panel.Add(Arrow(-1));
        panel.Add(scroll, 1);
        var right = panel.Add(Arrow(1), 2);
        var plus = panel.Add(IBtn("\uE710", "新建分组", () => EditGroup(), Accent, 15).Size(32, 32), 3);
        plus.Background = B(Soft);
        DropTarget(plus, c => EditGroup(c));
        scroll.ScrollChanged += (_, _) =>
        {
            left.Visibility = right.Visibility = scroll.ExtentWidth > panel.ActualWidth - 31 ? Visibility.Visible : Visibility.Collapsed;
            left.Opacity = scroll.HorizontalOffset > 0 ? 1 : .35;
            right.Opacity = scroll.HorizontalOffset < scroll.ScrollableWidth ? 1 : .35;
        };
        scroll.Loaded += (_, _) => current?.BringIntoView();
        return Box(panel, "White", 12, 3, true).Align(HorizontalAlignment.Stretch).M(0, 0, 6);
    }

    void DropTarget(Button button, Action<Clip> apply)
    {
        var normal = button.Background;
        button.AllowDrop = true;
        button.DragOver += (_, e) =>
        {
            if (draggingClip == null || !e.Data.GetDataPresent(ClipFormat)) return;
            button.Background = B("#BFBEFF");
            e.Effects = DragDropEffects.Move;
            e.Handled = true;
        };
        button.DragLeave += (_, _) => button.Background = normal;
        button.Drop += (_, e) =>
        {
            button.Background = normal;
            if (draggingClip is not Clip source || !e.Data.GetDataPresent(ClipFormat)) return;
            e.Handled = true;
            e.Effects = DragDropEffects.Move;
            if (lib.Clips.Contains(source)) apply(source);
        };
    }

    void MoveToGroup(Clip source, string group)
    {
        if (source.Group == group || !lib.Clips.Contains(source) || !lib.Groups.Contains(group)) return;
        source.Group = group;
        Save();
        Go(Screen.Library);
        Info($"已移至「{group}」");
    }


    bool PlaceClip(Clip source, Clip target, bool after)
    {
        if (source == target || filter == "最近播放") return false;
        var visible = Filtered().ToList();
        if (!visible.Remove(source)) return false;
        int index = visible.IndexOf(target);
        if (index < 0) return false;
        visible.Insert(index + (after ? 1 : 0), source);
        // Keep hidden clips in their original slots when sorting search results or a group.
        var slots = visible.ToHashSet();
        int next = 0;
        for (int i = 0; i < lib.Clips.Count; i++)
            if (slots.Contains(lib.Clips[i])) lib.Clips[i] = visible[next++];
        RegisterKeys();
        Save();
        RefreshHotbar();
        Fill();
        return true;
    }

    void WireClipDrag(Border card, Clip clip)
    {
        Point? start = null;
        card.MouseLeftButtonDown += (_, e) =>
        {
            start = e.GetPosition(card);
            card.CaptureMouse();
        };
        card.LostMouseCapture += (_, _) => start = null;
        card.MouseMove += (_, e) =>
        {
            if (e.LeftButton != MouseButtonState.Pressed) { start = null; return; }
            if (start is not Point down || (e.GetPosition(card) - down).Length < 6 || capturing != null) return;
            start = null;
            card.ReleaseMouseCapture();
            draggingClip = clip;
            try
            {
                card.Opacity = .55;
                DragDrop.DoDragDrop(card, new DataObject(ClipFormat, "move"), DragDropEffects.Move);
            }
            finally { draggingClip = null; card.Opacity = 1; }
        };
        card.MouseLeftButtonUp += (_, e) =>
        {
            if (start == null || e.Handled || capturing != null || draggingClip != null) return;
            start = null;
            card.ReleaseMouseCapture();
            if (new Rect(card.RenderSize).Contains(e.GetPosition(card))) CardClick(clip);
            e.Handled = true;
        };
        bool After(DragEventArgs e) => compact ? e.GetPosition(card).Y > card.ActualHeight / 2
            : e.GetPosition(card).X > card.ActualWidth / 2;
        void Clear()
        {
            card.BorderThickness = new(1);
            card.BorderBrush = B(audio.Current == clip ? Accent : Line);
        }
        card.AllowDrop = true;
        card.DragOver += (_, e) =>
        {
            if (draggingClip == null || !e.Data.GetDataPresent(ClipFormat)) return;
            e.Handled = true;
            e.Effects = DragDropEffects.None;
            if (filter == "最近播放" || draggingClip == clip) return;
            e.Effects = DragDropEffects.Move;
            bool after = After(e);
            card.BorderBrush = B(Accent);
            card.BorderThickness = compact
                ? new(0, after ? 0 : 3, 0, after ? 3 : 0)
                : new(after ? 0 : 3, 0, after ? 3 : 0, 0);
        };
        card.DragLeave += (_, _) => Clear();
        card.Drop += (_, e) =>
        {
            Clear();
            if (draggingClip is not Clip source || !e.Data.GetDataPresent(ClipFormat)) return;
            e.Handled = true;
            e.Effects = PlaceClip(source, clip, After(e)) ? DragDropEffects.Move : DragDropEffects.None;
            if (filter == "最近播放") Info("最近播放按时间排列，请在其他标签中调整顺序");
        };
    }
}

using Microsoft.Win32.SafeHandles;
using System.ComponentModel;

namespace Ripple;

// Keep a reference to the original file. Opening the same path after a rename
// must never authorize deleting the replacement.
public sealed record AudioIdentity(uint Volume, ulong FileId, ulong Created, ulong Modified, ulong Length)
{
    [StructLayout(LayoutKind.Sequential)]
    struct FileInfoNative
    {
        public uint Attributes, CreatedLo, CreatedHi, AccessLo, AccessHi, WriteLo, WriteHi, Volume, SizeHi, SizeLo, Links, IndexHi, IndexLo;
    }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern SafeFileHandle CreateFileW(string path, uint access, FileShare share, IntPtr security, FileMode mode, uint flags, IntPtr template);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool GetFileInformationByHandle(SafeFileHandle handle, out FileInfoNative info);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool SetFileInformationByHandle(SafeFileHandle handle, int kind, ref int value, uint size);

    static SafeFileHandle Open(string path, bool delete)
    {
        if (!Path.IsPathFullyQualified(path))
            throw new IOException("无法验证文件路径");
        const uint readAttributes = 0x80, deleteAccess = 0x10000, openReparsePoint = 0x00200000;
        var handle = CreateFileW(path, readAttributes | (delete ? deleteAccess : 0), delete ? FileShare.Read : FileShare.ReadWrite | FileShare.Delete,
          IntPtr.Zero, FileMode.Open, openReparsePoint, IntPtr.Zero);
        if (handle.IsInvalid)
            throw new Win32Exception(Marshal.GetLastWin32Error());
        return handle;
    }
    static AudioIdentity Read(SafeFileHandle handle)
    {
        if (!GetFileInformationByHandle(handle, out var f))
            throw new Win32Exception(Marshal.GetLastWin32Error());
        if (((FileAttributes)f.Attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
            throw new IOException("无法验证链接或目录");
        static ulong Join(uint hi, uint lo) => ((ulong)hi << 32) | lo;
        return new(f.Volume, Join(f.IndexHi, f.IndexLo), Join(f.CreatedHi, f.CreatedLo), Join(f.WriteHi, f.WriteLo), Join(f.SizeHi, f.SizeLo));
    }
    public static AudioIdentity? Inspect(string path)
    {
        try
        {
            using var handle = Open(path, false);
            return Read(handle);
        }
        catch (Exception e) when (e is IOException or Win32Exception or ArgumentException) { return null; }
    }
    public void DeleteOriginal(string path)
    {
        // Verify and delete through the same handle, without reopening by name.
        using var handle = Open(path, true);
        if (Read(handle) != this)
            throw new IOException("文件已改变，已取消删除");
        const int fileDispositionInfo = 4;
        int remove = 1;
        if (!SetFileInformationByHandle(handle, fileDispositionInfo, ref remove, sizeof(int)))
            throw new Win32Exception(Marshal.GetLastWin32Error());
    }
}
public sealed record TrashEntry(Clip Clip, DateTime RemovedUtc, int Index, AudioIdentity? Original);
public partial class Shell
{
    int trashPage;
    readonly HashSet<TrashEntry> trashSelection = new();
    static bool SamePath(string a, string b) => string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
    bool InLibrary(string file) => lib.Clips.Any(c => SamePath(c.File, file));
    void MoveToTrash(Clip c)
    {
        int index = lib.Clips.IndexOf(c);
        if (index < 0)
            return;
        var item = new TrashEntry(c, DateTime.UtcNow, index, Managed(c) ? c.Owned : null);
        if (audio.Current == c)
            audio.StopClip();
        if (editing == c)
            editing = null;
        lib.Clips.RemoveAt(index);
        RefreshClipRules(c);
        lib.Trash.Insert(0, item);
        trashPage = 0;
        if (last == c)
            last = lib.Clips.FirstOrDefault();
        if (groupFilter != null && !lib.Clips.Any(x => x.Group == groupFilter))
            groupFilter = null;
        mini?.Close();
        RegisterKeys();
        Go(Screen.Library);
        Info("已移到垃圾箱，可随时还原");
        SaveNow();
    }
    Clip Recover(TrashEntry item)
    {
        lib.Trash.Remove(item);
        trashSelection.Remove(item);
        var c = item.Clip;
        if (c.Hotkey != "" && (c.Hotkey == lib.Panic || c.Hotkey == lib.Ptt || lib.Clips.Any(x => x.Hotkey == c.Hotkey)))
        {
            c.Hotkey = "";
        }
        return c;
    }
    void RestoreClip(TrashEntry item)
    {
        if (!lib.Trash.Contains(item))
            return;
        var c = item.Clip;
        if (InLibrary(c.File))
        {
            Info("音效库中已有此文件");
            return;
        }
        if (!File.Exists(c.File))
        {
            Info("找不到音效文件，请重新导入");
            return;
        }
        if (item.Original != null && AudioIdentity.Inspect(c.File) != item.Original)
        {
            Info("文件已改变，请重新导入");
            return;
        }
        var key = c.Hotkey;
        lib.Clips.Insert(Math.Clamp(item.Index, 0, lib.Clips.Count), Recover(item));
        RefreshClipRules(c);
        last ??= c;
        RegisterKeys();
        if (syncTrash != null)
        {
            syncTrash();
            UpdatePlayer();
        }
        else
            Go(Screen.Trash);
        Info(key == c.Hotkey ? "已还原到音效库" : "已还原，原热键已被占用，请重新设置");
        SaveNow();
    }
    UIElement TrashView()
    {
        var view = GridOf(null, [60, 46, -1]);
        var scroller = Scroll(new Grid());
        void Render()
        {
            view.Children.Clear();
            int count = lib.Trash.Count, pages = Math.Max(1, (count + ChunkSize - 1) / ChunkSize);
            trashPage = Math.Clamp(trashPage, 0, pages - 1);
            var tools = Row(Txt($"{count} 条音效", 13, Sub));
            if (pages > 1)
                tools.Add(Row(IBtn("\uE76B", "上一页", () => { trashPage--; Render(); scroller.ScrollToTop(); }), Txt($"{trashPage + 1} / {pages}", 12, Sub), IBtn("\uE76C", "下一页", () => { trashPage++; Render(); scroller.ScrollToTop(); })).M(8));
            view.Add(Header("垃圾箱", tools));
            if (count == 0)
            {
                var emptyState = Col(Box(Icon("\uE74D", 26, Accent), Soft, 18).Size(58, 58).Align(HorizontalAlignment.Center),
                 Txt("垃圾箱是空的", 18, Ink, true).Align(HorizontalAlignment.Center).M(0, 13, 0, 6),
                 Txt("从音效库移除的音效会出现在这里", 13, Sub),
                 Pill("返回音效库", OpenLibrary).Align(HorizontalAlignment.Center).M(0, 18));
                var panel = Box(emptyState.Align(HorizontalAlignment.Center), "White", 16, 0, true);
                Grid.SetRowSpan(panel, 2);
                view.Add(panel, 0, 1);
                scroller.Content = null;
                return;
            }
            var rows = Col();
            var visible = new List<(TrashEntry item, TextBlock icon, Border card)>();
            var checkAll = Icon("", 16, Accent);
            var selectText = Txt("", 13, Ink, true);
            var selected = Txt("", 12, Sub).M(12);
            var remove = DangerButton("批量删除", () => AskDelete(lib.Trash.Where(trashSelection.Contains).ToArray()));
            var all = Btn(Row(checkAll, selectText.M(8)), () =>
            {
                if (trashSelection.Count == count)
                    trashSelection.Clear();
                else
                    trashSelection.UnionWith(lib.Trash);
                RefreshSelection();
            }, Soft, "选择所有页面的音效");
            all.Height = 36;
            all.Padding = new(12, 6, 12, 6);
            tools.Add(remove.M(12));
            view.Add(Row(all, selected, Txt("仅删除 Ripple 保存的文件，导入源文件不受影响。", 12, Sub).M(20)).M(0, 0, 0, 10), 0, 1);
            void RefreshSelection()
            {
                bool full = trashSelection.Count == count;
                checkAll.Text = full ? "\uE73D" : trashSelection.Count == 0 ? "\uE739" : "\uE73C";
                selectText.Text = full ? "取消全选" : "全选";
                selected.Text = $"已选 {trashSelection.Count} / {count}";
                remove.IsEnabled = trashSelection.Count > 0;
                remove.Opacity = remove.IsEnabled ? 1 : .48;
                foreach (var (item, icon, card) in visible)
                {
                    bool on = trashSelection.Contains(item);
                    icon.Text = on ? "\uE73D" : "\uE739";
                    icon.Foreground = B(on ? Accent : Sub);
                    card.BorderBrush = B(on ? Accent : Line);
                    card.Background = B(on ? "#F8F8FF" : "White");
                }
            }
            foreach (var item in lib.Trash.Skip(trashPage * ChunkSize).Take(ChunkSize))
            {
                var c = item.Clip;
                var line = GridOf([40, 54, -1, 0]);
                void Select()
                {
                    if (!trashSelection.Add(item))
                        trashSelection.Remove(item);
                    RefreshSelection();
                }
                var check = Icon("", 17, Sub);
                var box = Btn(check, Select, "Transparent", "选择 " + c.Name).Size(32, 34);
                box.Padding = new(0);
                line.Add(box.Align());
                UIElement art = HasCover(c) ? new Border { Width = 40, Height = 40, CornerRadius = new(11), Background = new ImageBrush(CoverImage(c.Cover)!) { Stretch = Stretch.UniformToFill }, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
                 : Box(Icon(SymbolOf(c).Glyph, 18, ClipColor(c)), ClipBackdrop(c), 11).Size(40, 40).Align();
                line.Add(art, 1);
                var kind = !Managed(c) ? "外部引用" : c.ImportedFrom == null ? "本地创作" : "Ripple 副本";
                var size = item.Original?.Length ?? 0;
                var readable = size == 0 ? "" : size < 1048576 ? $"   ·   {size / 1024d:0.#} KB" : $"   ·   {size / 1048576d:0.##} MB";
                var path = Txt($"{kind}   ·   {Path.GetExtension(c.File).TrimStart('.').ToUpperInvariant()}{readable}", 12, Sub);
                path.ToolTip = c.File;
                var details = Col(Txt(c.Name, 15, Ink, true), path.M(0, 4, 0, 4), Txt($"{item.RemovedUtc.ToLocalTime():yyyy/MM/dd  HH:mm} 移入   ·   {c.Group}", 12, Sub)).M(0, 0, 14);
                details.Cursor = Cursors.Hand;
                details.Background = Brushes.Transparent;
                details.MouseLeftButtonUp += (_, e) => { Select(); e.Handled = true; };
                line.Add(details, 2);
                line.Add(Row(Pill("还原", () => RestoreClip(item), false, "\uE7A7"), DangerButton("永久删除", () => AskDelete(item)).M(8)), 3);
                var card = Box(line, "White", 15, 16, true).M(0, 0, 0, 10);
                visible.Add((item, check, card));
                rows.Add(card);
            }
            RefreshSelection();
            scroller.Content = rows;
            view.Add(scroller, 0, 2);
        }
        syncTrash = Render;
        Render();
        return view;
    }
    static Button DangerButton(string label, Action action)
    {
        var b = Btn(Row(Icon("\uE74D", 14, "#D9435F").M(0, 0, 7), Txt(label, 13, "#D9435F", true)), action, "#FFF0F3");
        b.Padding = new(15, 8, 15, 8);
        b.Height = 38;
        return b;
    }
    HashSet<string> ActivePaths() => lib.Clips.Select(c => Path.GetFullPath(c.File)).ToHashSet(StringComparer.OrdinalIgnoreCase);
    bool CanDelete(TrashEntry item, HashSet<string> active) => Managed(item.Clip) && item.Original != null && item.Original == item.Clip.Owned && !active.Contains(Path.GetFullPath(item.Clip.File));
    void AskDelete(params TrashEntry[] items)
    {
        if (items.Length == 0)
            return;
        var active = ActivePaths();
        var plan = items.Select(item => (item, delete: CanDelete(item, active) && AudioIdentity.Inspect(item.Clip.File) == item.Original)).ToArray();
        int files = plan.Count(x => x.delete), records = plan.Length - files;
        var list = Txt(string.Join("\n\n", plan.Select(x => (x.delete ? "" : "[仅清除记录] ") + x.item.Clip.Name + "\n" + x.item.Clip.File)), 13, Ink);
        list.TextWrapping = TextWrapping.Wrap;
        list.TextTrimming = TextTrimming.None;
        var scroll = Scroll(list);
        scroll.MaxHeight = 205;
        var text = files > 0 ? $"将永久删除 Ripple 保存的 {files} 个文件，无法撤销。导入源文件不受影响。" : "";
        if (records > 0)
            text += (files > 0 ? "另" : "") + $"有 {records} 项无法验证或不属于 Ripple，仅清除记录。";
        var message = Txt(text, 14, Ink);
        message.TextWrapping = TextWrapping.Wrap;
        message.LineHeight = 22;
        var cancel = Pill("取消", Dismiss);
        ShowPanel(files > 0 ? $"永久删除 {items.Length} 条音效？" : "清除垃圾箱记录？", Col(message, Box(scroll, Soft, 10, 12).M(0, 14, 0, 18),
         Row(cancel, DangerButton(files > 0 ? "永久删除" : "仅清除记录", () => { Dismiss(); FinishDelete(plan); }).M(10)).Align(HorizontalAlignment.Right)), 550);
        cancel.Focus();
    }
    void FinishDelete(params (TrashEntry item, bool delete)[] plan)
    {
        var done = new HashSet<TrashEntry>();
        int failed = 0, deleted = 0;
        var existing = lib.Trash.ToHashSet();
        var active = ActivePaths();
        foreach (var (item, delete) in plan)
        {
            if (!existing.Remove(item))
                continue;
            if (delete)
            {
                if (!CanDelete(item, active))
                {
                    failed++;
                    continue;
                }
                try
                {
                    item.Original!.DeleteOriginal(item.Clip.File);
                    deleted++;
                }
                catch (Exception e) when (e is IOException or Win32Exception) { failed++; continue; }
            }
            done.Add(item);
        }
        lib.Trash.RemoveAll(done.Contains);
        trashSelection.ExceptWith(done);
        foreach (var item in done)
            ReleaseCover(item.Clip.Cover);
        if (syncTrash != null)
        {
            syncTrash();
            UpdatePlayer();
        }
        else
            Go(Screen.Trash);
        Info($"已删除 {deleted} 个 Ripple 文件" + (done.Count > deleted ? $" · 清除 {done.Count - deleted} 条记录" : "") + (failed > 0 ? $" · {failed} 项未能删除，已保留" : ""));
        SaveNow();
    }
}

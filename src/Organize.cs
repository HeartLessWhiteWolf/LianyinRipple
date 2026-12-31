namespace Ripple;

public record ActionKey(string Key = "", string Scope = "", bool Hold = false);

public sealed partial class Library
{
    public bool ActionHotkeys { get; set; } = true;
    public Dictionary<string, ActionKey> Actions { get; set; } = new();
}

public partial class Shell
{
    readonly Queue<Clip> upcoming = new();
    async void LocalPlay(Clip clip)
    {
        StopCutPreview();
        using var player = new ClipPreview(new(clip, 0, Math.Min(600, clip.Duration), false, false, (float)clip.Gain), lib.Output);
        cutPreview = player;
        Info("仅本地试听 · Esc 停止全部");
        try
        {
            await player.PlayAsync();
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { Info(e.Message); }
        finally { if (cutPreview == player) cutPreview = null; }
    }
    void Organize()
    {
        var clips = Filtered().ToList();
        var selected = new HashSet<Clip>();
        var rows = new StackPanel();
        var group = new TextBox { Width = 145, Height = 36, ToolTip = "新分组" };
        var note = new TextBox { Width = 220, Height = 36, ToolTip = "标签和备注，可搜索" };
        long bytes = 0;
        var sizes = new Dictionary<Clip, long>();
        foreach (var c in clips)
            try
            {
                var n = new FileInfo(c.File).Length;
                sizes[c] = n;
                bytes += n;
            }
            catch (IOException) { }
        var duplicates = sizes.GroupBy(p => p.Value).Where(g => g.Count() > 1).SelectMany(g => g.Select(x => x.Key)).ToHashSet();
        var count = Txt("", 13, Sub);
        void Display()
        {
            count.Text = $"已选 {selected.Count} / {clips.Count}    ·    {bytes / 1048576d:F1} MB    ·    {duplicates.Count} 条同大小候选";
            rows.Children.Clear();
            foreach (var c in clips)
            {
                var box = new CheckBox { Content = Txt((duplicates.Contains(c) ? "≈  " : "") + c.Name + "    " + c.Notes, 13), IsChecked = selected.Contains(c), Margin = new(4) };
                box.Click += (_, _) => { if (box.IsChecked == true) selected.Add(c); else selected.Remove(c); count.Text = $"已选 {selected.Count} / {clips.Count}"; };
                rows.Add(box);
            }
        }
        async void FindCopies()
        {
            count.Text = "正在比对内容…";
            try
            {
                var candidates = duplicates.ToArray();
                var copies = await Task.Run(() => candidates.GroupBy(c =>
                {
                    using var stream = File.OpenRead(c.File);
                    return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream));
                }).Where(g => g.Count() > 1).SelectMany(g => g).ToArray());
                selected.Clear();
                selected.UnionWith(copies);
                Display();
                count.Text = $"已选 {copies.Length} 条内容完全一致的音效（包含原条目）";
            }
            catch (Exception ex) { count.Text = ex.Message; }
        }
        void Commit()
        {
            RegisterKeys();
            Save();
            RefreshHotbar();
            Dismiss();
            Go(Screen.Library);
        }
        void Order(IEnumerable<Clip> order)
        {
            var queue = new Queue<Clip>(order);
            var set = clips.ToHashSet();
            lib.Clips = lib.Clips.Select(c => set.Contains(c) ? queue.Dequeue() : c).ToList();
            Commit();
        }
        void QueueSelected(bool shuffle)
        {
            var queue = clips.Where(c => selected.Count == 0 || selected.Contains(c)).ToArray();
            if (shuffle)
                Random.Shared.Shuffle(queue);
            if (queue.Length == 0)
                return;
            if (lib.Repeat)
            {
                Info("请先关闭单曲循环");
                return;
            }
            Dismiss();
            Play(queue[0]);
            foreach (var c in queue.Skip(1))
                upcoming.Enqueue(c);
        }
        Display();
        ShowPanel("批量整理与播放", Col(count,
            Row(Pill("查重", FindCopies), Pill("全选", () => { selected.UnionWith(clips); Display(); }), Pill("清除", () => { selected.Clear(); Display(); }).M(6),
            Pill("按名称", () => Order(clips.OrderBy(c => c.Name))).M(6), Pill("按时长", () => Order(clips.OrderBy(c => c.Duration))).M(6)).M(0, 10),
            Scroll(rows).Size(double.NaN, 230).M(0, 8),
            Row(Txt("分组", 12), group.M(8), Txt("标签备注", 12).M(8), note.M(8)).M(0, 8),
            Row(Pill("播放队列", () => QueueSelected(false)), Pill("随机播放", () => QueueSelected(true)).M(8),
            Pill("应用到所选", () =>
            {
                foreach (var c in selected)
                {
                    if (group.Text.Trim() != "")
                        c.Group = group.Text.Trim();
                    if (note.Text.Trim() != "")
                        c.Notes = note.Text.Trim();
                }
                Commit();
            }, true).M(8)).M(0, 12)), 570);
    }

    [DllImport("user32")] static extern short GetAsyncKeyState(int key);
    readonly Dictionary<string, Action> held = new();
    Dictionary<string, Action> Commands() => new()
    {
        ["软件静音"] = Mute,
        ["切换变声"] = () => EnableVoice(audio.Voice == 0),
        ["暂停或继续"] = Toggle,
        ["停止音效"] = () => { upcoming.Clear(); audio.StopClip(); UpdatePlayer(); },
        ["口令监听"] = () => SetListening(speech == null),
        ["快捷栏"] = Hotbar,
        ["停止共享"] = StopShare,
        ["耳返"] = ToggleReturn
    };
    async void ActionPress(string name, ActionKey key, Action command)
    {
        if (!lib.ActionHotkeys || !InScope(key.Scope) || held.ContainsKey(name))
            return;
        if (!key.Hold || name is not ("软件静音" or "切换变声"))
        {
            command();
            return;
        }
        if (name == "软件静音" ? audio.Muted : audio.Voice != 0)
            return;
        Action release = name == "软件静音" ? () => { if (audio.Muted) Mute(); }
        : () => EnableVoice(false);
        held[name] = release;
        command();
        int code = VKey(key.Key.Split('+')[^1]);
        while (!closing && held.ContainsKey(name) && GetAsyncKeyState(code) < 0 && InScope(key.Scope))
            await Task.Delay(35);
        if (held.Remove(name) && !closing)
            release();
    }
}

using Microsoft.Win32;
using System.Text.Json;

namespace Ripple;

public record ActionKey(string Key = "", string Scope = "", bool Hold = false);

public sealed partial class Library
{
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

    bool suspended;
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
        if (suspended || !InScope(key.Scope) || held.ContainsKey(name))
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
    void ActionPanel()
    {
        var list = new StackPanel();
        var inputs = new Dictionary<string, Func<ActionKey>>();
        foreach (var name in Commands().Keys)
        {
            var k = lib.Actions.GetValueOrDefault(name) ?? new();
            var key = HotkeyBox(k.Key);
            var scope = new TextBox { Text = k.Scope, Width = 135, Height = 34 };
            var hold = new CheckBox { IsChecked = k.Hold, IsEnabled = name is "软件静音" or "切换变声", VerticalAlignment = VerticalAlignment.Center };
            list.Add(SelectRow(name, "", Row(key.Size(150, 34), scope.M(10), hold.M(16))));
            inputs[name] = () => new(key.Text, scope.Text.Trim(), hold.IsEnabled && hold.IsChecked == true);
        }
        void Apply(Dictionary<string, ActionKey> data)
        {
            if (data.Any(k => !inputs.ContainsKey(k.Key) || k.Value?.Key == null || k.Value.Key != "" && VKey(k.Value.Key.Split('+')[^1]) == 0))
            {
                Info("无效的快捷键配置");
                return;
            }
            var all = data.Values.Select(k => k.Key).Concat(lib.Clips.Select(c => c.Hotkey)).Append(lib.Panic).Append(lib.Ptt).Where(x => x != "").ToArray();
            if (all.Distinct().Count() != all.Length)
            {
                Info("快捷键冲突，请检查音效、发言键和紧急停止");
                return;
            }
            var old = lib.Actions;
            lib.Actions = data;
            RegisterKeys();
            if (!suspended && data.Values.Count(v => v.Key != "") != bindings.Keys.Count(i => i >= 2 && i < 100))
            {
                lib.Actions = old;
                RegisterKeys();
                Info("注册失败，已恢复");
                return;
            }
            Dismiss();
            Save();
        }
        void Transfer(bool save)
        {
            try
            {
                FileDialog d = save ? new SaveFileDialog { FileName = "Ripple.keys.json" } : new OpenFileDialog();
                d.Filter = "动作快捷键|*.json";
                if (d.ShowDialog(this) != true)
                    return;
                if (save)
                {
                    if (d.FileName.StartsWith(Library.Root, StringComparison.OrdinalIgnoreCase))
                        throw new IOException("请选择数据目录外的位置");
                    File.WriteAllText(d.FileName, JsonSerializer.Serialize(lib.Actions));
                }
                else
                    Apply(JsonSerializer.Deserialize<Dictionary<string, ActionKey>>(File.ReadAllText(d.FileName)) ?? throw new IOException("文件无效"));
            }
            catch (Exception ex) { Info(ex.Message); }
        }
        ShowPanel("动作快捷键", Col(Txt("按键组合　　　前台进程名（留空全局）　　　按住生效", 12, Sub), list,
            Row(Pill("导入", () => Transfer(false)), Pill("导出", () => Transfer(true)).M(6),
            Pill(suspended ? "启用动作" : "暂停动作", () => { suspended = !suspended; RegisterKeys(); Dismiss(); }).M(6),
            Pill("保存", () => Apply(inputs.ToDictionary(p => p.Key, p => p.Value())), true).M(8))), 570);
    }
}

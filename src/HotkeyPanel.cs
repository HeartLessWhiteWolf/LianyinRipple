using Microsoft.Win32;
using System.Text.Json;

namespace Ripple;

public partial class Shell
{
    sealed class KeyDraft(Library source)
    {
        public string Panic = source.Panic, Ptt = source.Ptt;
        public bool ClipsOn = source.ClipHotkeys, ActionsOn = source.ActionHotkeys;
        public readonly Dictionary<Clip, string> Clips = source.Clips.ToDictionary(c => c, c => c.Hotkey);
        public Dictionary<string, ActionKey> Actions = new(source.Actions);

        public void Apply(Library target)
        {
            target.Panic = Panic;
            target.Ptt = Ptt;
            target.ClipHotkeys = ClipsOn;
            target.ActionHotkeys = ActionsOn;
            target.Actions = Actions;
            foreach (var (clip, key) in Clips) clip.Hotkey = key;
        }
    }

    // Compare the combination Windows registers, including aliases such as Return / Enter.
    static (int Mods, byte Code) Combination(string key)
    {
        var pieces = key.Split('+');
        int mods = 0;
        foreach (var prefix in pieces[..^1])
        {
            int bit = prefix switch { "Ctrl" => 2, "Alt" => 1, "Shift" => 4, _ => 0 };
            if (bit == 0 || (mods & bit) != 0) return default;
            mods |= bit;
        }
        return (mods, VKey(pieces[^1]));
    }

    string? SaveKeys(KeyDraft draft)
    {
        var owners = new Dictionary<(int, byte), string>();
        var entries = draft.Clips.Select(p => (Name: p.Key.Name, Key: p.Value))
            .Concat(draft.Actions.Select(p => (Name: p.Key, Key: p.Value.Key)))
            .Append(("全部停止", draft.Panic)).Append(("游戏发言键", draft.Ptt));
        foreach (var (name, key) in entries)
        {
            if (key.Length == 0) continue;
            var combo = Combination(key);
            if (combo.Code == 0 || key == draft.Ptt && combo.Mods != 0) return $"{name} 的按键无效";
            if (!owners.TryAdd(combo, name)) return $"{key} 冲突 · {owners[combo]} / {name}";
        }
        if (lib.Clips.Count != draft.Clips.Count || lib.Clips.Any(c => !draft.Clips.ContainsKey(c)))
            return "音效库已变化，请重新打开热键设置";

        var previous = new KeyDraft(lib);
        draft.Apply(lib);
        RegisterKeys();
        int expected = owners.Count - (draft.Ptt == "" ? 0 : 1)
            - (!draft.ActionsOn ? draft.Actions.Values.Count(v => v.Key != "") : 0)
            - (draft.ClipsOn ? 0 : draft.Clips.Values.Count(v => v != ""));
        if (bindings.Count != expected)
        {
            previous.Apply(lib);
            RegisterKeys();
            return "有热键无法注册，请检查其他应用占用";
        }
        Save();
        if (draft.Clips.Any(p => previous.Clips[p.Key] != p.Value)) RefreshHotbar();
        return null;
    }

    static Grid WithHint(TextBox field, string hint)
    {
        var g = new Grid();
        g.Add(field);
        var label = g.Add(Txt(hint, 12, Sub));
        label.HorizontalAlignment = HorizontalAlignment.Center;
        label.IsHitTestVisible = false;
        void Update() => label.Visibility = field.Text.Length == 0 && !field.IsKeyboardFocused
            ? Visibility.Visible : Visibility.Collapsed;
        field.TextChanged += (_, _) => Update();
        field.IsKeyboardFocusedChanged += (_, _) => Update();
        Update();
        return g;
    }

    void HotkeyPanel()
    {
        Toast.Visibility = Visibility.Collapsed;
        var draft = new KeyDraft(lib);
        foreach (var (name, action) in draft.Actions.ToArray())
            if (action?.Key == null || action.Scope == null) draft.Actions.Remove(name);
        var spacing = ActualHeight < 712 ? 2 : 4;
        var names = Commands().Keys.ToArray();
        var clipCount = Txt("", 12, Sub);
        var actionCount = Txt("", 12, Sub);
        var note = Txt("点击键位录入，退格清除", 12, Sub);
        void Counts()
        {
            clipCount.Text = $"{draft.Clips.Values.Count(k => k != "")} / {draft.Clips.Count}";
            actionCount.Text = $"{draft.Actions.Values.Count(k => k.Key != "")} / {names.Length}";
        }
        Grid KeyField(object tag, string value, Action<string> change, bool single = false)
        {
            var box = HotkeyBox(value, single);
            box.Tag = tag;
            box.Height = 32;
            box.TextAlignment = TextAlignment.Center;
            box.Padding = new(4, 1, 4, 1);
            box.FontSize = 12;
            box.FontWeight = FontWeights.SemiBold;
            void Paint()
            {
                box.Background = B(box.Text == "" ? "Transparent" : Soft);
                box.Foreground = B(Accent);
            }
            box.TextChanged += (_, _) => { change(box.Text); Paint(); Counts(); };
            Paint();
            return WithHint(box, "未设置");
        }
        Border GlobalKey(string glyph, string title, string hint, Grid field)
        {
            var line = GridOf([30, -1, 148]);
            line.Add(Icon(glyph, 18, Accent));
            line.Add(Col(Txt(title, 14, Ink, true), Txt(hint, 12, Sub).M(0, 3)).Align(), 1);
            line.Add(field, 2);
            return Box(line, "#F6F7FC", 12, 12);
        }
        var global = GridOf([376, 16, -1]);
        global.Add(GlobalKey("\uE71A", "全部停止", "始终生效，不受下方开关影响",
            KeyField("panic", draft.Panic, k => draft.Panic = k)));
        var talk = GlobalKey("\uE720", "自动按住游戏发言键", "发送期间持续按住，含共享静音时段",
            KeyField("ptt", draft.Ptt, k => draft.Ptt = k, true));
        var explanation = PttNote();
        explanation.Width = 360;
        talk.ToolTip = explanation;
        global.Add(talk, 2);
        Grid Heading(string title, TextBlock count, bool on, Action<bool> set)
        {
            var row = GridOf([-1, 0]);
            row.Add(Row(Txt(title, 15, Ink, true), count.M(10)));
            var toggle = Switch(on, set, out _, false);
            toggle.ToolTip = title + " · 保存后生效";
            System.Windows.Automation.AutomationProperties.SetName(toggle, title);
            row.Add(toggle, 1);
            return row.M(0, 0, 0, 10);
        }

        var clips = Col();
        var viewport = Scroll(clips);
        var query = new TextBox { Height = 30, FontSize = 12, Padding = new(9, 2, 9, 2), Tag = "search" };
        void AllowTyping(TextBox box)
        {
            box.GotKeyboardFocus += (_, _) => UnregisterKeys(true);
            box.LostKeyboardFocus += (_, _) => RegisterKeys();
        }
        AllowTyping(query);
        var preferred = audio.Current ?? last;
        void ListClips()
        {
            clips.Children.Clear();
            viewport.ScrollToTop();
            string term = query.Text.Trim();
            var matches = draft.Clips.Keys.Where(c => c.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || draft.Clips[c].Contains(term, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(c => draft.Clips[c] != "").ThenByDescending(c => c == preferred).ToArray();
            if (matches.Length == 0)
                clips.Add(Txt(draft.Clips.Count == 0 ? "导入音效后可在这里设置热键" : "没有匹配的音效", 13, Sub).M(2, 20));
            int index = 0;
            void More()
            {
                int end = Math.Min(matches.Length, index + 40);
                for (; index < end; index++)
                {
                    var clip = matches[index];
                    var row = GridOf([24, -1, 148]);
                    row.Add(Icon("\uE8D6", 14, Accent).Align());
                    var title = row.Add(Txt(clip.Name, 13).M(0, 0, 8), 1);
                    title.ToolTip = clip.Name + " · " + clip.Group;
                    row.Add(KeyField(clip, draft.Clips[clip], k => draft.Clips[clip] = k), 2);
                    clips.Add(row.M(0, spacing, 0, spacing));
                }
                if (index < matches.Length)
                    clips.Add(Pill($"显示更多 · 还有 {matches.Length - index} 条", () =>
                    {
                        clips.Children.RemoveAt(clips.Children.Count - 1);
                        More();
                    }));
            }
            More();
        }
        query.TextChanged += (_, _) => ListClips();
        ListClips();
        var left = GridOf(null, [0, 0, -1]);
        left.Add(Heading("音效热键", clipCount, draft.ClipsOn, v => draft.ClipsOn = v));
        left.Add(WithHint(query, "搜索音效或按键").M(0, 0, 0, 4), 0, 1);
        left.Add(viewport, 0, 2);

        var actions = Col();
        Grid ActionLine() => GridOf([-1, 112, 10, 148]);
        void ListActions()
        {
            actions.Children.Clear();
            foreach (var name in names.OrderByDescending(n => !string.IsNullOrEmpty(draft.Actions.GetValueOrDefault(n)?.Key)))
            {
                var current = draft.Actions.GetValueOrDefault(name) ?? new();
                bool hold = current.Hold;
                var line = ActionLine();
                var label = name switch
                {
                    "软件静音" => "人声静音", "快捷栏" => "浮动快捷栏",
                    "口令监听" => "语音触发", "耳返" => "变声耳返", _ => name
                };
                var title = line.Add(Row(Txt(label, 13, Ink, true)));
                var scope = new TextBox { Text = current.Scope, Tag = "scope:" + name, FontSize = 12,
                    Height = 32, Padding = new(7, 1, 7, 1), ToolTip = "仅在此前台进程生效，如 game.exe。留空为全局。" };
                AllowTyping(scope);
                line.Add(WithHint(scope, "全局"), 1);
                string key = current.Key;
                void Edit()
                {
                    draft.Actions[name] = new(key, scope.Text.Trim(), hold);
                    Counts();
                }
                scope.TextChanged += (_, _) => Edit();
                line.Add(KeyField(name, key, k => { key = k; Edit(); }), 3);
                if (name is "软件静音" or "切换变声")
                {
                    var mode = Txt(hold ? "按住" : "切换", 12, Accent, true);
                    var button = Btn(mode, () =>
                    {
                        hold = !hold;
                        mode.Text = hold ? "按住" : "切换";
                        Edit();
                    }, Soft, "点击更改触发方式 · 按住时生效，或每按一次切换");
                    button.Padding = new(7, 3, 7, 3);
                    title.Add(button.Align().M(8));
                }
                actions.Add(line.M(0, spacing, 0, spacing));
            }
            Counts();
        }
        ListActions();
        var right = GridOf(null, [0, 34, -1]);
        right.Add(Heading("动作热键", actionCount, draft.ActionsOn, v => draft.ActionsOn = v));
        var headers = ActionLine();
        headers.Add(Txt("动作 / 触发方式", 12, Sub));
        headers.Add(Txt("前台进程", 12, Sub).Align(HorizontalAlignment.Center), 1);
        headers.Add(Txt("按键组合", 12, Sub).Align(HorizontalAlignment.Center), 3);
        right.Add(headers, 0, 1);
        right.Add(Scroll(actions), 0, 2);
        void Transfer(bool export)
        {
            try
            {
                FileDialog picker = export ? new SaveFileDialog { FileName = "Ripple.keys.json" } : new OpenFileDialog();
                picker.Filter = "动作热键|*.json";
                if (picker.ShowDialog(this) != true) return;
                if (export)
                {
                    if (picker.FileName.StartsWith(Library.Root, StringComparison.OrdinalIgnoreCase))
                        throw new IOException("请选择数据目录外的位置");
                    File.WriteAllText(picker.FileName, JsonSerializer.Serialize(draft.Actions));
                    note.Text = "已导出动作热键";
                    return;
                }
                var imported = JsonSerializer.Deserialize<Dictionary<string, ActionKey>>(File.ReadAllText(picker.FileName));
                if (imported == null || imported.Any(p => !names.Contains(p.Key) || p.Value?.Key == null ||
                    p.Value.Scope == null || p.Value.Key != "" && Combination(p.Value.Key).Code == 0 ||
                    p.Value.Hold && p.Key is not ("软件静音" or "切换变声")))
                    throw new InvalidDataException("无效的动作热键文件");
                draft.Actions = imported;
                ListActions();
                note.Text = "已载入动作热键，保存后生效";
            }
            catch (Exception ex) { note.Text = ex.Message; }
        }
        void Apply()
        {
            if (SaveKeys(draft) is string error)
            {
                note.Text = error;
                note.ToolTip = error;
                note.Foreground = B(Accent);
                return;
            }
            Dismiss();
            Info("已保存热键设置");
        }

        var columns = GridOf([376, 16, -1]);
        columns.Add(Box(left, "White", 14, 12, true));
        columns.Add(Box(right, "White", 14, 12, true), 2);
        columns.Height = Math.Clamp(ActualHeight - 288, 394, 480);
        var footer = GridOf([0, -1, 0]);
        footer.Add(Row(Pill("导入动作", () => Transfer(false)), Pill("导出动作", () => Transfer(true)).M(8)));
        footer.Add(note.M(16, 0, 10), 1);
        footer.Add(Row(Pill("取消", Dismiss), Pill("保存", Apply, true).M(8)), 2);
        ShowPanel("热键设置", Col(global, columns.M(0, 14, 0, 14), footer), 924);
    }
}

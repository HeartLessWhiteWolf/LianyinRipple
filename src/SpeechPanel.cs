namespace Ripple;

public partial class Shell
{
    SpeechSession? speech;
    TextBlock? hitLabel;
    string latestHit = "还没有命中口令";
    static readonly string[] actionNames = ["播放音效", "停止音效", "停止应用共享", "切换音色并启用变声", "恢复原声", "停止音效和共享"];

    Clip? ClipFor(SpeechRule r) => lib.Clips.Find(c => string.Equals(c.File, r.Target, StringComparison.OrdinalIgnoreCase));
    string Describe(SpeechRule rule) => rule.Action switch
    {
        SpeechAction.Play => "播放  ·  " + (ClipFor(rule)?.Name ?? "音效已移除，请重新选择"),
        SpeechAction.ChangeVoice => "变声  ·  " + lib.VoiceName(rule.Target),
        _ => actionNames[(int)rule.Action]
    };

    bool dryRun;
    readonly Queue<string> history = new();
    [DllImport("user32")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr window, out int pid);
    static bool InScope(string scope)
    {
        if (string.IsNullOrWhiteSpace(scope))
            return true;
        try
        {
            GetWindowThreadProcessId(GetForegroundWindow(), out int pid);
            using var p = Process.GetProcessById(pid);
            string name = scope.Trim();
            if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                name = name[..^4];
            return p.ProcessName.Equals(name, StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }
    void ExecuteRule(SpeechRule rule)
    {
        if (closing || dialog || !rule.Enabled || !lib.Rules.Contains(rule))
            return;
        latestHit = $"最近命中  ·  {rule.Phrase}    {DateTime.Now:HH:mm:ss}";
        bool allowed = InScope(rule.Scope);
        latestHit += dryRun ? " · 仅测试" : !allowed ? " · 非目标应用" : $" · 冷却 {rule.Cooldown}s";
        history.Enqueue(latestHit);
        if (history.Count > 20)
            history.Dequeue();
        if (hitLabel != null)
            hitLabel.Text = latestHit;
        if (dryRun || !allowed)
        {
            Info(latestHit);
            return;
        }
        Info("语音触发  ·  " + Describe(rule));
        switch (rule.Action)
        {
            case SpeechAction.Play:
                if (ClipFor(rule) is { } clip)
                    Play(clip);
                else
                    Info("该口令对应的音效已移除");
                break;
            case SpeechAction.StopClip:
                upcoming.Clear();
                audio.StopClip();
                UpdatePlayer();
                break;
            case SpeechAction.StopShare:
                StopShare();
                break;
            case SpeechAction.StopMedia:
                upcoming.Clear();
                audio.StopClip();
                StopShare();
                break;
            case SpeechAction.ChangeVoice:
                if (!lib.HasVoice(rule.Target))
                    return;
                ChooseVoice(rule.Target);
                EnableVoice(true);
                break;
            case SpeechAction.Original:
                EnableVoice(false);
                break;
        }
    }

    void StopSpeech()
    {
        speech?.Dispose();
        speech = null;
    }
    IEnumerable<SpeechRule> ActiveRules() =>
        lib.Rules.Where(r => r.Enabled && (r.Action != SpeechAction.Play || ClipFor(r) != null));

    UIElement SpeechCard()
    {
        int count = ActiveRules().Count();
        bool empty = lib.Rules.Count == 0;
        var bind = Pill("绑定麦克风", () => Go(Screen.Settings)).M(8);
        var toggle = LiveSwitch(() => speech != null, SetListening);
        System.Windows.Automation.AutomationProperties.SetName(toggle, "语音触发");
        ToolTipService.SetShowOnDisabled(toggle, true);
        var header = GridOf([-1, 42]);
        header.Add(Row(Icon("\uE720", 16, Accent).M(0, 0, 8), Txt("语音触发", 13, Sub, true)));
        header.Height = 38;
        header.Add(toggle, 1);
        var title = Txt("", 19, Ink, true);
        var hint = Txt("", 12, Sub);
        void Sync()
        {
            bool needsMic = micName == "未绑定麦克风";
            bind.Visibility = needsMic && count > 0 ? Visibility.Visible : Visibility.Collapsed;
            bool listening = speech != null;
            toggle.IsEnabled = listening || (count > 0 && !needsMic);
            toggle.Opacity = toggle.IsEnabled ? 1 : .45;
            title.Text = listening ? speech?.Ready == true ? dryRun ? "正在测试口令" : "正在监听" : "正在加载模型"
                : empty ? "还没有口令" : count == 0 ? "暂无可用口令" : needsMic ? "未绑定麦克风" : "监听已关闭";
            hint.Text = empty ? "添加口令后，说出指定文字即可播放音效或切换音色"
                : count == 0 ? "请启用口令并检查关联音效" : needsMic ? "先绑定麦克风，再开启监听"
                : dryRun ? "测试模式下仅识别口令，不执行动作" : $"{count} 条可用口令   ·   开启监听后说出口令即可触发";
            toggle.ToolTip = toggle.IsEnabled ? listening ? "关闭监听" : "开启监听" : hint.Text;
        }
        syncLive += Sync;
        Sync();
        var buttons = Row(empty ? Pill("新建口令", () => { Go(Screen.Speech); EditRule(); }, true, "\uE710")
            : Pill("管理口令", () => Go(Screen.Speech), true, "\uE713"));
        buttons.Add(bind);
        return Box(Col(header, title.M(0, 2, 0, 3), hint, buttons.M(0, 9)), "White", 16, 18, true);
    }

    async void SetListening(bool start)
    {
        StopSpeech();
        SpeechSession? next = null;
        try
        {
            if (!start)
                return;
            var enabled = ActiveRules().ToArray();
            if (enabled.Length == 0)
            {
                Info("请先添加并启用一条有效口令");
                return;
            }
            if (micName == "未绑定麦克风")
            {
                Info("请先到偏好设置绑定麦克风");
                return;
            }
            next = new SpeechSession(enabled, lib.Sensitivity);
            speech = next;
            RefreshVoiceUi();
            await next.Listen(RefreshVoiceUi, ExecuteRule);
        }
        catch (Exception e) { if (!closing && next == speech) Info(e.Message); }
        finally
        {
            if (next == speech)
            {
                StopSpeech();
                RefreshVoiceUi();
            }
        }
    }

    void RefreshClipRules(Clip clip)
    {
        if (speech != null && lib.Rules.Any(r => r.Enabled && r.Action == SpeechAction.Play &&
            string.Equals(clip.File, r.Target, StringComparison.OrdinalIgnoreCase)))
            SetListening(true);
    }

    void RulesChanged()
    {
        Save();
        if (speech != null)
            SetListening(true);
        syncRules?.Invoke();
    }

    void EditRule(SpeechRule? original = null)
    {
        if (original == null && lib.Rules.Count >= 64)
        {
            Info("最多支持 64 条口令");
            return;
        }
        var input = new TextBox { Text = original?.Phrase ?? "", MaxLength = 20, Height = 42, Padding = new Thickness(8, 2, 8, 2) };
        var action = new ComboBox { ItemsSource = actionNames, SelectedIndex = (int)(original?.Action ?? SpeechAction.Play) };
        var target = new ComboBox { MaxDropDownHeight = 225 };
        var error = Txt("", 12, "#DE536A");
        var aliases = new TextBox { Text = original?.Aliases ?? "", MaxLength = 84, Height = 34 };
        var scope = new TextBox { Text = original?.Scope ?? "", MaxLength = 80, Height = 34 };
        int level = original?.Sensitivity ?? -1;
        int cooldown = original?.Cooldown ?? 3;
        void Targets()
        {
            var kind = (SpeechAction)action.SelectedIndex;
            target.Visibility = kind is SpeechAction.Play or SpeechAction.ChangeVoice ? Visibility.Visible : Visibility.Collapsed;
            if (kind == SpeechAction.Play)
            {
                target.ItemsSource = lib.Clips.ToArray();
                target.SelectedItem = original?.Action == kind ? ClipFor(original) : lib.Clips.FirstOrDefault();
            }
            else if (kind == SpeechAction.ChangeVoice)
            {
                var choices = lib.VoiceChoices().ToArray();
                target.ItemsSource = choices;
                string id = original?.Action == kind ? original.Target : lib.Preset;
                target.SelectedItem = choices.FirstOrDefault(v => v.Id == id);
            }
        }
        action.SelectionChanged += (_, _) => Targets();
        Targets();
        void Submit()
        {
            var phrase = input.Text.Trim();
            var phones = Mandarin.Phones(phrase);
            if (phones == null)
            {
                error.Text = "请使用 2 至 20 个常用汉字，不含数字、空格和标点";
                return;
            }
            if (lib.Rules.Any(r => r != original && Mandarin.Phones(r.Phrase) == phones))
            {
                error.Text = "已有相同或同音口令，请换一种说法";
                return;
            }
            var kind = (SpeechAction)action.SelectedIndex;
            if (kind == SpeechAction.Play && target.SelectedItem is not Ripple.Clip)
            {
                error.Text = "请先导入音效，再选择要播放的音效";
                return;
            }
            if (kind == SpeechAction.ChangeVoice && target.SelectedItem is not VoiceChoice)
            {
                error.Text = "请选择音色";
                return;
            }
            string dest = kind == SpeechAction.Play ? ((Clip)target.SelectedItem).File :
                kind == SpeechAction.ChangeVoice ? ((VoiceChoice)target.SelectedItem).Id : "";
            var item = new SpeechRule(phrase, kind, dest, cooldown, original?.Enabled ?? true, aliases.Text, level, scope.Text.Trim());
            if (aliases.Text.Split(['|', ',', '，'], StringSplitOptions.RemoveEmptyEntries).Length > 4)
            {
                error.Text = "最多四个别名";
                return;
            }
            var sounds = lib.Rules.Where(r => r != original).Append(item).SelectMany(r => r.Words()).Select(Mandarin.Phones).ToArray();
            if (sounds.Contains(null) || sounds.Distinct().Count() != sounds.Length)
            {
                error.Text = "请检查别名长度、汉字或同音冲突";
                return;
            }
            if (original == null)
                lib.Rules.Add(item);
            else
                lib.Rules[lib.Rules.IndexOf(original)] = item;
            Dismiss();
            RulesChanged();
        }
        var buttons = GridOf([-1, 0]);
        if (original != null)
            buttons.Add(Pill("删除规则", () =>
            {
                ShowPanel("删除「" + original.Phrase + "」？", Col(Txt("音效库中的文件会保留。"),
                    Row(Pill("取消", Dismiss), Pill("确认删除", () => { lib.Rules.Remove(original); Dismiss(); RulesChanged(); }, true).M(8)).Align(HorizontalAlignment.Right).M(0, 20)));
            }).Align());
        buttons.Add(Row(Pill("取消", Dismiss), Pill("保存规则", Submit, true).M(8)), 1);
        ShowPanel(original == null ? "新建语音规则" : "编辑语音规则", Col(
            Txt("当我说出", 13, Ink, true), input.M(0, 7),
            Txt("建议使用 4 至 8 个汉字，例如「全体起立」，减少同音误触。", 12, Sub).M(0, 6, 0, 16),
            Txt("执行动作", 13, Ink, true), action.M(0, 7), target.M(0, 8),
            Adjust("冷却时间", 0, 60, cooldown, " 秒", v => cooldown = v).M(0, 14),
            SelectRow("别名", "最多四个，用 | 分隔", aliases.Size(220, 34)),
            SelectRow("前台应用", "进程名，留空不限", scope.Size(220, 34)),
            Adjust("灵敏度", -1, 100, level, "%（-1 跟随）", v => level = v),
            error.M(0, 6, 0, 10), buttons), 490);
        input.Focus();
        input.CaretIndex = input.Text.Length;
    }

    UIElement SpeechPage()
    {
        var pageGrid = GridOf(null, [65, -1]);
        var header = pageGrid.Add(new Border());
        var deviceHost = new Border();
        var last = (Listening: false, Ready: false, Test: false, Device: "");
        void SyncListener()
        {
            bool active = speech != null;
            var current = (active, speech?.Ready == true, dryRun, micName);
            if (header.Child != null && last == current)
                return;
            last = current;
            header.Child = Header("语音触发",
                Pill("命中记录", () => ShowPanel("本次运行 · 最近 20 次", Scroll(Col(history.Reverse().DefaultIfEmpty("暂无命中").Select(t => (UIElement)Txt(t, 13).M(0, 6)).ToArray())).Size(double.NaN, 300))).M(0, 0, 8),
                Pill(dryRun ? "退出测试" : "测试模式", () => { StopSpeech(); dryRun = !dryRun; RefreshVoiceUi(); Info(dryRun ? "开启监听后只显示命中，不执行动作" : "测试结束，重新开启监听后执行动作"); }, dryRun).M(0, 0, 8), Pill(active ? "关闭监听" : "开启监听", () => SetListening(!active), true, "\uE720"));
            string state = speech == null ? "监听已关闭" : speech.Ready ? "正在监听" : "正在加载模型";

            string status = speech?.Ready == true ? "#0BA78F" : Accent;
            var device = GridOf([58, -1]);
            device.Add(Box(Icon("\uE720", 22, status), Theme.TintBackground(status), 22).Size(44, 44).Align());
            device.Add(Col(Txt(state, 16, Ink, true), Txt(micName, 12, Sub).M(0, 4)), 1);
            deviceHost.Child = device;
        }
        SyncListener();
        syncLive += SyncListener;
        var console = GridOf([-1.15, 14, -1]);
        var meter = Meter(() => speech?.Peak ?? 0, "#0BAE9B", false, true);
        console.Add(Box(Col(deviceHost, meter.M(0, 19, 0, 3)), "White", 16, 18, true));
        int initial = lib.Sensitivity;
        var adjust = Adjust("灵敏度", 0, 100, initial, "%", v => { lib.Sensitivity = v; Save(); },
            () => { if (initial != lib.Sensitivity && speech != null) SetListening(true); initial = lib.Sensitivity; });
        var setup = Col(Row(Icon("\uE9E9", 16, Accent).M(0, 0, 9), Txt("离线识别", 15, Ink, true)),
            adjust.M(0, 6), Txt("误触时可降低灵敏度，建议佩戴耳机。", 12, Sub).M(0, 5));
        console.Add(Box(setup, "White", 16, 18, true), 2);
        hitLabel = Txt(latestHit, 13, Sub);
        var tools = GridOf([-1, 0]);
        var count = Txt("", 16, Ink, true);
        tools.Add(Col(count, hitLabel.M(0, 4)));
        tools.Add(Pill("新建规则", () => EditRule(), false, "\uE710"), 1);
        var note = Row(Icon("\uE946", 13, Sub).M(0, 0, 7), Txt("队友能听到口令。最小化后继续监听，退出时关闭。", 12, Sub));
        var rows = new StackPanel();
        void SyncRules()
        {
            count.Text = $"我的规则    {lib.Rules.Count}";
            rows.Children.Clear();
            if (lib.Rules.Count == 0)
                rows.Add(Box(Col(Box(Icon("\uE8F2", 24, Accent), Soft, 18).Size(56, 56).Align(HorizontalAlignment.Center),
                    Txt("试试说「全体起立」", 16, Ink, true).Align(HorizontalAlignment.Center).M(0, 12),
                    Txt("新建规则，为口令绑定音效、切换音色或停止共享。", 13, Sub).M(0, 6))
                    .Align(HorizontalAlignment.Center), "White", 16, 36, true));
            foreach (var r in lib.Rules)
            {
                var line = GridOf([50, -1, 90, 60, 36]);
                var (glyph, color) = r.Action switch
                {
                    SpeechAction.Play => ("\uE8D6", Accent),
                    SpeechAction.ChangeVoice => ("\uE9E9", UI.Colors[6]),
                    SpeechAction.Original => ("\uE720", "#0BA78F"),
                    _ => ("\uE71A", "#DB4863")
                };
                line.Add(Box(Icon(glyph, 16, color), Theme.TintBackground(color), 11).Size(36, 36).Align());
                var details = Col(Txt(r.Phrase, 15, Ink, true), Txt(Describe(r), 12, Sub).M(0, 4));
                line.Add(details.M(0, 0, 12), 1);
                line.Add(Txt(r.Cooldown == 0 ? "不冷却" : "冷却 " + r.Cooldown + " 秒", 12, Sub), 2);
                line.Add(Switch(r.Enabled, enabled => { lib.Rules[lib.Rules.IndexOf(r)] = r with { Enabled = enabled }; RulesChanged(); }).Align(), 3);
                line.Add(IBtn("\uE70F", "编辑规则", () => EditRule(r)), 4);
                rows.Add(Box(line, "White", 14, 14, true).M(0, 0, 0, 10));
            }
        }
        SyncRules();
        syncRules = SyncRules;
        pageGrid.Add(Scroll(Col(console, note.M(3, 10), tools.M(0, 22, 0, 14), rows)), 0, 1);
        return pageGrid;
    }
}

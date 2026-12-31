using VoiceTone = Ripple.Tone;
namespace Ripple;

public partial class Shell
{
    bool? voiceInstalled;
    bool voiceBadge, voiceMasked;
    bool Masked => audio.Muted || (lib.BlockApp ?? lib.Block) && audio.Selected != 0 || (lib.BlockFx ?? lib.Block) && audio.Current != null && !audio.Paused && lib.Route != OutputRoute.Headphones;
    bool VoiceAvailable()
    {
        if (voiceInstalled.HasValue)
            return voiceInstalled.Value;
        var dll = Path.Combine(Devices.Folder, "RippleMic.dll");
        try
        {
            voiceInstalled = File.Exists(dll) && File.ReadAllBytes(dll).AsSpan().IndexOf("RippleVoiceV2\0"u8) >= 0;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
        return voiceInstalled.Value;
    }

    void RefreshVoiceUi()
    {
        if (closing)
            return;
        voiceBadge = audio.Voice != 0;
        StatusUpdate();
        syncNav?.Invoke();
        syncLive?.Invoke();
        if (speech != null || audio.Voice != 0)
            RefreshMeter();
    }

    void EnableVoice(bool enabled)
    {
        if (enabled && (!VoiceAvailable() || micName == "未绑定麦克风"))
        {
            RefreshVoiceUi();
            Info("请在实时变声页面更新并绑定麦克风扩展");
            return;
        }
        audio.SetVoice(enabled ? lib.ToneNow.Pack() : 0, lib.ToneNow.Extra());
        RefreshVoiceUi();
    }

    void ChooseVoice(string name)
    {
        if (!lib.HasVoice(name))
            return;
        lib.Preset = name;
        syncTone?.Invoke();
        if (audio.Voice != 0)
            audio.SetVoice(lib.ToneNow.Pack(), lib.ToneNow.Extra());
        RefreshVoiceUi();
        Save();
    }

    void RequestUpdate()
    {
        string id = Devices.Installed;
        if (id == "")
        {
            Go(Screen.Settings);
            return;
        }
        var message = Txt("更新 RippleMic 需要管理员权限，Windows 音频会短暂中断。请先结束通话和录音。原设备绑定会保留。");
        message.TextWrapping = TextWrapping.Wrap;
        ShowPanel("更新麦克风扩展", Col(message, Row(Pill("取消", Dismiss), Pill("更新扩展", async () =>
        {
            Dismiss();
            StopAll();
            EndRecord(true);
            try
            {
                using var p = Devices.Setup("Update", id)!;
                await p.WaitForExitAsync();
                if (closing)
                    return;
                voiceInstalled = null;
                await RefreshDevices(true);
                if (closing) return;
                Go(Screen.Voice);
                Info(p.ExitCode == 0 && VoiceAvailable() ? "扩展已更新，现在可以启用变声" : "未能更新，请查看 RippleMic 的 setup.log");
            }
            catch (Exception e) { Info(e.Message); }
        }, true).M(8)).Align(HorizontalAlignment.Right).M(0, 20)));
    }

    static Grid Adjust(string name, int min, int max, int value, string unit, Action<int> changed, Action? commit = null) =>
        Adjust(name, min, max, value, unit, changed, out _, commit);

    static Grid Adjust(string name, int min, int max, int value, string unit, Action<int> changed, out Slider control, Action? commit = null)
    {
        var g = GridOf([92, -1, 86]);
        g.Add(Txt(name, 13, Ink, true));
        var slider = g.Add(new Slider { Minimum = min, Maximum = max, Value = value, IsSnapToTickEnabled = true, TickFrequency = 1, Height = 32 }, 1);
        control = slider;
        var label = g.Add(Txt(value + unit, 13, Accent, true).Align(HorizontalAlignment.Right), 2);
        slider.ValueChanged += (_, _) => { label.Text = (int)slider.Value + unit; changed((int)slider.Value); };
        if (commit != null)
        {
            slider.LostMouseCapture += (_, _) => commit();
            slider.KeyUp += (_, _) => commit();
        }
        return g;
    }

    string CopyName()
    {
        var source = lib.VoiceName(lib.Preset);
        if (source.Length > 16)
            source = source[..(char.IsHighSurrogate(source[15]) ? 15 : 16)];
        var used = lib.VoiceChoices().Select(v => v.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var copy = source + " 副本";
        string name = copy;
        for (int i = 2; used.Contains(name); i++)
            name = copy + i;
        return name;
    }

    void NameVoice(bool rename)
    {
        var input = new TextBox
        {
            Text = rename ? lib.VoiceName(lib.Preset) : CopyName(),
            Height = 42,
            MaxLength = 24,
            Padding = new Thickness(8, 2, 8, 2)
        };
        var error = Txt("", 12, "#DB4863");
        void Submit()
        {
            var warning = lib.StoreVoice(input.Text, rename);
            if (warning != null)
            {
                error.Text = warning;
                return;
            }
            Dismiss();
            ChooseVoice(lib.Preset);
            SaveNow();
            Info(rename ? "已更新音色名称，语音规则继续生效" : "已保存到「我的音色」");
        }
        input.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; Submit(); } };
        var note = Txt(rename ? "改名会同步更新语音规则中的名称。" : "保留当前音色，另存一份可独立调节的副本。", 13, Sub);
        ShowPanel(rename ? "重命名音色" : "另存为新音色", Col(note, input.M(0, 14), error.M(0, 5),
            Row(Pill("取消", Dismiss), Pill("保存", Submit, true).M(8)).Align(HorizontalAlignment.Right).M(0, 10)));
        input.Focus();
        input.SelectAll();
    }

    void RemoveVoice(SavedVoice voice)
    {
        var uses = lib.Rules.Where(r => r.Action == SpeechAction.ChangeVoice && r.Target == voice.Id).ToArray();
        if (uses.Length != 0)
        {
            var text = Txt($"「{uses[0].Phrase}」等 {uses.Length} 条语音规则正在使用这个音色，请先修改规则中的目标音色。", 14, Ink);
            text.TextWrapping = TextWrapping.Wrap;
            ShowPanel("音色仍在使用", Col(text, Pill("查看规则", () => { Dismiss(); Go(Screen.Speech); }, true)
                .Align(HorizontalAlignment.Right).M(0, 18)));
            return;
        }
        ShowPanel("删除音色", Col(Txt($"确定删除「{voice.Name}」？此操作无法撤销。"),
            Row(Pill("取消", Dismiss), Pill("确认删除", () =>
            {
                Dismiss();
                if (!lib.DeleteVoice(voice.Id))
                    return;
                audio.SetVoice(0);
                ChooseVoice(lib.Preset);
                SaveNow();
            }, true).M(8)).Align(HorizontalAlignment.Right).M(0, 20)));
    }

    Button VoiceTile(string id, string name, string art, string caption)
    {
        bool selected = id == lib.Preset;
        var face = GridOf([47, -1]);
        var picture = face.Add(ToneArt.Picture(art, 40).Align());
        var label = Txt(name, 14, selected ? Accent : Ink, true);
        face.Add(Col(label, Txt(caption, 11, Sub).M(0, 4))
            .Align(HorizontalAlignment.Stretch), 1);
        var b = Btn(face, () => ChooseVoice(id), selected ? Soft : "White", name);
        b.Tag = (id, label);
        b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        b.BorderBrush = B(selected ? Accent : Line);
        b.BorderThickness = new(selected ? 1.6 : 1);
        b.Padding = new Thickness(12, 0, 8, 0);
        b.Height = 74;
        var scale = new ScaleTransform();
        picture.RenderTransform = scale;
        picture.RenderTransformOrigin = new(.5, .5);
        void Hover(double size)
        {
            if (!lib.Motion)
                return;
            Animate(scale, ScaleTransform.ScaleXProperty, scale.ScaleX, size, 180);
            Animate(scale, ScaleTransform.ScaleYProperty, scale.ScaleY, size, 180);
        }
        b.MouseEnter += (_, _) => Hover(1.12);
        b.MouseLeave += (_, _) => Hover(1);
        return b.M(5, 5, 5, 5);
    }

    FrameworkElement VoiceGallery()
    {
        var group = new StackPanel();
        var tabs = Row();
        var cells = new UniformGrid { Columns = 4, Margin = new Thickness(-5, 5, -5, 0) };
        var content = new Grid();
        bool showingSaved = false;
        void Show(bool saved)
        {
            showingSaved = saved;
            tabs.Children.Clear();
            Button Tab(string text, bool mine)
            {
                bool active = saved == mine;
                var b = Btn(Txt(text, 13, active ? Accent : Sub, active), () => Show(mine), active ? "White" : "Transparent");
                b.Padding = new(14, 6, 14, 6);
                return b;
            }
            tabs.Add(Tab("内置音色", false));
            tabs.Add(Tab($"我的音色   {lib.Voices.Count}", true));
            content.Children.Clear();
            cells.Children.Clear();
            if (saved && lib.Voices.Count == 0)
            {
                var empty = Col(Txt("还没有保存音色", 15, Ink, true).Align(HorizontalAlignment.Center),
                    Txt("调好参数后，点击「另存为」保留一份独立的音色。", 13, Sub).M(0, 8));
                content.Add(Box(empty.Align(HorizontalAlignment.Center), "White", 14, 0, true).M(0, 10)).Height = 144;
                return;
            }
            if (saved)
            {
                foreach (var v in lib.Voices.AsEnumerable().Reverse())
                    cells.Add(VoiceTile(v.Id, v.Name, v.Artwork, "基于" + v.Artwork));
            }
            else
            {
                foreach (var name in VoiceTone.Presets.Keys.Append(VoiceTone.Custom))
                    cells.Add(VoiceTile(name, name, name, ToneArt.Caption(name)));
            }
            content.Add(cells);
        }
        var tools = GridOf([-1, 0]);
        tools.Add(Box(tabs, "#E8EAF4", 12, 3).Align());
        tools.Add(Pill("另存为", () => NameVoice(false), false, "\uE710"), 1);
        group.Add(tools);
        group.Add(content);
        void SyncSelection()
        {
            bool saved = lib.SelectedVoice != null;
            if (showingSaved != saved || saved && cells.Children.Count != lib.Voices.Count)
            {
                Show(saved);
                return;
            }
            foreach (Button tile in cells.Children)
            {
                var (id, label) = ((string, TextBlock))tile.Tag;
                if (saved)
                {
                    label.Text = lib.VoiceName(id);
                    tile.ToolTip = label.Text;
                }
                bool selected = lib.Preset == id;
                tile.Background = B(selected ? Soft : "White");
                tile.BorderBrush = B(selected ? Accent : Line);
                tile.BorderThickness = new(selected ? 1.6 : 1);
                label.Foreground = B(selected ? Accent : Ink);
            }
        }
        Show(lib.SelectedVoice != null);
        syncTone += SyncSelection;
        return group;
    }

    FrameworkElement VoiceEditor()
    {
        var current = lib.ToneNow;
        var panel = GridOf([186, 1, -1]);
        var identity = panel.Add(new Border());
        Button reset = null!;
        void ShowPortrait()
        {
            var saved = lib.SelectedVoice;
            var art = lib.ArtKey;
            string color = ToneArt.ColorFor(art);
            var portrait = new Grid { Height = 100, Width = 150 };
            var halo = Theme.TintBackground(color);
            portrait.Add(Box(new Grid(), halo, 49).Size(98, 98));
            portrait.Add(Box(new Grid(), halo, 6).Size(11, 11).Align(HorizontalAlignment.Left, VerticalAlignment.Top).M(13, 29));
            portrait.Add(Box(new Grid(), halo, 4).Size(8, 8).Align(HorizontalAlignment.Right, VerticalAlignment.Bottom).M(0, 0, 10, 21));
            portrait.Add(ToneArt.Picture(art, 84));
            var title = Txt(lib.VoiceName(lib.Preset), 18, Ink, true);
            title.ToolTip = title.Text;
            title.TextAlignment = TextAlignment.Center;
            var actions = Row();
            reset = Btn(Txt(saved == null ? "恢复默认" : "还原初始值", 12, Accent, true), () =>
            {
                lib.SetTone(lib.InitialTone);
                ChooseVoice(lib.Preset);
            }, Soft, saved == null ? "恢复此音色的默认参数" : "恢复另存时的参数");
            reset.Padding = new(9, 6, 9, 6);
            reset.IsEnabled = lib.ToneNow != lib.InitialTone;
            actions.Add(reset);
            if (saved != null)
            {
                actions.Add(IBtn("\uE70F", "重命名", () => NameVoice(true), Accent, 14));
                actions.Add(IBtn("\uE74D", "删除音色", () => RemoveVoice(saved), "#DB4863", 14));
            }
            identity.Child = Col(portrait, title.M(4, 8, 4, 7), actions.Align(HorizontalAlignment.Center)).Align(HorizontalAlignment.Stretch);
        }
        ShowPortrait();
        bool syncing = false;
        panel.Add(Box(new Grid(), Line, 0).M(0, 9, 0, 9), 1);
        void Edit(VoiceTone next)
        {
            if (syncing)
                return;
            lib.SetTone(next);
            monitorTone = lib.ToneNow;
            reset.IsEnabled = next != lib.InitialTone;
            if (audio.Voice != 0)
                audio.SetVoice(next.Pack(), next.Extra());
            Save();
        }
        var controls = Col(
            Adjust("音高", -9, 9, current.Pitch, " 半音", v => Edit(lib.ToneNow with { Pitch = v }), out var setPitch),
            Adjust("明亮度", -10, 10, current.Color, "", v => Edit(lib.ToneNow with { Color = v }), out var setColor),
            Adjust("机械感", 0, 100, current.Robot, "%", v => Edit(lib.ToneNow with { Robot = v }), out var setRobot),
            Adjust("回声", 0, 100, current.Echo, "%", v => Edit(lib.ToneNow with { Echo = v }), out var setEcho),
            Adjust("人声音量", 0, 150, current.Gain, "%", v => Edit(lib.ToneNow with { Gain = v }), out var setGain));
        var filter = GridOf([92, -1, 0]);
        filter.Add(Txt("对讲机滤波", 13, Ink, true));
        filter.Add(Txt("压缩频宽，突出中频", 12, Sub), 1);
        filter.Add(Switch(current.Radio, v => Edit(lib.ToneNow with { Radio = v }), out var setRadio), 2);
        syncTone += () =>
        {
            syncing = true;
            try
            {
                var tone = lib.ToneNow;
                ShowPortrait();
                setPitch.Value = tone.Pitch;
                setColor.Value = tone.Color;
                setRobot.Value = tone.Robot;
                setEcho.Value = tone.Echo;
                setGain.Value = tone.Gain;
                setRadio(tone.Radio);
            }
            finally { syncing = false; }
        };
        controls.Add(filter.M(0, 6, 0, 4));
        panel.Add(controls.M(24, 0, 19), 2);
        var card = Box(panel, "White", 17, 0, true);
        card.Padding = new(0, 14, 0, 14);
        return card;
    }

    UIElement VoicePage()
    {
        bool available = VoiceAvailable() && Devices.Installed != "";
        var enable = available ? Pill("", () => EnableVoice(audio.Voice == 0), true) :
            Pill(Devices.Installed == "" ? "绑定麦克风" : "更新扩展", RequestUpdate, true);
        var header = Header("实时变声", Pill("精调", Advanced).M(0, 0, 8), enable);
        var dot = Box(new Grid(), Sub, 4).Size(7, 7).M(0, 0, 6);
        var state = Txt("", 12, Sub, true);
        header.Add(Box(Row(dot, state), "White", 14, 7, true).Align().M(126));
        var note = Txt("", 12, Sub);
        void SyncStatus()
        {
            bool on = audio.Voice != 0, blocked = voiceMasked = Masked;
            if (available)
                ((TextBlock)enable.Content).Text = on ? "恢复原声" : "启用变声";
            state.Text = !available ? "需更新扩展" : blocked ? "人声已屏蔽" : on ? "变声中" : "原声";
            dot.Background = state.Foreground = B(on && !blocked ? "#0BA78F" : Sub);
            note.Text = audio.Muted ? "软件静音开启，需手动解除。" : blocked ? "发送时已屏蔽人声，停止共享和音效后恢复。" :
                "调节后自动保存，耳返实时跟随当前音色。";
        }
        SyncStatus();
        syncLive += SyncStatus;
        var editor = VoiceEditor();
        var foot = GridOf([-1, 0]);
        foot.Add(note);
        foot.Add(Row(Icon("\uE720", 13, Sub).M(0, 0, 6), DeviceLabel(12, Sub, shorten: true)), 1);
        var container = GridOf(null, [65, -1]);
        container.Add(header);
        container.Add(Scroll(Col(EarControls(true), editor, foot.M(4, 8, 4, 12), VoiceGallery())), 0, 1);
        return container;
    }
}

namespace Ripple;

public partial class Shell
{
    async Task DevicePanelCases(Action<bool,string> check)
    {
        await RefreshDevices();
        var previous = devices!;
        var stored = lib.Output;
        var originalMicName = micName;
        var times = new List<double>();
        for (int i = 0; i < 9; i++)
        {
            Go(Screen.Dashboard);
            Root.UpdateLayout();
            await Task.Delay(370);
            var timer = Stopwatch.StartNew();
            Go(Screen.Settings);
            Root.UpdateLayout();
            times.Add(timer.Elapsed.TotalMilliseconds);
            await Task.Delay(370);
        }
        check(times.All(v => v < 250), $"settings creation + layout ms: {string.Join(", ",times.Select(v=>v.ToString("F1")))}");
        var root = Surface.Children[0];
        ComboBox Picker(string tag) => FindVisual<ComboBox>(Surface).Single(b => Equals(b.Tag, tag));
        var input = Picker("InputDevices");
        var output = Picker("OutputDevices");
        var old = new Device("","default");
        var speaker = new Device("speaker","speaker");
        var mic = new Device("capture","input");
        lib.Output = speaker.Id;
        ApplyDevices(new([mic], [old,speaker], mic.Id));
        check(!input.IsEnabled && Equals(input.SelectedItem, mic) && Equals(output.SelectedItem, speaker), "bound mic and stored output selected");
        ApplyDevices(new([], [old], mic.Id));
        check(input.SelectedItem == null && Equals(output.SelectedItem, old) && lib.Output == speaker.Id,
            "disconnect preserves previous output preference");
        ApplyDevices(new([mic], [old,speaker], mic.Id));
        check(Equals(output.SelectedItem, speaker) && Surface.Children[0] == root && output == Picker("OutputDevices"),
            "reconnect refreshes controls without remounting preferences");
        output.SelectedItem = old;
        check(lib.Output == "", "explicit user selection updates output");
        lib.Output = stored;
        ApplyDevices(previous);
        micName = originalMicName;
    }

    async Task ThemeCases(Action<bool,string> check, Func<string,Task> snap)
    {
        Toast.Visibility = Visibility.Collapsed;
        var saved = (lib.Appearance, lib.Palette, lib.Motion);
        lib.Motion = false;
        Go(Screen.Settings);
        var colors = new Dictionary<string,HashSet<Color>>();
        foreach (string mode in new[]{"浅色","深色"})
        {
            lib.Appearance = mode;
            Restyle();
            foreach (var scheme in Theme.Schemes)
            {
                Root.UpdateLayout();
                var choice = FindVisual<Button>(Surface).Single(b =>
                    System.Windows.Automation.AutomationProperties.GetName(b) == scheme.Name);
                choice.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Root.UpdateLayout();
                var palette = scheme.For(mode=="深色");
                Color ColorOf(Brush brush) => ((SolidColorBrush)brush).Color;
                check(Theme.Current==scheme && ColorOf(Root.Background)==Theme.C(palette.Canvas)
                    && ColorOf(((Border)Player.Parent).Background)==Theme.C(palette.Player)
                    && ColorOf(((Border)Root.Children[0]).Background)==Theme.C(palette.Rail)
                    && FindVisual<Border>(Surface).Any(b=>b.Background==B("White") && ColorOf(b.Background)==Theme.C(palette.Panel)),
                    $"theme changes canvas, sidebar, cards and player: {mode} {scheme.Name}");
                foreach(string key in new[]{"Canvas","NavigationSurface","Panel","PlayerSurface","Form","Track","Stroke","Ink","Muted"})
                {
                    if (!colors.ContainsKey(key)) colors[key] = new();
                    colors[key].Add(ColorOf((Brush)Resources[key]));
                }
                if (scheme.Name is "蜜桃橙" or "松石绿")
                    await snap($"palette-{(mode=="浅色"?"light":"dark")}-{(scheme.Name=="蜜桃橙"?"peach":"teal")}");
            }
        }
        check(colors.Values.All(set=>set.Count==12), "all twelve theme combinations have distinct surfaces and text");
        (lib.Appearance, lib.Palette, lib.Motion) = saved;
        Restyle();
    }

    async Task PanelCases(string temp, Action<bool, string> check, Func<string, Task> snap)
    {
        void Click(Button b) => b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Button ActionButton(DependencyObject parent, string label) =>
            FindVisual<Button>(parent).First(b => FindVisual<TextBlock>(b).Any(t => t.Text == label));

        lib.Preset = "机器人";
        lib.Appearance = "浅色";
        lib.Rules.Clear();
        lib.Motion = true;
        voiceInstalled = true;
        Width = MinWidth;
        Height = MinHeight;
        Restyle();
        Go(Screen.Voice);
        var savedRoute = lib.Route;
        foreach (var (route, label, stored) in new[] {
            (OutputRoute.Headphones, "仅自己", "仅耳机"),
            (OutputRoute.Microphone, "仅队友", "仅麦克风"),
            (OutputRoute.Both, "自己和队友", "双路") })
        {
            SetAudience(route);
            Root.UpdateLayout();
            check(modeLabel.Text == "音效 · " + label && lib.Mode == stored && modeLabel.ActualWidth > 0,
                $"audience label {label} matches existing route {stored}");
        }
        SetAudience(savedRoute);
        await snap("studio-light");
        check(ribbon == null && FindVisual<Slider>(Surface).Count(s=>!Equals(s.Tag,"ReturnVolume")) == 5, "all preset parameters can be edited without a sharing banner");
        var voiceRoot = Surface.Children[0];
        var voiceScroll = ((Grid)voiceRoot).Children.OfType<ScrollViewer>().Single();
        voiceScroll.ScrollToBottom();
        Root.UpdateLayout();
        double offset = voiceScroll.VerticalOffset;
        var lowTile = ActionButton(Surface, "低沉");
        var earSlider = FindVisual<Slider>(Surface).Single(x=>Equals(x.Tag,"ReturnVolume"));
        var pitchBefore = FindVisual<Slider>(Surface).First(x=>x.Tag==null);
        Click(lowTile);
        Root.UpdateLayout();
        check(lib.Preset=="低沉" && pitchBefore == FindVisual<Slider>(Surface).First(x=>x.Tag==null) && lib.ToneNow.Pitch==pitchBefore.Value,
            "voice selection updates editor parameters");
        check(offset>0 && voiceRoot==Surface.Children[0] && voiceScroll.VerticalOffset==offset &&
            lowTile==ActionButton(Surface,"低沉") && earSlider.IsLoaded, "voice selection preserves scrolled page, ear slider and tiles");
        Click(ActionButton(Surface,"机器人"));
        Root.UpdateLayout();
        voiceScroll.ScrollToTop();
        var previous = lib.ToneNow;
        var pitch = FindVisual<Slider>(Surface).First(s=>!Equals(s.Tag,"ReturnVolume"));
        pitch.Value = -3;
        check(lib.ToneNow.Pitch == -3 && Ripple.Tone.Presets["机器人"] == previous, "editing a preset preserves its factory defaults");
        Click(ActionButton(Surface, "另存为"));
        Root.UpdateLayout();
        FindVisual<TextBox>(Overlay).Single().Text = "低频机器人";
        Click(ActionButton(Overlay, "保存"));
        Root.UpdateLayout();
        string id = lib.Preset;
        check(lib.Voices.Count == 1 && lib.ToneNow.Pitch == -3 && id != "机器人", "save as creates an independent voice");
        lib.SetTone(lib.ToneNow with { Pitch = -6, Color = 4, Radio = true });
        var rule = new SpeechRule("变成机器人", SpeechAction.ChangeVoice, id);
        lib.Rules.Add(rule);
        var frozen = lib.Snapshot();
        check(lib.StoreVoice("回声", true) != null && lib.StoreVoice("  ", true) != null, "reject duplicate and empty voice names");
        check(lib.StoreVoice("夜间电台", true) == null && Describe(rule).Contains("夜间电台") && lib.Preset == id, "rename keeps speech rule binding");
        check(!lib.DeleteVoice(id) && frozen.Voices.Single().Name == "低频机器人", "prevent dangling rules and snapshot aliasing");
        var path = Path.Combine(temp, "voices.json");
        lib.Save(path);
        var loaded = Library.Load(path);
        check(loaded.Preset == id && loaded.ToneNow.Pitch == -6 && loaded.ToneNow.Radio && loaded.VoiceName(id) == "夜间电台", "restore selected voice, name and independent adjustments");
        check(loaded.InitialTone.Pitch == -3 && loaded.VoiceChanges["机器人"].Pitch == -3, "saved voice has its own reset point");
        Toast.Visibility = Visibility.Collapsed;
        lib.Appearance = "深色";
        Width = 1152;
        Height = 772;
        Restyle();
        Go(Screen.Voice);
        await snap("studio-saved");
        Click(ActionButton(Surface, "还原初始值"));
        check(lib.ToneNow.Pitch == -3 && !lib.ToneNow.Radio, "reset saved voice");
        ChooseVoice("机器人");
        Root.UpdateLayout();
        Click(ActionButton(Surface, "恢复默认"));
        check(lib.ToneNow == previous && lib.Voices.Count == 1, "restore built-in preset independently");
        await snap("studio-dark");
        Width = MinWidth;
        Height = MinHeight;
        lib.Rules.Add(new("恢复原声", SpeechAction.Original));
        Go(Screen.Speech);
        await snap("commands-dark");
        var dots = FindVisual<System.Windows.Shapes.Ellipse>(Nav).ToArray();
        check(dots.Length == 3, "navigation has three activity indicators");
        foreach (var dot in dots) dot.Visibility = Visibility.Visible;
        await snap("nav-indicators");
        foreach (var dot in dots)
        {
            var parent = (Grid)dot.Parent;
            var bounds = dot.TransformToAncestor(parent).TransformBounds(new Rect(dot.RenderSize));
            check(bounds.Width >= 7 && Math.Abs(bounds.Width - bounds.Height) < .1 &&
                parent.ActualWidth - bounds.Right >= 5 && bounds.Top >= 0 && bounds.Bottom <= parent.ActualHeight,
                "navigation indicator is round with right clearance");
        }
        syncNav?.Invoke();
        check(ribbon == null && meters.Count == 1, "speech panel owns a microphone meter without a sharing banner");
        var speechRoot=Surface.Children[0];
        var meter=meters[0].bar;
        Click(ActionButton(Surface,"测试模式"));
        Root.UpdateLayout();
        Click(ActionButton(Surface,"退出测试"));
        RulesChanged();
        check(!dryRun && Surface.Children[0]==speechRoot && meters.Count==1 && meters[0].bar==meter,
            "speech mode and rule refresh retain page and meter");
        EditRule(rule);
        Root.UpdateLayout();
        check(FindVisual<ComboBox>(Overlay).Any(b => b.SelectedItem is VoiceChoice c && c.Id == id), "rule editor restores named voice by ID");
        Dismiss();
        lib.Rules.Clear();
        check(lib.DeleteVoice(id) && !lib.HasVoice(id), "remove unbound saved voice");
        lib.Appearance = "浅色";
        Restyle();
        Go(Screen.Speech);
        await snap("commands-light");
        var dry=new SpeechRule("测试音色",SpeechAction.ChangeVoice,"深渊",Aliases:"测试变声",Sensitivity:73);
        lib.Rules.Add(dry);
        dryRun=true;
        ExecuteRule(dry);
        check(audio.Voice==0 && history.Last().Contains("仅测试"),"dry run never changes the active voice");
        dryRun=false;
        lib.Rules.Clear();
        var advanced=new Ripple.Tone(Low:-12,Mid:3,High:12,Gate:60,Compress:75,Room:85,Clean:70,Mix:0);
        using(var dsp=new MonitorDsp())
        {
            float[] samples=Enumerable.Repeat(.2f,4800).ToArray();
            dsp.Apply(samples,samples.Length,advanced.Pack(),advanced.Extra());
            check(Math.Abs(samples[^1]-.2f)<.001,"zero wet mix keeps original voice");
            advanced=advanced with {Mix=100};
            dsp.Apply(samples,samples.Length,advanced.Pack(),advanced.Extra());
            check(samples.All(x=>float.IsFinite(x)&&Math.Abs(x)<=1)&&Math.Abs(samples[^1]-.2f)>.01,"advanced DSP modifies signal, finite bounded output");
        }
        HotkeyPanel();Root.UpdateLayout();
        TextBox KeyInput(object tag) => FindVisual<TextBox>(Overlay).Single(b=>Equals(b.Tag,tag));
        check(Commands().Keys.All(n=>KeyInput(n).IsReadOnly && !KeyInput("scope:"+n).IsReadOnly)
            && KeyInput("panic").Text==lib.Panic && KeyInput("ptt").Text==lib.Ptt,"unified action scopes, panic and PTT");
        KeyInput("ptt").Text="T";
        KeyInput("停止共享").Text="T";
        Click(ActionButton(Overlay,"保存"));
        check(dialog && lib.Ptt!="T","cross-section conflict leaves bindings unchanged");
        Dismiss();
        Go(Screen.Dashboard);
        Root.UpdateLayout();
        Button SpeechToggle() => FindVisual<Button>(Surface).Single(b=>System.Windows.Automation.AutomationProperties.GetName(b)=="语音触发");
        check(!SpeechToggle().IsEnabled && FindVisual<TextBlock>(Surface).Any(t=>t.Text=="还没有口令"),"dashboard explains empty rules and disables listening");
        ShowRestoreWarnings(new LibraryBackup.Result(lib, false, 0));
        check(!dialog, "available output does not prompt");
        ShowRestoreWarnings(new LibraryBackup.Result(lib, true, 0));
        Root.UpdateLayout();
        check(dialog && FindVisual<TextBlock>(Overlay).Any(t=>t.Text.Contains("原监听设备不可用")),
            "missing device presents explicit output reselection prompt");
        Dismiss();
        PreviewDiagnostic();
        Root.UpdateLayout();
        check(FindVisual<TextBox>(Overlay).Single().IsReadOnly && ActionButton(Overlay, "保存 JSON").IsVisible,
            "read-only diagnostic preview before export");
        Dismiss();
        var hotSwitch = FindVisual<Button>(Surface).Single(b=>System.Windows.Automation.AutomationProperties.GetName(b)=="音效热键");
        var dummy = new Clip { Name="提示音", File=Path.Combine(temp,"hotkey-fixture.wav") };
        var previousLast = last;
        var other = new Clip { Name="后一条", File=Path.Combine(temp,"other-hotkey.wav") };
        lib.Clips.Insert(0,dummy);
        lib.Clips.Add(other);
        last=dummy;
        int hotId=100+lib.Clips.IndexOf(dummy);
        var setup=ActionButton(Surface,"设置热键");
        Click(setup);
        Root.UpdateLayout();
        check(FindVisual<TextBox>(Overlay).First(b=>b.Tag is Clip c && c.Hotkey=="").Tag==dummy,"recent clip first among unassigned");
        KeyInput(dummy).Text="Ctrl+Shift+F23";
        KeyInput("停止音效").Text="Ctrl+F9";
        KeyInput("scope:停止音效").Text="game.exe";
        await snap("hotkey-overview");
        KeyInput("停止音效").Text="";
        KeyInput("scope:停止音效").Text="";
        KeyInput("search").Text="F23";
        Root.UpdateLayout();
        check(KeyInput(dummy).Text=="Ctrl+Shift+F23" && FindVisual<TextBox>(Overlay).Count(b=>b.Tag is Clip)==1,"filter preserves edited bindings");
        Click(ActionButton(Overlay,"保存"));
        check(!dialog && dummy.Hotkey=="Ctrl+Shift+F23" && bindings.ContainsKey(hotId),"dashboard key editor saves and registers");
        dummy.Hotkey="";
        RegisterKeys();
        dummy.Hotkey="Ctrl+Shift+F23";
        RegisterKeys();
        int activeKeys = bindings.Keys.Count(id=>id>=100);
        check(bindings.ContainsKey(hotId) && FindVisual<TextBlock>(Surface).Any(t=>t.Text.StartsWith($"{activeKeys} 个热键已生效")),
            "registration after dashboard creation refreshes count without navigation");
        dummy.Hotkey="";
        Click(hotSwitch);
        check(!lib.ClipHotkeys && TryChangeKey(dummy,"Ctrl+Shift+F23") && !bindings.ContainsKey(hotId),"assign clip key while disabled without registering it");
        Click(hotSwitch);
        check(lib.ClipHotkeys && bindings.ContainsKey(hotId),"enable registered clip hotkey");
        Click(hotSwitch);
        check(!bindings.ContainsKey(hotId) && dummy.Hotkey=="Ctrl+Shift+F23","disable releases clip key without losing binding");
        last=other;
        Click(setup);
        Root.UpdateLayout();
        var orderedKeys=FindVisual<TextBox>(Overlay).Where(b=>b.Tag is Clip).ToArray();
        check(orderedKeys.First().Tag==dummy && orderedKeys.First(b=>b.Text=="").Tag==other,
            "disabled keys remain visible above most recent unassigned clip");
        KeyInput(dummy).Text="";
        Dismiss();
        check(dummy.Hotkey=="Ctrl+Shift+F23","dismiss discards changes");
        Go(Screen.Settings);
        Root.UpdateLayout();
        Click(ActionButton(Surface,"设置热键"));
        Root.UpdateLayout();
        check(KeyInput(dummy).Text==dummy.Hotkey && KeyInput("panic").Text==lib.Panic,"preferences uses the same editor");
        Dismiss();
        var toggled = new KeyDraft(lib) { ActionsOn = false };
        toggled.Actions["软件静音"] = new("Ctrl+Shift+F22", "game.exe", true);
        check(SaveKeys(toggled)==null && !lib.Snapshot().ActionHotkeys && !bindings.Keys.Any(id=>id>=2 && id<100),
            "action switch persists without registering disabled bindings");
        toggled.ActionsOn = true;
        check(SaveKeys(toggled)==null && bindings.Keys.Any(id=>id>=2 && id<100),"reactivate scoped action");
        lib.Actions.Remove("软件静音");
        RegisterKeys();
        lib.MiniSmall=true;
        TogglePin(other);
        mini?.UpdateLayout();
        check(other.Pinned && mini!=null && !lib.MiniSmall && FindVisual<Button>(mini).First(b=>b.Tag is Clip).Tag==other,
            "pin opens expanded floating hotbar");
        Go(Screen.Mixer);
        Root.UpdateLayout();
        var barWindow = mini!;
        var oldVolume = lib.Send;
        barSend!.Value = .43;
        check(Math.Abs(pageSend!.Value-.43)<.001 && Math.Abs(lib.Send-.43)<.001,"hotbar synchronizes mixer");
        pageSend.Value=oldVolume;
        check(Math.Abs(barSend.Value-oldVolume)<.001,"mixer synchronizes hotbar");
        Button BarTool(string tip) => FindVisual<Button>(barWindow).Single(b=>Equals(b.ToolTip,tip));
        Click(BarTool("折叠"));
        barWindow.UpdateLayout();
        check(lib.MiniSmall && !barSend.IsVisible && mini==barWindow,"compact mode keeps floating window");
        barWindow.Left=SystemParameters.WorkArea.Left+5;
        barWindow.Top=SystemParameters.WorkArea.Bottom-110;
        Click(BarTool("展开"));
        Click(BarTool("浮窗设置"));
        barWindow.UpdateLayout();
        await Task.Delay(100);
        check(barWindow.Top+barWindow.ActualHeight<=SystemParameters.WorkArea.Bottom+1,"expand above work area bottom");
        check(barSend.IsVisible && FindVisual<Slider>(barWindow).Count(s=>s.IsVisible)==2,"expand and access opacity");
        TogglePin(other);
        check(!other.Pinned && mini!=null,"unpin refreshes open bar");
        mini?.Close();
        lib.Clips.Remove(other);
        lib.Clips.Remove(dummy);
        var barSamples = new[] { "出发提示", "夏日海风 · 剪辑", "Midnight Drive — Instrumental Mix", "星际穿梭", "倒计时", "背景氛围 · 雨夜", "胜利欢呼", "相机快门" }
            .Select((n,i)=>new Clip { Name=n, Pinned=i<2, Hotkey=i<2?"F"+(i+1):"", Duration=3+i*12,
                Symbol=new[]{"mic","music","music","plane","game","cloud","like","camera"}[i],
                Cover=i==1 ? Path.GetFullPath("docs/assets/icon-1024.png") : "" }).ToList();
        var themeBefore=lib.Palette;
        var modeBefore=lib.Appearance;
        lib.Clips.AddRange(barSamples);
        lib.Palette="海湾蓝";
        foreach(var mode in new[]{"深色","浅色"})
        {
            lib.Appearance=mode;
            Restyle();
            Hotbar();
            await Task.Delay(150);
            mini!.UpdateLayout();
            var root=(FrameworkElement)mini.Content;
            var shot=new RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,PixelFormats.Pbgra32);
            shot.Render(root);
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(shot));
            using var output=File.Create(Path.Combine(Path.GetDirectoryName(temp)!,mode=="深色"?"hotbar-dark.png":"hotbar-light.png"));
            encoder.Save(output);
            mini.Close();
        }
        lib.Clips.RemoveAll(barSamples.Contains);
        lib.Palette=themeBefore;
        lib.Appearance=modeBefore;
        Restyle();
        last=previousLast;
        Go(Screen.Dashboard);
        Root.UpdateLayout();
        hotSwitch=FindVisual<Button>(Surface).Single(b=>System.Windows.Automation.AutomationProperties.GetName(b)=="音效热键");
        Click(hotSwitch);
        Click(ActionButton(Surface,"新建口令"));
        Root.UpdateLayout();
        check(FindVisual<TextBox>(Overlay).Any(),"dashboard creates first rule directly");
        Dismiss();
        lib.Rules.Add(dry);
        lib.Appearance="深色";
        Restyle();
        Go(Screen.Dashboard);
        Root.UpdateLayout();
        Toast.Visibility = Visibility.Collapsed;
        await snap("dashboard-speech-dark");
        HotkeyPanel();
        Root.UpdateLayout();
        await snap("hotkey-dark");
        Dismiss();
        var voiceToggle=FindVisual<Button>(Surface).Single(b=>System.Windows.Automation.AutomationProperties.GetName(b)=="通话变声");
        check(Math.Abs(voiceToggle.TranslatePoint(new(),Surface).Y-SpeechToggle().TranslatePoint(new(),Surface).Y)<1,"dashboard switches align");
        check(SpeechToggle().IsEnabled==(micName!="未绑定麦克风") && ActionButton(Surface,"管理口令").IsVisible,"dashboard handles microphone availability and configured rules");
        lib.Rules.Clear();
        lib.Appearance="浅色";
        Restyle();
        Go(Screen.Dashboard);
        Root.UpdateLayout();
        var dashboard=Surface.Children[0];
        var picker=FindVisual<ComboBox>(Surface).Single();
        picker.SelectedItem=picker.Items.Cast<VoiceChoice>().First(v=>v.Id=="空灵");
        Root.UpdateLayout();
        check(lib.Preset=="空灵" && picker==FindVisual<ComboBox>(Surface).Single() && Surface.Children[0]==dashboard && meters.Count==4,
            "dashboard preset changes keep selector and meters");
        ChooseVoice("机器人");
        check(picker.SelectedItem is VoiceChoice { Id:"机器人" }, "external preset updates dashboard selector");
        Go(Screen.Mixer);
        var mixer=Surface.Children[0];
        var banner=ribbon;
        ShareChanged();
        ShareChanged();
        check(Surface.Children[0]==mixer && ribbon==banner && meters.Count==1,"sharing retains banner and meter");
        Go(Screen.Library);
        Root.UpdateLayout();
        var home=Surface.Children[0];
        var input=search;
        Click(ActionButton(Surface,"星标音效"));
        Root.UpdateLayout();
        Click(ActionButton(Surface,"全部音效"));
        check(Surface.Children[0]==home && search==input && filter=="全部音效","library filters retain search and page");
        var oldGroups = lib.Groups.ToList();
        var oldClips = lib.Clips;
        var firstClip = new Clip { File=Path.Combine(temp,"one.wav"), Group="我的音效", Name="提示音", Duration=2 };
        var hiddenClip = new Clip { File=Path.Combine(temp,"two.wav"), Group="录音与创作", Name="录音片段", Duration=4 };
        var thirdClip = new Clip { File=Path.Combine(temp,"three.wav"), Group="我的音效", Name="出发提示", Duration=3 };
        lib.Clips=[firstClip,hiddenClip,thirdClip];
        lib.Groups=[];
        Go(Screen.Library);
        Root.UpdateLayout();
        Button Plus() => FindVisual<Button>(Surface).Single(b=>Equals(b.ToolTip,"新建分组"));
        Click(Plus());
        Root.UpdateLayout();
        var newName = FindVisual<TextBox>(Overlay).Single();
        newName.Text="我的音效";
        Click(ActionButton(Overlay,"创建"));
        check(dialog,"duplicate group rejected");
        newName.Text="游戏";
        Click(ActionButton(Overlay,"创建"));
        Root.UpdateLayout();
        var groupFile=Path.Combine(temp,"tabs.json");
        lib.Snapshot().Save(groupFile);
        check(groupFilter=="游戏" && !Filtered().Any() && Library.RecoverLocal(groupFile).Groups.Contains("游戏"),"empty group survives restart");
        Click(ActionButton(Surface,"我的音效"));
        Root.UpdateLayout();
        check(Filtered().Count()==2 && PlaceClip(firstClip,thirdClip,true) && lib.Clips.SequenceEqual([thirdClip,hiddenClip,firstClip]),"drag after keeps hidden group slots");
        check(PlaceClip(firstClip,thirdClip,false) && lib.Clips.SequenceEqual([firstClip,hiddenClip,thirdClip]),"drag before target");
        MoveToGroup(thirdClip,"游戏");
        Root.UpdateLayout();
        check(Filtered().Single()==firstClip && thirdClip.Group=="游戏","move to group updates current filter");
        Click(ActionButton(Surface,"最近播放"));
        Root.UpdateLayout();
        check(groupFilter==null && !PlaceClip(firstClip,hiddenClip,true),"recent tab preserves chronological order");
        Click(ActionButton(Surface,"全部音效"));
        Root.UpdateLayout();
        Toast.Visibility=Visibility.Collapsed;
        await snap("library-tabs");
        check(PlaceGroup("游戏","我的音效",false) && lib.Groups.IndexOf("游戏")+1==lib.Groups.IndexOf("我的音效")
            && PlaceGroup("我的音效","游戏",false),"reorder group tabs without changing clip order");
        lib.Snapshot().Save(groupFile);
        check(Library.RecoverLocal(groupFile).Groups.SequenceEqual(lib.Groups) &&
            lib.Clips.SequenceEqual([firstClip,hiddenClip,thirdClip]),"group order survives reload independently");
        SelectGroup("游戏");
        Root.UpdateLayout();
        var deletedFixture = new TrashEntry(new Clip { Group="游戏", Name="已移除" },DateTime.UtcNow,0,null);
        lib.Trash.Add(deletedFixture);
        thirdClip.Star=true;
        thirdClip.Hotkey="Ctrl+F21";
        async Task GroupMenuAction(string groupName, int index)
        {
            Root.UpdateLayout();
            var menu=ActionButton(Surface,groupName).ContextMenu!;
            menu.Items.OfType<MenuItem>().ElementAt(index).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            await Dispatcher.InvokeAsync(()=>Root.UpdateLayout(),DispatcherPriority.Background);
        }
        check(ActionButton(Surface,"我的音效").ContextMenu==null,"default group protected");
        await GroupMenuAction("游戏",0);
        var renameBox=FindVisual<TextBox>(Overlay).Single();
        renameBox.Text="我的音效";
        Click(ActionButton(Overlay,"保存"));
        check(dialog && thirdClip.Group=="游戏","reject conflicting group rename");
        renameBox.Text="开黑";
        Click(ActionButton(Overlay,"保存"));
        check(groupFilter=="开黑" && thirdClip.Group=="开黑" && deletedFixture.Clip.Group=="开黑"
            && !lib.Groups.Contains("游戏"),"rename follows selected group including trash metadata");
        await GroupMenuAction("开黑",1);
        Click(ActionButton(Overlay,"取消"));
        check(lib.Groups.Contains("开黑"),"cancel group deletion");
        await GroupMenuAction("开黑",1);
        Click(ActionButton(Overlay,"删除分组"));
        check(groupFilter=="我的音效" && !lib.GroupNames().Contains("开黑") && thirdClip.Group=="我的音效"
            && deletedFixture.Clip.Group=="我的音效" && lib.Trash.Contains(deletedFixture) && thirdClip.Star
            && thirdClip.Hotkey=="Ctrl+F21" && Filtered().Contains(thirdClip),"delete only group and rehome clips");
        lib.Trash.Remove(deletedFixture);
        lib.Groups.AddRange(Enumerable.Range(1,16).Select(i=>"分组 "+i));
        SelectGroup("分组 16");
        Root.UpdateLayout();
        await Task.Delay(200);
        Root.UpdateLayout();
        var lastTab=ActionButton(Surface,"分组 16");
        double rightEdge=lastTab.TranslatePoint(new(lastTab.ActualWidth,0),Surface).X;
        check(rightEdge<=Plus().TranslatePoint(new(),Surface).X+1 && rightEdge>lastTab.ActualWidth && Plus().IsVisible,"selected overflow tab visible next to fixed plus");
        await ImportAsync([Path.GetFullPath("tests/fixtures/album-cover.mp3")]);
        check(groupFilter=="分组 16" && Filtered().Single().Group=="分组 16","import into selected group");
        lib.Clips=oldClips;
        lib.Groups=oldGroups;
        OpenLibrary();
        RegisterKeys();
        float originalVolume = lib.ReturnVolume;
        float originalSend = lib.Send, originalMonitor = lib.Monitor;
        Toast.Visibility = Visibility.Collapsed;
        foreach(var screen in new[]{Screen.Voice,Screen.Dashboard})
        {
            Go(screen);
            Root.UpdateLayout();
            await snap(screen == Screen.Voice ? "ear-voice" : "ear-dashboard");
            var slider=FindVisual<Slider>(Surface).Single(s=>Equals(s.Tag,"ReturnVolume"));
            var button=FindVisual<Button>(Surface).Single(b=>Equals(b.Tag,"VoiceReturn"));
            check(ear==null && button.IsVisible && slider.ActualWidth>130 && slider.IsMoveToPointEnabled,
                $"{screen} ear switch defaults off, slider width {slider.ActualWidth:F0}");
            check(!FindVisual<TextBlock>(Surface).Any(t=>t.Text.Contains("3 秒")||t.Text=="人声与常用音效"),"no timed voice preview or old action group");
            foreach(var percent in new[]{0,50,100})
            {
                slider.Value=percent;
                check(lib.ReturnVolume==percent/100f && lib.Send==originalSend && lib.Monitor==originalMonitor,
                    $"{screen} independent monitor level {percent}%");
            }
            slider.Value=originalVolume*100;
        }
        if (Environment.GetEnvironmentVariable("RIPPLE_TEST_EAR") == "1")
        {
            lib.ReturnVolume=0;
            Button EarButton() => FindVisual<Button>(Surface).Single(b=>Equals(b.Tag,"VoiceReturn"));
            try
            {
                Click(EarButton());
                for(int i=0;i<100 && Volatile.Read(ref returnedFrames)<12000;i++) await Task.Delay(50);
                check(ear!=null && returnedFrames>=12000 && !dialog && !audio.Connected && audio.Voice==0,
                    $"local only DSP monitor, {returnedFrames} frames at zero output");
                Go(Screen.Voice);
                Root.UpdateLayout();
                Click(EarButton());
                await Task.Delay(230);
                int frames=Volatile.Read(ref returnedFrames);
                await Task.Delay(120);
                check(ear==null && Volatile.Read(ref returnedFrames)==frames,"switch off across tabs stops microphone read");
                Click(EarButton());
                StopAll();
                check(ear==null,"panic stops monitor");
            }
            finally {StopReturn();lib.ReturnVolume=originalVolume;}
        }
        Advanced();Root.UpdateLayout();
        check(FindVisual<Slider>(Overlay).Count()==8,"advanced voice settings");
        Dismiss();
        await ClipPreviewCases(temp, check, snap);
        await ThemeCases(check, snap);
        await DevicePanelCases(check);
        await RestorePanelCases(temp, check);
    }
}

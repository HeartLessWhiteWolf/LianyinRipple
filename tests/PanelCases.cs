namespace Ripple;

public partial class Shell
{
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
        ActionPanel();Root.UpdateLayout();
        check(FindVisual<TextBox>(Overlay).Count()>=16,"action key settings include foreground scopes");
        Dismiss();
        Go(Screen.Dashboard);
        Root.UpdateLayout();
        Button SpeechToggle() => FindVisual<Button>(Surface).Single(b=>System.Windows.Automation.AutomationProperties.GetName(b)=="语音触发");
        check(!SpeechToggle().IsEnabled && FindVisual<TextBlock>(Surface).Any(t=>t.Text=="还没有口令"),"dashboard explains empty rules and disables listening");
        var hotSwitch = FindVisual<Button>(Surface).Single(b=>System.Windows.Automation.AutomationProperties.GetName(b)=="音效热键");
        var dummy = new Clip { File=Path.Combine(temp,"hotkey-fixture.wav") };
        lib.Clips.Add(dummy);
        int hotId=99+lib.Clips.Count;
        var setup=ActionButton(Surface,"设置热键");
        Click(setup);
        Root.UpdateLayout();
        check(FindVisual<ComboBox>(Overlay).Single().SelectedItem==dummy,"dashboard shortcut opens clip hotkey editor");
        FindVisual<TextBox>(Overlay).Single().Text="Ctrl+Shift+F23";
        Click(ActionButton(Overlay,"保存"));
        check(!dialog && dummy.Hotkey=="Ctrl+Shift+F23" && bindings.ContainsKey(hotId),"dashboard key editor saves and registers");
        dummy.Hotkey="";
        RegisterKeys();
        dummy.Hotkey="Ctrl+Shift+F23";
        RegisterKeys();
        int activeKeys = lib.Clips.Count(c => c.Hotkey != "");
        check(bindings.ContainsKey(hotId) && FindVisual<TextBlock>(Surface).Any(t=>t.Text.StartsWith($"{activeKeys} 个热键已生效")),
            "registration after dashboard creation refreshes count without navigation");
        dummy.Hotkey="";
        Click(hotSwitch);
        check(!lib.ClipHotkeys && TryChangeKey(dummy,"Ctrl+Shift+F23") && !bindings.ContainsKey(hotId),"assign clip key while disabled without registering it");
        Click(hotSwitch);
        check(lib.ClipHotkeys && bindings.ContainsKey(hotId),"enable registered clip hotkey");
        Click(hotSwitch);
        check(!bindings.ContainsKey(hotId) && dummy.Hotkey=="Ctrl+Shift+F23","disable releases clip key without losing binding");
        lib.Clips.Remove(dummy);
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
    }
}

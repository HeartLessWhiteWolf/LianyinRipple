namespace Ripple;
public partial class Shell {
 public async Task Verify(string dir){
  string log=Path.Combine(dir,"ui.log");File.WriteAllText(log,"");void Log(string m)=>File.AppendAllText(log,m+"\n");
  void Require(bool ok,string name){if(!ok)throw new Exception("FAIL "+name);Log("PASS "+name);}
  async Task Snap(string name){
   await Task.Delay(550);Root.UpdateLayout();
   var b=new RenderTargetBitmap((int)Root.ActualWidth,(int)Root.ActualHeight,96,96,PixelFormats.Pbgra32);b.Render(Root);
   var e=new PngBitmapEncoder();e.Frames.Add(BitmapFrame.Create(b));using var f=File.Create(Path.Combine(dir,name+".png"));e.Save(f);
  }
  string temp=Path.Combine(Path.GetFullPath(dir),"ui-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(temp);
  try{
   lib.Appearance="浅色";Restyle();await Snap("library");
   Require(lib.Clips.Count==0&&tiles.Count==0,"clean install contains no demo clips");
   var bus=Path.Combine(temp,"test.bin");
   using(var stream=File.Create(bus))stream.SetLength(262208);
   audio.TestBus=bus;
   for(int i=0;i<8;i++){
    string file=Path.Combine(temp,"回归测试 "+(i+1)+".wav");
    WaveFileWriter.CreateWaveFile16(file,new NAudio.Wave.SampleProviders.SignalGenerator(48000,1){Frequency=500+i*25,Gain=.02}.Take(TimeSpan.FromSeconds(i==2?.38:3.8)));
    lib.Clips.Add(Ripple.Clip.From(file));
   }
   var origin=Path.Combine(temp,"legacy.json");
   var old=new Library{App=.45f,Clips=[new Clip{File=Path.Combine(AppContext.BaseDirectory,"01 气泡弹出.wav")},new Clip{File=Path.Combine(temp,"01 气泡弹出.wav"),Hotkey="F2"}]};
   old.Save(origin);var migrated=Library.Load(origin);
   Require(migrated.Clips.Count==1&&migrated.Clips[0].Hotkey=="F2"&&migrated.App==.45f,"legacy cleanup scoped to bundled paths");
   last=lib.Clips[0];Go(0);
   await Task.Delay(650);Require(tiles.Count==8&&waves.Values.All(w=>w.Values!=null),"test WAV decoding + waveforms");
   Require(bindings.ContainsKey(1),"RegisterHotKey panic");
   using var p=Process.GetCurrentProcess();
   async Task Perf(string mode,int duration){
    p.Refresh();var start=p.TotalProcessorTime;var t=Stopwatch.StartNew();await Task.Delay(duration);p.Refresh();
    Log($"{mode}, {duration}ms CPU {(p.TotalProcessorTime-start).TotalMilliseconds*100/t.Elapsed.TotalMilliseconds/Environment.ProcessorCount:F3}% WS {p.WorkingSet64/1048576d:F1} MiB private {p.PrivateMemorySize64/1048576d:F1} MiB");
   }
   await Perf("Idle",2000);
   lib.Mode="仅耳机";lib.Monitor=.015f;lib.Repeat=true;Play(lib.Clips[5]);await Task.Delay(650);
   await Perf("UI + playback",2000);StopAll();await Task.Delay(350);lib.Repeat=false;lib.Mode="双路";last=lib.Clips[0];UpdatePlayer();Toast.Visibility=Visibility.Collapsed;
   await Snap("grid");search!.Text="测试 1";Require(tiles.Count==1,"search");
   search.Text="";var c=lib.Clips[2];c.Star=true;filter="星标音效";Fill();Require(tiles.Count==1,"favorites");filter="全部音效";
   compact=true;Go(0);BeginCapture(c);CommitCapture("Ctrl+Shift+F10");
   Require(bindings.ContainsKey(102)&&audio.Current==null,"quick key binding does not start playback");
   BeginCapture(lib.Clips[1]);CommitCapture(c.Hotkey);Require(capturing!=null&&lib.Clips[1].Hotkey=="","reject duplicate binding");EndCapture();
   lib.Mode="仅耳机";lib.Monitor=.02f;
   var longClip=lib.Clips[5];CardClick(longClip);await Task.Delay(360);
   Require(icons[longClip].Text=="\uE769"&&audio.Position>.1,"instant pause icon without hover");
   CardClick(longClip);double paused=audio.Position;await Task.Delay(220);
   Require(icons[longClip].Text=="\uE768"&&audio.Paused&&audio.Position==paused,"click pause");
   CardClick(longClip);await Task.Delay(350);Require(!audio.Paused&&audio.Position>paused,"click resume");
   lib.ClickPause=false;CardClick(longClip);Require(!audio.Paused&&audio.Position<.15&&icons[longClip].Text!="\uE769","restart mode icon and cursor");
   StopAll();lib.ClickPause=true;Toast.Visibility=Visibility.Collapsed;
   foreach(int tab in new[]{1,2,3,4}){
    Go(tab);bool keyHandled=false;Messages(hwnd,0x312,102,0,ref keyHandled);
    await Task.Delay(190);Require(keyHandled&&audio.Current==c&&trackName.Text==c.Name&&timeline.Value>0&&playIcon.Text=="\uE769","hotkey transport on tab "+tab);
    await Task.Delay(360);Require(audio.Current==null&&timeline.Value==0&&playIcon.Text=="\uE768"&&trackSub.Text=="待播放","reset on short clip end "+tab);
    last=longClip;Toggle();await Task.Delay(240);
    Log($"tab {tab} frame {audio.Snapshot()} bar={timeline.Value}, name={trackName.Text}, timer={pulse.IsEnabled} {pulse.Interval}, error={audio.Error} {Notice.Text}");
    Require(timeline.Value>0&&Math.Abs(timeline.Value-audio.Position)<.11&&trackName.Text==longClip.Name,"bottom player on tab "+tab);StopAll();
   }
   lib.Appearance="深色";lib.Palette="蜜桃橙";Go(0);Restyle();Toast.Visibility=Visibility.Collapsed;
   Require(Theme.Dark&&Theme.Current.Name=="蜜桃橙","dark palette");
   await Snap("list-dark");
   var menu=BuildMenu(("播放",()=>{}),("设置热键",()=>{}),("编辑音效",()=>{}),("剪辑与导出",()=>{}),("从库中移除",()=>{}));
   menu.Measure(new Size(300,500));menu.Arrange(new Rect(menu.DesiredSize));menu.UpdateLayout();
   Require(menu.Items.Count==6&&menu.ActualHeight>100,"rounded icon menu layout");
   var mb=new RenderTargetBitmap((int)Math.Ceiling(menu.ActualWidth),(int)Math.Ceiling(menu.ActualHeight),96,96,PixelFormats.Pbgra32);mb.Render(menu);
   var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(mb));using(var mf=File.Create(Path.Combine(dir,"menu.png")))png.Save(mf);
   Go(3);await Snap("dark");
   lib.Appearance="跟随系统";Restyle();Require(Theme.Dark==Theme.SystemDark,"Windows appearance");
   lib.Appearance="浅色";lib.Palette="鸢尾紫";Restyle();
   using(var signal=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"--test-tone 960 4700"){UseShellExecute=false,CreateNoWindow=true})!){
    targetName="Ripple · 测试声源";audio.Share(signal.Id);RefreshMeter();Go(0);await Task.Delay(600);
    Require(audio.AppPeak>0&&meters.Count==1&&meters[0].bar.Peak>0,"banner live process signal");
    await Snap("sharing");
    var control=FindSliders(Surface).Single();control.Value=0;await Task.Delay(650);
    Require(lib.App==0&&audio.AppPeak<.001f,"live send volume mute");
    control.Value=.75;await Task.Delay(250);Require(audio.AppPeak>.01f,"restore application send volume");
    Go(4);lib.Mode="双路";Play(longClip);await Snap("dashboard");
    Require(meters.Count==4&&meters.All(x=>x.bar.Peak>0),"separate app, clip, headphones and bus levels");
    lib.Appearance="深色";lib.Palette="松石绿";Restyle();await Snap("dashboard-dark");
    StopAll();await signal.WaitForExitAsync();
   }
   lib.Appearance="浅色";lib.Palette="鸢尾紫";Restyle();compact=false;Toast.Visibility=Visibility.Collapsed;
   string json=Path.Combine(temp,"roundtrip.json");lib.Save(json);Require(Library.Load(json).Clips[2].Star,"settings round trip");
   string trim=Path.Combine(temp,"trim.wav");Cut(c,.1,.33,trim,true,true,.5f);Require(Math.Abs(Ripple.Clip.From(trim).Duration-.23)<.002,"trim reverse fade export");
   var items=await Task.Run(EnumerateApps);Require(items.Count>0,"process enumeration "+items.Count);
   Go(1);await Snap("mixer");Go(2);await Snap("studio");Go(3);await Snap("settings");Go(0);
   Properties(c);await Snap("properties");Dismiss();RegisterKeys();
   Width=960;Height=682;await Snap("small");
   for(int i=0;i<70;i++)lib.Clips.Add(new Clip{File=c.File,Name="test"+i});
   Fill();Require(tiles.Count==32,"large library bounded cards");lib.Clips.RemoveRange(8,70);Fill();
   lib.Mode="仅耳机";lib.Monitor=.04f;lib.Repeat=true;
   bool handled=false;Messages(hwnd,0x312,102,0,ref handled);
   Require(audio.Current==c&&handled,"dispatch hotkey");Play(lib.Clips[5]);await Task.Delay(800);
   Require(audio.Position>0&&audio.Error==null&&audio.Active,"local output");
   Toggle();await Task.Delay(300);Require(audio.Paused&&!audio.Active,"pause + idle release");
   Toggle();await Task.Delay(450);Require(audio.Position>.9,"resume");
   StopAll();await Task.Delay(250);Require(!audio.Active,"stop + release");
   using(var proc=Process.Start(new ProcessStartInfo(Environment.ProcessPath!,"--test-tone 960 2500"){UseShellExecute=false,CreateNoWindow=true})!){
    await Task.Delay(550);var running=await Task.Run(EnumerateApps);
    Require(running.Any(a=>a.Id==proc.Id&&a.Sound),"active audio session PID");
    var record=new MemoryStream();using var cap=new WasapiLoopbackCapture();
    using(var file=new WaveFileWriter(new NAudio.Utils.IgnoreDisposeStream(record),cap.WaveFormat)){
     var done=new TaskCompletionSource();cap.DataAvailable+=(_,e)=>file.Write(e.Buffer,0,e.BytesRecorded);
     cap.RecordingStopped+=(_,_)=>done.TrySetResult();
     cap.StartRecording();await Task.Delay(820);cap.StopRecording();await done.Task.WaitAsync(TimeSpan.FromSeconds(3));
    }
    record.Position=0;using var wav=new WaveFileReader(record);Require(wav.TotalTime.TotalSeconds>.5,"loopback capture WAV in RAM");
    await proc.WaitForExitAsync();
   }
   Log("PASS ALL");
  }catch(Exception e){Log(e.ToString());Application.Current.Shutdown(1);}
  finally{if(IsLoaded)Close();foreach(var file in Directory.GetFiles(temp))File.Delete(file);Directory.Delete(temp);}
 }
 static IEnumerable<Slider> FindSliders(DependencyObject root){
  if(root is Slider s)yield return s;
  for(int j=0;j<VisualTreeHelper.GetChildrenCount(root);j++)foreach(var child in FindSliders(VisualTreeHelper.GetChild(root,j)))yield return child;
 }
}

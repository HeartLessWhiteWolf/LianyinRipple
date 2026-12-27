using Microsoft.Win32;
using NAudio.CoreAudioApi.Interfaces;
namespace Ripple;
public partial class Shell {
 TextBlock? counter;
 static Border PttNote(){
  var text=Txt("开启后，向麦克风发送音效或共享应用时，涟音会模拟按住发言键，全部发送结束后松开。共享期间即使应用静音也会一直开麦。仅耳机播放不会触发。切换窗口前请先停止共享，避免按键影响其他应用。",13,Ink);
  text.TextWrapping=TextWrapping.Wrap;text.LineHeight=21;
  return Box(text,Soft,10,12).M(0,4,0,5);
 }
 void Dismiss(){dialog=false;Overlay.Children.Clear();Overlay.Visibility=Visibility.Collapsed;Keyboard.ClearFocus();}
 void ShowPanel(string title,UIElement content,int width=480){
  Overlay.Children.Clear();Overlay.Visibility=Visibility.Visible;dialog=true;
  var bar=new Grid();bar.Add(Txt(title,20,Ink,true));bar.Add(IBtn("\uE8BB","关闭",Dismiss).Align(HorizontalAlignment.Right));
  var wrap=Box(Col(bar.M(0,0,0,14),content),"White",20,24).Align(HorizontalAlignment.Center);
  wrap.Width=width;Overlay.Add(wrap);Appear(wrap,lib.Motion,24);
 }
 static Grid SelectRow(string title,string hint,UIElement control){
  var cell=GridOf([-1,0]);var line=Txt(hint,12,Sub).M(0,5);line.TextWrapping=TextWrapping.Wrap;var label=Col(Txt(title,14,Ink,true),line);cell.Add(label.Align(HorizontalAlignment.Stretch).M(0,0,10));
  cell.Add(control,1);return cell.M(0,7,0,7);
 }
 static Border Section(string name,params UIElement[] children){
  var box=Col(Txt(name,16,Ink,true).M(0,0,0,9));foreach(var c in children)box.Add(c);
  var border=Box(box,"White",16,0,true);border.Padding=new(22,16,22,12);return border.M(0,0,0,12);
 }
 static StackPanel Volume(double initial,Action<double> change,int width=220){
  var s=new Slider{Maximum=1.5,Value=initial,Width=width};var v=Txt($"{initial:P0}",13,Accent,true);v.Width=60;v.TextAlignment=TextAlignment.Right;
  s.ValueChanged+=(_,_)=>{change(s.Value);v.Text=$"{s.Value:P0}";};return Row(s,v);
 }
 Button Switch(bool state,Action<bool> change){
  var t=new TranslateTransform(state?18:0,0);
  var knob=Box(new Grid(),"Paper",10).Size(18,18).Align().M(3);knob.RenderTransform=t;
  var bg=Box(knob,state?Accent:"#BCC3D9",13).Size(42,24);
  var b=Btn(bg,()=>{state=!state;bg.Background=B(state?Accent:"#BCC3D9");Animate(t,TranslateTransform.XProperty,t.X,state?18:0,lib.Motion?180:1);change(state);Save();});b.Padding=new(0);return b;
 }
 UIElement Page(string name,params UIElement[] all){
  var p=GridOf(null,[65,-1]);p.Add(Header(name));p.Add(Scroll(Col(all)),0,1);return p;
 }
 UIElement Mixer(){
  bool live=audio.Selected!=0;
  var actions=Row(Pill(live?"更换应用":"选择应用",ChooseApp,true,"\uE8B5"));
  if(live)actions.Add(Pill("停止共享",StopShare).M(10));
  var meter=Meter(()=>audio.AppPeak);
  return Page("应用混音",
   Section("进程声源",SelectRow(live?targetName:"尚未共享应用",live?"进程及其子进程  ·  PID "+audio.Selected:"只采集所选进程树，保留应用原本的本地声音",actions),meter.M(0,4,0,6)),
   Section("混音台",
    SelectRow("应用发送","独立于音效的播放模式",Volume(lib.App,v=>{lib.App=(float)v;Save();})),
    SelectRow("音效发送","队友听到的音效音量",Volume(lib.Send,v=>{lib.Send=(float)v;Save();})),
    SelectRow("耳机监听","你自己听到的音效音量",Volume(lib.Monitor,v=>{lib.Monitor=(float)v;Save();}))),
   Section("麦克风",SelectRow(micName,"在游戏或语音应用中选择同一输入设备",Pill("设备设置",()=>Go(3))),
    SelectRow("发送时屏蔽人声","共享期间即使应用静音，也会屏蔽你的麦克风",Switch(lib.Block,v=>lib.Block=v))));
 }
 record AppItem(int Id,string Name,string Title,bool Sound);
 static List<AppItem> EnumerateApps(){
  var ids=new HashSet<int>();var list=new List<AppItem>();
  using var e=new MMDeviceEnumerator();
  foreach(var d in e.EnumerateAudioEndPoints(DataFlow.Render,DeviceState.Active))using(d)try{
   var sessions=d.AudioSessionManager.Sessions;
   for(int i=0;i<sessions.Count;i++){using var s=sessions[i];if(s.State==AudioSessionState.AudioSessionStateActive)ids.Add((int)s.GetProcessID);}
  }catch(COMException){}
  foreach(var p in Process.GetProcesses())using(p)try{
   if(p.Id<5||p.Id==Environment.ProcessId||p.SessionId==0)continue;
   list.Add(new(p.Id,p.ProcessName,p.MainWindowTitle,ids.Contains(p.Id)));
  }catch{}
  return list.OrderByDescending(x=>x.Sound).ThenByDescending(x=>x.Title!="").ThenBy(x=>x.Name).ToList();
 }
 async void ChooseApp(){
  if(micName=="未绑定麦克风"){Go(3);Info("请先绑定发送设备");return;}
  var input=new TextBox{Height=39,ToolTip="搜索进程名、标题或 PID"};
  var list=new StackPanel();var hint=Txt("正在读取本机会话…",12,Sub);
  var sc=Scroll(list).Size(double.NaN,310);
  var box=Col(Txt("搜索应用名称、窗口标题或 PID",13,Sub).M(0,0,0,8),input,hint.M(0,12,0,8),sc,Txt("只共享所选进程及其子进程。请避开正在通话的应用，以免回声。",12,Sub).M(0,12));
  ShowPanel("选择要共享的应用",box,550);input.Focus();
  List<AppItem> items;
  try{items=await Task.Run(EnumerateApps);}catch(Exception ex){hint.Text=ex.Message;return;}
  if(!dialog)return;
  int limit=35;
  void ShowList(){
   list.Children.Clear();var q=input.Text.Trim();
   var selected=items.Where(x=>(x.Name+" "+x.Title+" "+x.Id+(x.Name.StartsWith("cloudmusic",StringComparison.OrdinalIgnoreCase)?" 网易云音乐":"")).Contains(q,StringComparison.OrdinalIgnoreCase)).ToList();
   hint.Text=$"{selected.Count} 个进程   ·   活跃音频优先";
   foreach(var it in selected.Take(limit)){
    var line=GridOf([42,-1,86]);line.Add(Box(Icon(it.Sound?"\uE995":"\uECAA",16,it.Sound?Accent:Sub),it.Sound?Soft:"#F4F6FA",10).Size(32,32).Align());
    line.Add(Col(Txt(it.Name,14,Ink,true),Txt(it.Title==""?"后台进程":it.Title,12,Sub)).Align(HorizontalAlignment.Stretch),1);
    line.Add(Txt("PID "+it.Id,12,it.Sound?Accent:Sub).Align(HorizontalAlignment.Right),2);
    var btn=Btn(line,()=>{Dismiss();targetName=it.Name;audio.Share(it.Id);RefreshMeter();observedPid=it.Id;Go(page);Info("已开始共享 · "+it.Name);});
    btn.HorizontalContentAlignment=HorizontalAlignment.Stretch;list.Add(btn);
   }
   if(selected.Count>limit)list.Add(Pill("显示更多",()=>{limit+=45;ShowList();}));
  }
  input.TextChanged+=(_,_)=>{limit=35;sc.ScrollToTop();ShowList();};ShowList();
 }
 UIElement Settings(){
  var capture=Devices.All(DataFlow.Capture);var playback=Devices.All(DataFlow.Render);
  var id=Devices.Installed;var current=capture.FirstOrDefault(c=>id!=""&&c.Id.EndsWith(id,StringComparison.OrdinalIgnoreCase));
  var mic=new ComboBox{ItemsSource=capture,SelectedItem=current??capture.FirstOrDefault(),IsEnabled=id=="",Width=285};
  playback.Insert(0,new("","跟随系统默认输出"));
  var output=new ComboBox{ItemsSource=playback,SelectedItem=playback.Find(d=>d.Id==lib.Output)??playback[0],Width=285};
  output.SelectionChanged+=(_,_)=>{if(output.SelectedItem is Device d){audio.Stop();lib.Output=d.Id;Save();}};
  var action=Pill(id==""?"安装扩展":"卸载扩展",()=>{
   if(id==""&&mic.SelectedItem==null)return;
   string dest=id==""?((Device)mic.SelectedItem!).Id:id;
   var msg=Txt("该操作需要管理员权限，将短暂重启 Windows 音频服务。请先结束通话，保存正在录制的音频。",14,Ink);msg.TextWrapping=TextWrapping.Wrap;
   ShowPanel("确认"+(id==""?"安装":"卸载"),Col(msg,Row(Pill("取消",Dismiss),Pill("继续",async()=>{
    Dismiss();StopAll();EndRecord(true);
    try{
     using var p=Devices.Setup(id==""?"Install":"Remove",dest)!;await p.WaitForExitAsync();
     UpdateDevice();Go(3);Info(p.ExitCode==0?"麦克风设置已更新":"操作未完成，请查看 RippleMic 的 setup.log");
    }catch(Exception e){Info(e.Message);}
   },true).M(8)).Align(HorizontalAlignment.Right).M(0,20)));
  });
  var panic=HotkeyBox(lib.Panic);panic.Width=162;panic.TextChanged+=(_,_)=>{lib.Panic=panic.Text;RegisterKeys();Save();};
  var ptt=HotkeyBox(lib.Ptt,true);ptt.Width=162;ptt.TextChanged+=(_,_)=>{lib.Ptt=ptt.Text;RegisterKeys();Save();};
  return Page("偏好设置",AppearancePanel(),Section("声音设备",SelectRow("发送麦克风","音效和应用声音将混入此设备",mic),
   SelectRow("Ripple Mic",id==""?"安装后可向麦克风发送声音":"已安装 · 保留设备原有端点效果",action),
   SelectRow("监听设备","切换设备会停止当前播放",output)),
   Section("播放与快捷键",SelectRow("再次点击暂停或继续","关闭后，重复点击同一条音效会从头播放。热键始终从头播放。",Switch(lib.ClickPause,v=>lib.ClickPause=v)),SelectRow("动态音量均衡","根据短时能量自动调整音效响度",Switch(lib.Normalize,v=>lib.Normalize=v)),
    SelectRow("全部停止","全局快捷键，按退格键清除",panic),
    SelectRow("自动按住游戏发言键","例如游戏按 T 说话，就在这里按 T。按退格清除。",ptt),
    PttNote()),
   Section("桌面体验",SelectRow("界面动效","页面转场、波形与悬停动画",Switch(lib.Motion,v=>lib.Motion=v)),
    SelectRow("关闭后留在托盘","右键托盘图标可完全退出",Switch(lib.Tray,v=>lib.Tray=v)),
    SelectRow("本地数据","涟音 Ripple  ·  1.1  ·  Windows x64",Pill("打开目录",()=>{Directory.CreateDirectory(Library.Root);Process.Start(new ProcessStartInfo("explorer.exe",Library.Root){UseShellExecute=true});}))));
 }
 [DllImport("user32",SetLastError=true)]static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
 [DllImport("user32")]static extern bool UnregisterHotKey(IntPtr h,int id);
 IntPtr Messages(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled){
  if(msg==Program.RestoreId&&msg!=0&&!testing){Restore();handled=true;}
  if(msg==0x312&&bindings.TryGetValue(w.ToInt32(),out var fn)){handled=true;if(!dialog||w.ToInt32()==1)fn();}
  return IntPtr.Zero;
 }
 void UnregisterKeys(){foreach(var key in bindings.Keys)UnregisterHotKey(hwnd,key);bindings.Clear();}
 static byte VKey(string text)=>Enum.TryParse<Key>(text,out var k)&&Enum.IsDefined(k)?(byte)KeyInterop.VirtualKeyFromKey(k):(byte)0;
 void RegisterKeys(){
  if(hwnd==IntPtr.Zero)return;UnregisterKeys();
  void Bind(int id,string hotkey,Action fn){
   if(string.IsNullOrWhiteSpace(hotkey))return;
   var a=hotkey.Split('+');var code=VKey(a[^1]);var m=0x4000u|(a.Contains("Ctrl")?2u:0)|(a.Contains("Alt")?1u:0)|(a.Contains("Shift")?4u:0);
   if(code!=0&&RegisterHotKey(hwnd,id,m,code))bindings[id]=fn;else Info("快捷键被占用或无效 · "+hotkey);
  }
  Bind(1,lib.Panic,StopAll);int n=100;foreach(var c in lib.Clips)Bind(n++,c.Hotkey,()=>Play(c));
  audio.PttKey=VKey(lib.Ptt);
 }
 TextBox HotkeyBox(string value,bool single=false){
  var box=new TextBox{Text=value,IsReadOnly=true,ToolTip="聚焦后按键录入，退格清除"};
  box.GotKeyboardFocus+=(_,_)=>UnregisterKeys();box.LostKeyboardFocus+=(_,_)=>RegisterKeys();
  box.PreviewKeyDown+=(_,e)=>{
   e.Handled=true;var key=e.Key==Key.System?e.SystemKey:e.Key;
   if(key==Key.Back||key==Key.Delete){box.Text="";return;}
   if(key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin or Key.Escape)return;
   var m=Keyboard.Modifiers;box.Text=(single?"":(m.HasFlag(ModifierKeys.Control)?"Ctrl+":"")+(m.HasFlag(ModifierKeys.Alt)?"Alt+":"")+(m.HasFlag(ModifierKeys.Shift)?"Shift+":""))+key;
  };return box;
 }
 void Properties(Clip c){
  var name=new TextBox{Text=c.Name};var group=new TextBox{Text=c.Group};var hot=HotkeyBox(c.Hotkey);
  double gain=c.Gain;
  var body=Col(Txt("显示名称",13,Sub),name.M(0,6,0,12),Txt("分组",13,Sub),group.M(0,6,0,12),Txt("全局热键   ·   按退格键清除",13,Sub),hot.M(0,6,0,12),
   SelectRow("单条音量","",Volume(c.Gain,v=>gain=v,160)),
   Row(Pill("取消",Dismiss),Pill("保存",()=>{
    if(name.Text.Trim()==""||group.Text.Trim()=="")return;
    c.Name=name.Text.Trim();c.Group=group.Text.Trim();c.Gain=gain;c.Hotkey=hot.Text;Dismiss();RegisterKeys();Save();Fill();UpdatePlayer();
   },true).M(9)).Align(HorizontalAlignment.Right).M(0,10));
  ShowPanel("音效属性",body);
 }
 void PickFiles(){
  var pick=new OpenFileDialog{Multiselect=true,Filter="音频文件|*.mp3;*.wav;*.aac;*.m4a;*.flac;*.wma;*.mp4;*.ogg;*.opus;*.aiff|全部文件|*.*"};
  if(pick.ShowDialog(this)==true)Import(pick.FileNames);
 }
 async void Import(string[] files){
  var existing=lib.Clips.Select(c=>c.File).ToHashSet(StringComparer.OrdinalIgnoreCase);
  var added=new List<Clip>();int errors=0;
  Info("正在导入…");
  await Task.Run(()=>{foreach(var f in files)try{
   var paths=Directory.Exists(f)?Directory.GetFiles(f):[f];
   foreach(var file in paths)try{
    if(!existing.Add(file))continue;
    Clip c;
    try{c=Ripple.Clip.From(file);}catch when(Path.GetExtension(file).ToLowerInvariant() is ".ogg" or ".opus" or ".flac" or ".aac" or ".m4a"){
     var converted=RecordingPath();
     var ps=new ProcessStartInfo("ffmpeg"){UseShellExecute=false,CreateNoWindow=true};
     foreach(var arg in new[]{"-nostdin","-v","error","-protocol_whitelist","file,pipe","-i",file,"-vn","-ac","2","-ar","48000",converted})ps.ArgumentList.Add(arg);
     using var proc=Process.Start(ps)!;proc.WaitForExit();if(proc.ExitCode!=0)throw new InvalidDataException();
     c=Ripple.Clip.From(converted);c.Name=Path.GetFileNameWithoutExtension(file);
    }
    added.Add(c);
   }catch{errors++;}
  }catch{errors++;}});
  lib.Clips.InsertRange(0,added);last=audio.Current??added.FirstOrDefault()??last;filter="全部音效";query="";Go(0);Save();UpdatePlayer();
  Info($"已导入 {added.Count} 条音效"+(errors>0?$" · {errors} 个文件无法解码":""));
 }
 void LibraryMenu()=>Menu(("导入文件夹",()=>{
  var pick=new OpenFolderDialog();if(pick.ShowDialog(this)==true)Import([pick.FolderName]);
 }),("导出音效列表",()=>{
  var save=new SaveFileDialog{Filter="Ripple 列表|*.json",FileName="Ripple.json"};if(save.ShowDialog(this)==true)lib.Save(save.FileName);
 }),("合并音效列表",()=>{
  var pick=new OpenFileDialog{Filter="Ripple 列表|*.json"};if(pick.ShowDialog(this)!=true)return;
  try{var src=Library.Load(pick.FileName);int n=0;foreach(var c in src.Clips)if(c!=null&&!string.IsNullOrWhiteSpace(c.Name)&&File.Exists(c.File)&&!lib.Clips.Any(x=>x.File==c.File)){
   var fresh=Ripple.Clip.From(c.File,c.Group??"我的音效");fresh.Name=c.Name;fresh.Star=c.Star;fresh.Hotkey=c.Hotkey??"";fresh.Gain=Math.Clamp(c.Gain,0,1.5);lib.Clips.Add(fresh);n++;
  }Fill();Save();RegisterKeys();Info("已合并 "+n+" 条音效");}catch(Exception e){Info(e.Message);}
 }),("文字转语音",Speech));
}

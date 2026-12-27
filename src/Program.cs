namespace Ripple;
public static class Program {
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern uint RegisterWindowMessage(string name);
 [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window,uint msg,IntPtr w,IntPtr l);
 internal static readonly uint RestoreId=RegisterWindowMessage("Ripple.Restore.{741DB195-EB28-4FCD-AEC4-702471299341}");
 [STAThread] public static int Main(string[] args){
  if(args.Length>0&&args[0].StartsWith("--test"))return Diagnostics.Run(args);
  if(args.Length==3&&args[0]=="--setup"){using var p=Devices.Setup(args[1],args[2])!;p.WaitForExit();return p.ExitCode;}
  bool preview=args.Length==2&&args[0]=="--verify";
  using var single=new Mutex(true,preview?"Ripple.Verify":"Ripple.Single",out bool first);
  if(!first){if(!preview && RestoreId!=0)PostMessage(new IntPtr(0xffff),RestoreId,0,0);return 0;}
  Directory.CreateDirectory(Library.Root);
  try{
   var app=new Application();
   var lib=preview?Library.Load(Path.Combine(args[1],"fresh.json")):Library.Load();
   if(preview)lib.Panic="Ctrl+Alt+Shift+F11";
   var shell=new Shell(lib,preview);
   if(preview){
    shell.Left=-10000;shell.Top=-10000;shell.WindowStartupLocation=WindowStartupLocation.Manual;shell.ShowActivated=false;shell.ShowInTaskbar=false;
    shell.Loaded+=async(_,_)=>await shell.Verify(args[1]);
   }
   return app.Run(shell);
  }catch(Exception e){
   File.WriteAllText(Path.Combine(preview?args[1]:Library.Root,"failure.log"),e.ToString());
   if(!preview)MessageBox.Show(e.Message,"涟音启动异常");return 1;
  }
 }
}

namespace Ripple;

public static class Program
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] internal static extern uint RegisterWindowMessage(string name);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window, uint msg, IntPtr w, IntPtr l);
    internal static readonly uint RestoreId = RegisterWindowMessage("Ripple.Restore.{741DB195-EB28-4FCD-AEC4-702471299341}");
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern int SetCurrentProcessExplicitAppUserModelID(string id);
    [STAThread]
    public static int Main(string[] args)
    {
        if (args is ["--speech-worker"]) return SpeechSession.RunWorker();
        if (args.Length == 3 && args[0] == "--setup")
        {
            using var p = Devices.Setup(args[1], args[2])!;
            p.WaitForExit();
            return p.ExitCode;
        }
        using var single = new Mutex(true, "Ripple.Single", out bool first);
        if (!first)
        {
            if (RestoreId != 0)
                PostMessage(new IntPtr(0xffff), RestoreId, 0, 0);
            return 0;
        }
        Directory.CreateDirectory(Library.Root);
        try
        {
            SetCurrentProcessExplicitAppUserModelID("HeartLessWhiteWolf.Ripple.Desktop");
            var app = new Application();
            var shell = new Shell(Library.Load());
            return app.Run(shell);
        }
        catch (Exception e)
        {
            File.WriteAllText(Path.Combine(Library.Root, "failure.log"), e.ToString());
            MessageBox.Show(e.Message, "涟音启动异常");
            return 1;
        }
    }
}

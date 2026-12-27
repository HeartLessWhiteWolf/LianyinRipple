namespace Ripple;

internal static class TestRunner
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Length > 0 && args[0].StartsWith("--test-"))
            return Diagnostics.Run(args);
        if (args.Length != 2 || args[0] != "--verify")
            return 2;
        using var mutex = new Mutex(true, "Ripple.Verify", out bool first);
        if (!first)
            return 3;
        try
        {
            var app = new Application();
            var lib = new Library { Panic = "Ctrl+Alt+Shift+F11", LibraryVersion = 2 };
            var shell = new Shell(lib, true)
            {
                Left = -10000,
                Top = -10000,
                WindowStartupLocation = WindowStartupLocation.Manual,
                ShowActivated = false,
                ShowInTaskbar = false
            };
            shell.Loaded += async (_, _) => await shell.Verify(args[1]);
            return app.Run(shell);
        }
        catch (Exception e)
        {
            File.WriteAllText(Path.Combine(args[1], "failure.log"), e.ToString());
            return 1;
        }
    }
}

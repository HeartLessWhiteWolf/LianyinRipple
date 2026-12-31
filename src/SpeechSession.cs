using System.Text;
using System.Text.Json;

namespace Ripple;

// Run the native recognizer out of process. Its memory is returned on stop,
// and an ONNX failure cannot bring down the mixer or leave PTT held.
internal sealed class SpeechSession : IDisposable
{
    record Config(string[] Words, int[] Wait, int Sensitivity, bool CheckOnly = false, string[]? Aliases = null, int[]? Levels = null);
    readonly Process worker;
    readonly SpeechRule[] rules;
    bool stopped;
    public bool Ready
    {
        get; private set;
    }
    public float Peak
    {
        get; private set;
    }
    internal SpeechSession(SpeechRule[] rules, int sensitivity, bool checkOnly = false)
    {
        this.rules = rules;
        var start = new ProcessStartInfo(Environment.ProcessPath!, "--speech-worker")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = Encoding.UTF8
        };
        worker = Process.Start(start) ?? throw new IOException("无法启动语音引擎");
        try
        {
            worker.StandardInput.WriteLine(JsonSerializer.Serialize(new Config(rules.Select(r => r.Phrase).ToArray(),
                rules.Select(r => r.Cooldown).ToArray(), sensitivity, checkOnly, rules.Select(r => r.Aliases).ToArray(), rules.Select(r => r.Sensitivity).ToArray())));
        }
        catch { Dispose(); throw; }
    }

    // Called on the dispatcher. Never dispatch a pending hit after disabling.
    public async Task Listen(Action ready, Action<SpeechRule> hit)
    {
        var output = worker.StandardOutput;
        while (!stopped && await output.ReadLineAsync() is { } line)
        {
            if (stopped)
                return;
            if (line == "ready")
            {
                Ready = true;
                ready();
            }
            else if (line.StartsWith("error "))
                throw new InvalidOperationException(line[6..]);
            else if (line.StartsWith("level ") && int.TryParse(line.AsSpan(6), out int peak))
                Peak = peak * .0001f;
            else if (line.StartsWith("hit ") && int.TryParse(line.AsSpan(4), out int i) && (uint)i < rules.Length)
                hit(rules[i]);
        }
        if (!stopped && !Ready)
            throw new IOException("语音模型初始化失败，请检查 speech 文件夹");
        if (!stopped)
            throw new IOException("语音引擎已停止，请检查麦克风");
    }

    public void Dispose()
    {
        if (stopped)
            return;
        stopped = true;
        try
        {
            worker.StandardInput.Close();
        }
        catch (IOException) { }
        _ = Task.Run(() =>
        {
            try
            {
                if (!worker.WaitForExit(1800))
                    worker.Kill();
            }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
            finally { worker.Dispose(); }
        });
    }

    public static int RunWorker()
    {
        if (!Console.IsInputRedirected || !Console.IsOutputRedirected)
            return 2;
        Console.InputEncoding = Console.OutputEncoding = new UTF8Encoding(false);
        try
        {
            var c = JsonSerializer.Deserialize<Config>(Console.ReadLine() ?? "");
            if (c == null || c.Words.Length is < 1 or > 64 || c.Wait.Length != c.Words.Length)
                return 2;
            var rules = c.Words.Select((w, i) => new SpeechRule(w, SpeechAction.Play, Cooldown: c.Wait[i], Aliases: c.Aliases?[i] ?? "", Sensitivity: c.Levels?[i] ?? -1)).ToArray();
            var done = Task.Run(() => Console.ReadLine());
            using var detector = new KeywordListener(rules, c.Sensitivity);
            if (done.IsCompleted)
                return 0;
            if (c.CheckOnly)
            {
                Console.WriteLine("ready");
                done.Wait();
                return 0;
            }
            using var raw = new RawMic();
            Console.WriteLine("ready");
            Action<SpeechRule> emit = rule => Console.WriteLine("hit " + Array.IndexOf(rules, rule));
            float[] samples = new float[4096];
            float level = 0;
            int pending = 0, empty = 0;
            while (!done.IsCompleted)
            {
                int n = raw.Read(samples);
                if (n == 0)
                {
                    if (++empty >= 40)
                        throw new IOException("麦克风没有返回数据");
                    continue;
                }
                empty = 0;
                for (int i = 0; i < n; i++)
                    level = Math.Max(level, Math.Abs(samples[i]));
                detector.Accept(samples.AsSpan(0, n), emit);
                if ((pending += n) >= 1600)
                {
                    Console.WriteLine("level " + (int)(level * 10000));
                    level *= .5f;
                    pending = 0;
                }
            }
            return 0;
        }
        catch (Exception ex)
        {
            try
            {
                Console.WriteLine("error " + ex.Message.ReplaceLineEndings(" "));
            }
            catch (IOException) { }
            return 1;
        }
    }
}

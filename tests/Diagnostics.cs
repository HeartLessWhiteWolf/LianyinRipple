using NAudio.Wave.SampleProviders;
namespace Ripple;

static class Diagnostics
{
    static double Level(float[] a, int hz, int rate = 48000)
    {
        double x = 0, y = 0;
        for (int i = 0; i < a.Length; i++)
        {
            double t = i * 2 * Math.PI * hz / rate;
            x += a[i] * Math.Sin(t);
            y += a[i] * Math.Cos(t);
        }
        return 2 * Math.Sqrt(x * x + y * y) / Math.Max(1, a.Length);
    }
    public static int Run(string[] args)
    {
        if (args[0] == "--test-tone")
        {
            using var output = new WasapiOut(AudioClientShareMode.Shared, true, 40);
            output.Init(new SignalGenerator(48000, 2) { Gain = .023, Frequency = int.Parse(args[1]), Type = SignalGeneratorType.Sin }.ToWaveProvider());
            output.Play();
            Thread.Sleep(args.Length > 2 ? int.Parse(args[2]) : 3300);
            return 0;
        }
        string logfile = Path.GetFullPath(args[1]);
        File.WriteAllText(logfile, "");
        void Log(string s) => File.AppendAllText(logfile, s + Environment.NewLine);
        try
        {
            bool multi = args[0] == "--test-mix";
            bool mic = multi || args[0] == "--test-mic";
            int interval = multi ? 15000 : 1550;
            using var en = new MMDeviceEnumerator();
            using var device = mic ? en.GetDevice(Devices.All(DataFlow.Capture).First(x => x.Id.EndsWith(Devices.Installed, StringComparison.OrdinalIgnoreCase) && Devices.Installed != "").Id) : null;
            using var capture = mic ? new WasapiCapture(device!, true, 40) : null;
            var received = new List<float>();
            var sent = new List<float>();
            if (capture != null)
            {
                capture.WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(48000, 1);
                capture.DataAvailable += (_, e) => { lock (received) { received.AddRange(MemoryMarshal.Cast<byte, float>(e.Buffer.AsSpan(0, e.BytesRecorded))); } };
                capture.StartRecording();
                Log("capture " + device!.FriendlyName + " " + capture.WaveFormat);
            }
            Process Tone(int hz) => Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--test-tone " + hz + " " + (interval + 1800)) { UseShellExecute = false, CreateNoWindow = true })!;
            using var target = Tone(960);
            using var other = Tone(1730);
            var lib = new Library { App = 1, Block = true, Mode = "仅麦克风", Send = 1, Normalize = false };
            using var engine = new Engine(lib);
            string? tempBus = null;
            if (!mic)
            {
                tempBus = Path.Combine(Path.GetDirectoryName(logfile)!, "tap-" + Guid.NewGuid().ToString("N") + ".bin");
                using (var stream = File.Create(tempBus))
                    stream.SetLength(262208);
                engine.TestBus = tempBus;
            }
            engine.Probe = data => { lock (sent) sent.AddRange(data.AsSpan()); };
            string fx = Path.Combine(Path.GetDirectoryName(logfile)!, "tone.wav");
            if (multi)
            {
                WaveFileWriter.CreateWaveFile16(fx, new SignalGenerator(48000, 1) { Frequency = 625, Gain = .019, Type = SignalGeneratorType.Sin }.Take(TimeSpan.FromSeconds(19)));
                engine.Play(Clip.From(fx));
            }
            engine.Share(target.Id);
            Thread.Sleep(850);
            var proc = Process.GetCurrentProcess();
            var t = proc.TotalProcessorTime;
            double reference;
            lock (received)
                received.Clear();
            lock (sent)
            {
                reference = Level(sent.TakeLast(14400).ToArray(), 960);
                sent.Clear();
            }
            Log($"app reference at current Windows volume: {reference:F7}");
            Thread.Sleep(interval);
            proc.Refresh();
            Log($"Mixer CPU {(proc.TotalProcessorTime - t).TotalMilliseconds * 100 / interval / Environment.ProcessorCount:F3}% WS {proc.WorkingSet64 / 1048576d:F1} MiB private {proc.PrivateMemorySize64 / 1048576d:F1} MiB, logical CPU {Environment.ProcessorCount}");
            Log($"engine error={engine.Error} connected={engine.Connected} appPeak={engine.AppPeak}");
            capture?.StopRecording();
            Thread.Sleep(100);
            if (!multi)
                engine.Stop();
            bool Verify(string tag, List<float> samples)
            {
                float[] data;
                lock (samples)
                    data = samples.ToArray();
                double a = Level(data, 960), b = Level(data, 1730);
                Log($"{tag} samples {data.Length} target {a:F7} other {b:F7} peak {(data.Length == 0 ? 0 : data.Max(x => Math.Abs(x))):F6} isolation {20 * Math.Log10(a / Math.Max(1e-10, b)):F1}dB");
                if (multi)
                {
                    var blocks = Enumerable.Range(0, data.Length / 4800).Select(i => data[(i * 4800)..(i * 4800 + 4800)]).ToList();
                    var x = blocks.Select(chunk => Level(chunk, 960)).Order().ToList();
                    var y = blocks.Select(chunk => Level(chunk, 625)).Order().ToList();
                    if (x.Count < 145)
                        return false;
                    double fxLevel = Level(data, 625);
                    Log($"FX 625Hz {fxLevel:F6}, 100ms windows={x.Count} app p05={x[x.Count / 20]:F6}, median={x[x.Count / 2]:F6}, fx p05={y[y.Count / 20]:F6}");
                    return reference > .001 && x[x.Count / 20] > reference * .75 && y[y.Count / 20] > .014 && b < Math.Min(.00025, reference / 20);
                }
                return data.Length > 48000 && a > .001 && a > b * 20;
            }
            bool ok = Verify("bus", sent);
            if (mic)
                ok &= Verify("mic", received);
            target.WaitForExit();
            other.WaitForExit();
            if (multi)
            {
                Thread.Sleep(200);
                Log($"Target exit stopped sharing={engine.Selected == 0}, clip continued={engine.Current != null}");
                ok &= engine.Selected == 0 && engine.Current != null;
                engine.Stop();
                Thread.Sleep(250);
                File.Delete(fx);
            }
            if (tempBus != null)
                try
                {
                    File.Delete(tempBus);
                }
                catch { }
            Log(ok ? "PASS" : "FAIL");
            return ok ? 0 : 1;
        }
        catch (Exception e) { Log(e.ToString()); return 1; }
    }
}

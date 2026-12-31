using SherpaOnnx;
using System.Text;

namespace Ripple;

public sealed record Tone(int Pitch = 0, int Color = 0, int Robot = 0, int Echo = 0, int Gain = 100, bool Radio = false,
    int Low = 0, int Mid = 0, int High = 0, int Gate = 0, int Compress = 0, int Room = 0, int Mix = 100, int Clean = 0)
{
    public Tone Safe() => new(Math.Clamp(Pitch, -9, 9), Math.Clamp(Color, -10, 10), Math.Clamp(Robot, 0, 100),
        Math.Clamp(Echo, 0, 100), Math.Clamp(Gain, 0, 150), Radio, Math.Clamp(Low, -12, 12), Math.Clamp(Mid, -12, 12), Math.Clamp(High, -12, 12),
        Math.Clamp(Gate, 0, 100), Math.Clamp(Compress, 0, 100), Math.Clamp(Room, 0, 100), Math.Clamp(Mix, 0, 100), Math.Clamp(Clean, 0, 100));

    internal long Extra()
    {
        var t = Safe();
        return (byte)(t.Low + 12) | ((long)(t.Mid + 12) << 8) | ((long)(t.High + 12) << 16) | ((long)t.Gate << 24) |
            ((long)t.Compress << 32) | ((long)t.Room << 40) | ((long)t.Mix << 48) | ((long)t.Clean << 56);
    }

    // One aligned atomic word in the reserved header, read by native/voice.h.
    internal long Pack()
    {
        var t = Safe();
        return (0x5256L << 48) | (t.Radio ? 1L << 40 : 0) | ((long)t.Gain << 32) |
            ((long)t.Echo << 24) | ((long)t.Robot << 16) | ((long)(t.Color + 10) << 8) | (byte)(t.Pitch + 12);
    }

    internal static readonly Dictionary<string, Tone> Presets = new()
    {
        ["自然人声"] = new(Low: 1, High: 2, Compress: 35, Clean: 20),
        ["低沉"] = new(-4, -3),
        ["轻盈"] = new(4, 3),
        ["机器人"] = new(0, 1, 86, 8),
        ["对讲机"] = new(0, 2, 0, 0, 85, true),
        ["深渊"] = new(-6, -3, 24, 48),
        ["空灵"] = new(3, 2, 0, 65),
        ["回声"] = new(0, 0, 0, 88)
    };
    internal const string Custom = "自定义";
}

public enum SpeechAction
{
    Play, StopClip, StopShare, ChangeVoice, Original, StopMedia
}
public sealed record SpeechRule(string Phrase, SpeechAction Action, string Target = "", int Cooldown = 3, bool Enabled = true,
    string Aliases = "", int Sensitivity = -1, string Scope = "")
{
    internal IEnumerable<string> Words() => (Aliases ?? "").Split(['|', '，', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Take(4).Prepend(Phrase);
}
public sealed partial class Library
{
    public List<SpeechRule> Rules { get; set; } = new();
    public Tone CustomTone { get; set; } = new();
    public string Preset { get; set; } = "机器人";
    public int Sensitivity { get; set; } = 50;
    internal void ValidateSpeech()
    {
        ValidateVoices();
        Sensitivity = Math.Clamp(Sensitivity, 0, 100);
        Rules = (Rules ?? []).Where(r => r != null && r.Phrase is { Length: >= 2 and <= 20 } && r.Target != null && Enum.IsDefined(r.Action))
            .Select(r => r with { Cooldown = Math.Clamp(r.Cooldown, 0, 60) }).DistinctBy(r => r.Phrase).Take(64).ToList();
    }
}

internal static class Mandarin
{
    static readonly Dictionary<char, string> tokens = Load();
    static Dictionary<char, string> Load()
    {
        using var reader = new StreamReader(typeof(Mandarin).Assembly.GetManifestResourceStream("Ripple.pinyin")!);
        var map = new Dictionary<char, string>();
        while (reader.ReadLine() is string line)
        {
            int split = line.IndexOf('=');
            string sound = line[..split];
            foreach (char c in line[(split + 1)..])
                map[c] = sound;
        }
        return map;
    }
    public static string? Phones(string phrase)
    {
        if (phrase.Length is < 2 or > 20)
            return null;
        var result = new List<string>();
        for (int i = 0; i < phrase.Length; ++i)
        {
            if (!tokens.TryGetValue(phrase[i], out string? phone))
                return null;
            if (i > 0 && phrase[i] == '乐' && phrase[i - 1] is '音' or '奏' or '声')
                phone = "y uè";
            if (phrase[i] == '重' && i + 1 < phrase.Length && phrase[i + 1] is '播' or '来' or '复' or '新')
                phone = "ch óng";
            result.Add(phone);
        }
        return string.Join(" ", result);
    }
}

internal sealed class KeywordListener : IDisposable
{
    readonly KeywordSpotter spotter;
    readonly OnlineStream stream;
    readonly SpeechRule[] rules;
    readonly long[] readyAt;
    readonly float[] frame = new float[640];
    int filled;
    public KeywordListener(SpeechRule[] enabled, int sensitivity)
    {
        rules = enabled;
        readyAt = new long[rules.Length];
        var entries = rules.SelectMany((r, i) => r.Words().Select(w => (word: w, index: i))).ToArray();
        var phrases = entries.Select(r => Mandarin.Phones(r.word)).ToArray();
        if (phrases.Length == 0 || phrases.Contains(null) || phrases.Distinct().Count() != phrases.Length)
            throw new InvalidDataException("请检查口令是否有同音或无法识别的字");
        string path = Path.Combine(AppContext.BaseDirectory, "speech");
        string Model(string name)
        {
            var file = Path.Combine(path, name);
            return File.Exists(file) ? file : throw new FileNotFoundException("缺少语音模型 · " + name);
        }
        var config = new KeywordSpotterConfig();
        config.FeatConfig.SampleRate = 16000;
        config.FeatConfig.FeatureDim = 80;
        config.ModelConfig.NumThreads = 1;
        config.ModelConfig.Provider = "cpu";
        config.ModelConfig.Transducer.Encoder = Model("encoder.onnx");
        config.ModelConfig.Transducer.Decoder = Model("decoder.onnx");
        config.ModelConfig.Transducer.Joiner = Model("joiner.onnx");
        // Sherpa's .NET ABI uses ANSI strings on Windows. Give each token an
        // ASCII alias while preserving its original model index.
        var symbols = File.ReadLines(Model("tokens.txt")).Select(line => line.Split(' '))
            .ToDictionary(pair => pair[0], pair => int.Parse(pair[1]));
        string Alias(string phone) => phone.StartsWith('<') ? phone : "t" + symbols[phone];
        config.ModelConfig.TokensBuf = string.Join("\n", symbols.Select(t => $"{Alias(t.Key)} {t.Value}")) + "\n";
        config.ModelConfig.TokensBufSize = config.ModelConfig.TokensBuf.Length;
        config.KeywordsThreshold = .45f - .004f * Math.Clamp(sensitivity, 0, 100);
        string Label(int index)
        {
            int value = rules[index].Sensitivity;
            string threshold = value < 0 ? "" : FormattableString.Invariant($"#{.45f - .004f * Math.Clamp(value, 0, 100):F3} ");
            return threshold + "@r" + index;
        }
        config.KeywordsBuf = string.Join("\n", phrases.Select((p, i) => $"{string.Join(' ', p!.Split(' ').Select(Alias))} {Label(entries[i].index)}")) + "\n";
        config.KeywordsBufSize = Encoding.UTF8.GetByteCount(config.KeywordsBuf);
        spotter = new KeywordSpotter(config);
        try
        {
            stream = spotter.CreateStream();
        }
        catch { spotter.Dispose(); throw; }
    }

    internal bool Allow(int i, long now)
    {
        if ((uint)i >= rules.Length || now < readyAt[i])
            return false;
        readyAt[i] = now + Math.Max(450, rules[i].Cooldown * 1000);
        return true;
    }

    public void Accept(ReadOnlySpan<float> samples, Action<SpeechRule> hit)
    {
        while (!samples.IsEmpty)
        {
            int take = Math.Min(frame.Length - filled, samples.Length);
            samples[..take].CopyTo(frame.AsSpan(filled));
            filled += take;
            samples = samples[take..];
            if (filled < frame.Length)
                continue;
            filled = 0;
            stream.AcceptWaveform(16000, frame);
            while (spotter.IsReady(stream))
            {
                spotter.Decode(stream);
                string key = spotter.GetResult(stream).Keyword;
                if (string.IsNullOrEmpty(key))
                    continue;
                spotter.Reset(stream);
                if (key[0] == 'r' && int.TryParse(key.AsSpan(1), out int i) && Allow(i, Environment.TickCount64))
                    hit(rules[i]);
            }
        }
    }
    public void Dispose()
    {
        stream.Dispose();
        spotter.Dispose();
    }
}

internal sealed class RawMic : IDisposable
{
    [DllImport("RippleCapture", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern int OpenMonitor(string id, out IntPtr handle, int mode);
    [DllImport("RippleCapture")] static extern int ReadRawMic(IntPtr handle, [Out] float[] data, int cap);
    IntPtr handle;
    public RawMic(int mode = 0)
    {
        string id = Devices.Installed;
        if (id == "")
            throw new InvalidOperationException("请先在偏好设置中绑定麦克风");
        using var e = new MMDeviceEnumerator();
        using var device = e.GetDevice("{0.0.1.00000000}." + id);
        var key = new PropertyKey(new Guid("8943b373-388c-4395-b557-bc6dbaffafdb"), 2);
        if (mode != 2 && device.Properties[key]?.Value is not true)
            throw new NotSupportedException("当前麦克风不支持 RAW 原声采集");
        int hr = OpenMonitor(device.ID, out handle, mode);
        if (hr < 0)
            throw new IOException($"麦克风原声不可用 · 0x{hr:X8}，请检查输入权限或设备占用");
    }
    public int Read(float[] samples)
    {
        int count = ReadRawMic(handle, samples, samples.Length);
        if (count < 0)
            Marshal.ThrowExceptionForHR(count);
        return count;
    }
    public void Dispose()
    {
        if (handle != IntPtr.Zero)
            Win.CloseTap(handle);
        handle = IntPtr.Zero;
    }
}

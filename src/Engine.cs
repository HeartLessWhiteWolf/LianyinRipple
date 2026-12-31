global using System;
global using System.Collections.Generic;
global using System.IO;
global using System.Linq;
global using System.Threading;
global using System.Threading.Tasks;
global using System.Diagnostics;
global using System.Runtime.InteropServices;
global using NAudio.CoreAudioApi;
global using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using System.IO.MemoryMappedFiles;
using System.Text.Json;

namespace Ripple;

public enum OutputRoute
{
    Both, Headphones, Microphone
}
public sealed class Clip
{
    public override string ToString() => Name;
    internal Clip Copy() => (Clip)MemberwiseClone();
    public string File { get; set; } = "";
    public string? ImportedFrom
    {
        get; set;
    }
    public AudioIdentity? SourceIdentity
    {
        get; set;
    }
    public AudioIdentity? Owned
    {
        get; set;
    }
    public string Name { get; set; } = "";
    public string? Cover
    {
        get; set;
    }
    public string? Symbol
    {
        get; set;
    }
    public string? Tint
    {
        get; set;
    }
    public string Group { get; set; } = "我的音效";
    public string Notes {get;set;}="";
    public bool Pinned {get;set;}
    public string Hotkey { get; set; } = "";
    public long LastPlayed
    {
        get; set;
    }
    public bool Star
    {
        get; set;
    }
    public double Duration
    {
        get; set;
    }
    private double gain = 1;
    public double Gain
    {
        get => Volatile.Read(ref gain); set => Volatile.Write(ref gain, value);
    }
    public static Clip From(string file, string group = "我的音效")
    {
        using var r = new AudioFileReader(file);
        return new Clip { File = file, Name = Path.GetFileNameWithoutExtension(file), Duration = r.TotalTime.TotalSeconds, Group = group };
    }
}
public sealed partial class Library
{
    public List<Clip> Clips { get; set; } = new();
    public List<TrashEntry> Trash { get; set; } = new();
    public void Export(string dest)
    {
        if (new[] { Config, Config + ".bak" }.Contains(Path.GetFullPath(dest), StringComparer.OrdinalIgnoreCase))
            throw new IOException("请选择配置文件以外的位置");
        File.WriteAllText(dest, JsonSerializer.Serialize(new
        {
            LibraryVersion,
            Clips = Clips.Select(c => new { c.File, c.Name, c.Group, c.Hotkey, c.LastPlayed, c.Star, c.Duration, c.Gain, c.Cover, c.Symbol, c.Tint })
        }, new JsonSerializerOptions { WriteIndented = true }));
    }
    private volatile float monitor = .65f;
    public float Monitor
    {
        get => monitor; set => monitor = value;
    }
    private volatile float send = .7f;
    public float Send
    {
        get => send; set => send = value;
    }
    private volatile float app = .55f;
    public float App
    {
        get => app; set => app = value;
    }
    private volatile bool block = false;
    public bool Block
    {
        get => block; set => block = value;
    }
    volatile int appPolicy=-1,clipPolicy=-1;
    public bool? BlockApp { get=>appPolicy switch {0=>false,1=>true,_=>null}; set=>appPolicy=value==null?-1:value.Value?1:0; }
    public bool? BlockFx { get=>clipPolicy switch {0=>false,1=>true,_=>null}; set=>clipPolicy=value==null?-1:value.Value?1:0; }
    private volatile float returnVolume = .15f;
    public float ReturnVolume
    {
        get => returnVolume;
        set => returnVolume = Math.Clamp(value, 0, 1);
    }
    public Dictionary<string,float> AppLevels {get;set;}=new();
    public List<string> Favorites {get;set;}=new();
    public string LastApp {get;set;}="";
    public double? MiniX {get;set;}
    public double? MiniY {get;set;}
    public double MiniAlpha {get;set;}=1;
    public bool MiniLock {get;set;}
    public bool MiniSmall {get;set;}
    public bool SetupSeen { get; set; }
    private volatile bool normalize = true;
    public bool Normalize
    {
        get => normalize; set => normalize = value;
    }
    public bool Motion { get; set; } = true;
    public bool Tray { get; set; } = true;
    public bool ClipHotkeys { get; set; } = true;
    public bool ClickPause { get; set; } = true;
    public bool ListMode
    {
        get; set;
    }
    public string Appearance { get; set; } = "跟随系统";
    public string Palette { get; set; } = "鸢尾紫";
    public int LibraryVersion
    {
        get; set;
    }
    private volatile bool repeat;
    public bool Repeat
    {
        get => repeat; set => repeat = value;
    }
    private volatile string output = "";
    public string Output
    {
        get => output; set => output = value;
    }
    private volatile OutputRoute route = OutputRoute.Both;
    [System.Text.Json.Serialization.JsonIgnore]
    public OutputRoute Route
    {
        get => route; set => route = value;
    }
    public string Mode
    {
        get => Route switch { OutputRoute.Headphones => "仅耳机", OutputRoute.Microphone => "仅麦克风", _ => "双路" };
        set => Route = value switch { "仅耳机" => OutputRoute.Headphones, "仅麦克风" => OutputRoute.Microphone, _ => OutputRoute.Both };
    }
    public string Panic { get; set; } = "Ctrl+Alt+Pause";
    public string Ptt { get; set; } = "";
    public static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Ripple");
    public static string Config => Path.Combine(Root, "library.json");
    public static Library Load(string? path = null)
    {
        string f = path ?? Config;
        var l = path == null ? RecoverLocal(f) : File.Exists(f) ? ReadFile(f) : new Library();
        if (l.LibraryVersion < 2)
        {
            // Only migrate the original bundled paths. User files with identical names elsewhere stay untouched.
            string[] names = ["01 气泡弹出.wav", "02 星际穿梭.wav", "03 相机快门.wav", "04 掌声响起.wav", "05 木鱼轻敲.wav", "06 雨落窗边.wav", "07 电台杂讯.wav", "08 倒带滑音.wav"];
            var legacy = names.Select(n => Path.Combine(AppContext.BaseDirectory, n)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            l.Clips.RemoveAll(c => legacy.Contains(c.File));
            l.LibraryVersion = 2;
            if (path == null && File.Exists(f))
                l.Save();
        }
        return l;
    }
}
public static class Devices
{
    public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "RippleMic");
    public static string Bus => Path.Combine(Folder, "bus.bin");
    public static string Installed
    {
        get
        {
            try
            {
                using var d = JsonDocument.Parse(File.ReadAllText(Path.Combine(Folder, "installation.json")));
                return d.RootElement.GetProperty("device").GetString()!;
            }
            catch { return ""; }
        }
    }
    public static List<Device> All(DataFlow flow)
    {
        using var e = new MMDeviceEnumerator();
        var list = new List<Device>();
        foreach (var d in e.EnumerateAudioEndPoints(flow, DeviceState.Active))
            using (d)
                list.Add(new(d.ID, d.FriendlyName));
        return list;
    }
    public static Process? Setup(string action, string device)
    {
        string guid = Guid.Parse(device.Substring(device.LastIndexOf('{'))).ToString("B");
        var ps = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
        var p = new ProcessStartInfo(ps) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden };
        foreach (var a in new[] { "-NoProfile", "-NonInteractive", "-File", Path.Combine(AppContext.BaseDirectory, "mic", "MicSetup.ps1"), "-Action", action, "-Device", guid })
            p.ArgumentList.Add(a);
        return Process.Start(p);
    }
}
public record Device(string Id, string Name)
{
    public override string ToString() => Name;
}
public sealed unsafe class BusWriter : IDisposable
{
    MemoryMappedFile map; MemoryMappedViewAccessor view; byte* p; IntPtr sender;
    public BusWriter(string file)
    {
        using var fs = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete);
        if (fs.Length != 262208)
        {
            fs.Dispose();
            throw new InvalidDataException("混音缓冲区大小异常");
        }
        map = MemoryMappedFile.CreateFromFile(fs, null, 0, MemoryMappedFileAccess.ReadWrite, HandleInheritability.None, true);
        view = map.CreateViewAccessor();
        view.SafeMemoryMappedViewHandle.AcquirePointer(ref p);
        *(long*)(p + 8) = 0;
        *(long*)(p + 24) = 0;
        *(long*)(p + 32) = 0;
        new Span<byte>(p + 64, 262144).Clear();
        *(long*)p = 1920;
        Interlocked.Increment(ref *(int*)(p + 16));
    }
    public void Write(float[] data, bool block, long voice = 0, long extra = 0)
    {
        if (data.Length != 480)
            throw new ArgumentException("发送帧长度必须是 480");
        if (sender == IntPtr.Zero)
        {
            sender = Win.OpenSender((IntPtr)p);
            if (sender == IntPtr.Zero)
                throw new IOException("无法启动麦克风发送保护");
        }
        Volatile.Write(ref *(long*)(p + 32), extra);
        Volatile.Write(ref *(long*)(p + 24), voice);
        fixed (float* first = data)
            Win.WriteSender(sender, (IntPtr)first, block ? 1 : 0);
    }
    public void Dispose()
    {
        if (p == null)
            return;
        if (sender != IntPtr.Zero)
            Win.CloseSender(sender);
        Volatile.Write(ref *(long*)(p + 8), 0);
        Volatile.Write(ref *(long*)(p + 24), 0);
        Volatile.Write(ref *(long*)(p + 32), 0);
        new Span<byte>(p + 64, 262144).Clear();
        view.SafeMemoryMappedViewHandle.ReleasePointer();
        p = null;
        view.Dispose();
        map.Dispose();
    }
}
internal static class Win
{
    [DllImport("RippleCapture")] internal static extern IntPtr OpenSender(IntPtr p);
    [DllImport("RippleCapture")] internal static extern void WriteSender(IntPtr sender, IntPtr samples, int block);
    [DllImport("RippleCapture")] internal static extern void CloseSender(IntPtr sender);
    [DllImport("RippleCapture")] internal static extern int OpenTap(uint pid, out IntPtr tap);
    [DllImport("RippleCapture")] internal static extern int Pull(IntPtr tap, [Out] float[] data, int cap);
    [DllImport("RippleCapture")] internal static extern void CloseTap(IntPtr tap);
    [DllImport("RippleCapture")] internal static extern IntPtr ClockStart();
    [DllImport("kernel32")] internal static extern bool SetWaitableTimer(IntPtr h, ref long due, int period, IntPtr cb, IntPtr state, bool resume);
    [DllImport("kernel32")] internal static extern uint WaitForSingleObject(IntPtr h, uint ms);
    [DllImport("kernel32")] internal static extern bool CloseHandle(IntPtr h);
    [DllImport("ole32")] internal static extern int CoInitializeEx(IntPtr p, int mode);
    [DllImport("ole32")] internal static extern void CoUninitialize();
    [DllImport("user32")] internal static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
}
public sealed class Tap : IDisposable
{
    IntPtr handle;
    readonly float[] temp = new float[16384], queue = new float[32768]; int start, count; bool ready;
    readonly Process source; public bool Exited => source.HasExited;
    public Tap(int id)
    {
        source = Process.GetProcessById(id);
        try
        {
            _ = source.HasExited;
            Marshal.ThrowExceptionForHR(Win.OpenTap((uint)id, out handle));
        }
        catch { source.Dispose(); throw; }
    }
    public int Read(float[] dest)
    {
        int n = Win.Pull(handle, temp, temp.Length);
        Marshal.ThrowExceptionForHR(n);
        if (count + n > 4800)
        {
            start = 0;
            count = 0;
        }
        for (int i = Math.Max(0, n - 3840); i < n; i++)
            queue[(start + count++) & 32767] = temp[i];
        if (!ready && count < 1440)
        {
            Array.Clear(dest);
            return n;
        }
        ready = true;
        int len = Math.Min(dest.Length, count);
        for (int i = 0; i < len; i++)
            dest[i] = queue[(start + i) & 32767];
        start = (start + len) & 32767;
        count -= len;
        Array.Clear(dest, len, dest.Length - len);
        return n;
    }
    public void Dispose()
    {
        if (handle != IntPtr.Zero)
        {
            Win.CloseTap(handle);
            handle = IntPtr.Zero;
        }
        source.Dispose();
    }
}
public sealed class Decoder : IDisposable
{
    readonly AudioFileReader r; ISampleProvider src;
    public double Seconds => r.TotalTime.TotalSeconds;
    public int Channels => r.WaveFormat.Channels;
    public Decoder(string path)
    {
        r = new(path);
        try
        {
            src = Build();
        }
        catch { r.Dispose(); throw; }
    }
    ISampleProvider Build()
    {
        ISampleProvider x = r;
        if (Channels is not (1 or 2))
            throw new NotSupportedException("请使用单声道或立体声音频");
        return x.WaveFormat.SampleRate == 48000 ? x : new WdlResamplingSampleProvider(x, 48000);
    }
    public void Seek(double seconds)
    {
        r.CurrentTime = TimeSpan.FromSeconds(Math.Clamp(seconds, 0, Seconds));
        src = Build();
    }
    public int Read(float[] data, int count) => src.Read(data, 0, count);
    public void Dispose() => r.Dispose();
}
public sealed class Engine : IDisposable
{
    public volatile Library Lib;
    public volatile Clip? Current;
    public volatile bool Paused;
    public volatile int Selected;
    public volatile float AppPeak, Peak, ClipPeak, MonitorPeak, SendPeak;
    public volatile bool Active, Connected;
    public volatile string? Error;
    public double Position;
    int SeekMs = -1;
    public readonly record struct Transport(Clip? Item, bool Paused, double Time, int Generation);
    public Transport Snapshot()
    {
        lock (gate)
            return new(Current, Paused, Position, revision);
    }
    public void Seek(double t)
    {
        lock (gate)
        {
            if (Current == null)
                return;
            Position = Math.Clamp(t, 0, Current.Duration);
            SeekMs = (int)(Position * 1000);
        }
    }
#if RIPPLE_TESTS
    public string? TestBus;
    public Action<float[]>? Probe;
    internal Action<byte[]>? MonitorProbe;
#endif
    public Action? TransportChanged;
    public volatile bool ForegroundUpdates;
    public volatile byte PttKey;
    readonly object gate = new();
    Thread? worker;
    volatile bool quit; int revision;
    public Engine(Library l)
    {
        Lib = l;
    }
    public void Play(Clip c)
    {
        lock (gate)
        {
            Paused = false;
            Current = c;
            SeekMs = -1;
            revision++;
            Position = 0;
            Wake();
        }
    }
    public void Share(int pid)
    {
        lock (gate)
        {
            Selected = pid;
            Wake();
        }
    }
    public void StopClip()
    {
        lock (gate)
        {
            Current = null;
            Paused = false;
            Position = 0;
            SeekMs = -1;
            revision++;
        }
    }
    public volatile bool Muted, PttDown;
    public void SetMute(bool value)
    {
        lock (gate) { Muted = value; if (value) Wake(); }
    }
    long voice, enhanced;
    public long Voice => Volatile.Read(ref voice);
    public void SetVoice(long word, long extra = 0)
    {
        lock (gate)
        {
            Volatile.Write(ref enhanced, extra);
            Volatile.Write(ref voice, word);
            if (word != 0) Wake();
        }
    }
    public void Stop()
    {
        lock (gate)
        {
            Volatile.Write(ref voice, 0);
            Selected = 0;
            StopClip();
        }
    }
    void Wake()
    {
        if (worker == null)
        {
            worker = new Thread(Run) { IsBackground = true, Name = "Ripple mixer", Priority = ThreadPriority.AboveNormal };
            worker.Start();
        }
    }
    void Run()
    {
        int hr = Win.CoInitializeEx(IntPtr.Zero, 0);
        try
        {
            Pump();
        }
        catch (Exception e) { Muted = false; Error = e.Message; Stop(); }
        finally
        {
            if (hr >= 0)
                Win.CoUninitialize();
            lock (gate)
            {
                PttDown = Active = Connected = false;
                Peak = AppPeak = ClipPeak = MonitorPeak = SendPeak = 0;
                worker = null;
                if (!quit && (Muted || Voice != 0 || Selected != 0 || Current != null && !Paused))
                    Wake();
            }
            TransportChanged?.Invoke();
        }
    }
    void Pump()
    {
        var app = new float[480];
        var clip = new float[960];
        var send = new float[480];
        var local = new byte[960 * 4];
        int rev = -1, pid = 0, tail = 0, deviceCheck = 0;
        Clip? item = null;
        ProcessSource? tap = null;
        ClipSource? reader = null;
        MonitorOutput? monitor = null;
        BusWriter? bus = null;
        int retryMonitor = 0;
        int updates = 0;
        byte pressed = 0;
        float rms = .0225f, autoGain = 1;
        var timer = Win.ClockStart();
        var time = Stopwatch.StartNew();
        long due = 0;
        try
        {
            while (!quit)
            {
                due += 100000;
                long delay = time.Elapsed.Ticks - due;
                if (delay < 0)
                {
                    if (timer != IntPtr.Zero && Win.SetWaitableTimer(timer, ref delay, 0, IntPtr.Zero, IntPtr.Zero, false))
                        Win.WaitForSingleObject(timer, 50);
                    else
                        Thread.Sleep((int)(-delay / 10000));
                }
                else if (delay > 400000)
                    due = time.Elapsed.Ticks;
                bool changed, playing;
                int seek;
                double cursor;
                lock (gate)
                {
                    changed = rev != revision;
                    if (changed)
                    {
                        item = Current;
                        rev = revision;
                    }
                    playing = item != null && !Paused;
                    seek = playing ? SeekMs : -1;
                    if (playing)
                        SeekMs = -1;
                    cursor = Position;
                }
                if (changed)
                {
                    reader?.Dispose();
                    reader = null;
                    rms = .0225f;
                    autoGain = 1;
                    monitor?.Clear();
                    retryMonitor = 0;
                }
                if (pid != Selected)
                {
                    tap?.Dispose();
                    tap = null;
                    pid = Selected;
                    if (pid != 0)
                        tap = new ProcessSource(pid);
                }

                long voiceWord = Voice;
                if (!playing && pid == 0 && tail <= 0 && voiceWord == 0 && !Muted)
                    break;
                Active = true;
                if (tap != null)
                {
                    try
                    {
                        tap.Read(app);
                    }
                    catch (Exception ex)
                    {
                        lock (gate)
                            if (Selected == pid)
                            {
                                Error = "无法采集该进程 · " + ex.Message;
                                Selected = 0;
                            }
                        Array.Clear(app);
                    }
                    if (pid != Selected)
                        continue;
                }
                else
                    Array.Clear(app);
                int read = 0, channels = 1;
                if (playing)
                {
                    try
                    {
                        if (seek >= 0)
                        {
                            cursor = seek / 1000d;
                            reader?.Dispose();
                            reader = null;
                            monitor?.Clear();
                        }
                        reader ??= new ClipSource(item!.File, cursor, Lib);
                        read = reader.Read(clip, out channels, ref cursor);
                        if (read == 0 && Lib.Repeat && cursor > 0 && cursor >= item!.Duration - .05)
                        {
                            reader.Dispose();
                            reader = new ClipSource(item.File, 0, Lib);
                            cursor = 0;
                            read = -1;
                        }
                        if (read > 0)
                        {
                            cursor += read / 48000d;
                            tail = 10;
                        }
                    }
                    catch (Exception ex) { Error = ex.Message; read = 0; }
                    lock (gate)
                    {
                        if (rev != revision || Paused || SeekMs >= 0)
                            continue;
                        if (read == 0)
                        {
                            Current = null;
                            Position = 0;
                            rev = ++revision;
                        }
                        else
                            Position = cursor;
                    }
                    if (read == 0)
                    {
                        item = null;
                        playing = false;
                        reader?.Dispose();
                        reader = null;
                    }
                }
                if (!playing && tail > 0)
                    tail--;
                var route = Lib.Route;
                bool toMic = route != OutputRoute.Headphones && playing;
                bool listen = route != OutputRoute.Microphone && playing;
                bool media = toMic || pid != 0;
                bool live = Muted || media || voiceWord != 0;
                if (live && bus == null && deviceCheck-- <= 0)
                {
                    deviceCheck = 100;
                    string? file = null;
#if RIPPLE_TESTS
                    file = TestBus;
#endif
                    try
                    {
                        if (file != null || Devices.Installed != "")
                            bus = new BusWriter(file ?? Devices.Bus);
                        else
                            Error = "未绑定麦克风，请在偏好设置中安装扩展";
                    }
                    catch (Exception ex) { Error = "发送失败 · " + ex.Message; }
                    if (bus == null) Muted = false;
                    if (bus == null && voiceWord != 0)
                        Interlocked.CompareExchange(ref voice, 0, voiceWord);
                }
                Connected = bus != null && live;
                if (monitor != null && (!listen && playing || Lib.Output != monitor.Id || !playing && tail <= 0))
                {
                    monitor.Dispose();
                    monitor = null;
                }
                if (listen && monitor == null && retryMonitor-- <= 0)
                    monitor = new MonitorOutput(Lib.Output, message => Error = message);
                float peak = 0, ap = 0, cp = 0, mp = 0, sp = 0;
                // Keep the stereo monitor independent of the mono microphone processor.
                float gain = (float)(item?.Gain ?? 1), localGain = gain * Lib.Monitor;
                float target = 1;
                float appVolume = Lib.App, sendVolume = Lib.Send;
                if (toMic && Lib.Normalize && read > 0)
                {
                    float sum = 0;
                    for (int j = 0; j < read; j++)
                    {
                        float x = channels == 1 ? clip[j] : (clip[j * 2] + clip[j * 2 + 1]) * .5f;
                        sum += x * x;
                    }
                    if (sum > .0001f)
                    {
                        float power = sum / read;
                        rms += (power > rms ? .18f : .012f) * (power - rms);
                    }
                    target = Math.Clamp(.15f / MathF.Sqrt(rms), .15f, 3f);
                }
                float delta = (target - autoGain) / 480f;
                var output = MemoryMarshal.Cast<byte, float>(local.AsSpan());
                for (int j = 0; j < 480; j++)
                {
                    float l = j < read ? clip[j * channels] : 0, r = channels == 2 && j < read ? clip[2 * j + 1] : l;
                    float left = listen ? Math.Clamp(l * localGain, -1, 1) : 0, right = listen ? Math.Clamp(r * localGain, -1, 1) : 0;
                    output[j * 2] = left;
                    output[j * 2 + 1] = right;
                    mp = Math.Max(mp, Math.Max(Math.Abs(left), Math.Abs(right)));
                    float a = app[j] * appVolume;
                    float fx = toMic ? (l + r) * .5f * gain * sendVolume * (autoGain + delta * (j + 1)) : 0;
                    float v = a + fx;
                    // Soft knee only near overload when the app and clip overlap.
                    if (Math.Abs(v) > .94f)
                        v = MathF.CopySign(.94f + .06f * MathF.Tanh((Math.Abs(v) - .94f) / .06f), v);
                    send[j] = v;
                    ap = Math.Max(ap, Math.Abs(a));
                    cp = Math.Max(cp, Math.Abs(fx));
                    sp = Math.Max(sp, Math.Abs(v));
                }
                autoGain = target;
                peak = Math.Max(mp, sp);
                Peak = Math.Max(peak, Peak * .91f);
                AppPeak = pid == 0 ? 0 : Math.Max(ap, AppPeak * .91f);
                ClipPeak = toMic ? Math.Max(cp, ClipPeak * .91f) : 0;
                MonitorPeak = listen ? Math.Max(mp, MonitorPeak * .91f) : 0;
                SendPeak = live ? Math.Max(sp, SendPeak * .91f) : 0;
                if (pid != Selected)
                    continue;
                bool request = media && bus != null;
                if (pressed != 0 && (!request || pressed != PttKey))
                {
                    Win.keybd_event(pressed, 0, 2, 0);
                    PttDown = false;
                    pressed = 0;
                }
                if (bus != null)
                {
                    bus.Write(send, Muted || (Lib.BlockApp ?? Lib.Block) && pid != 0 || (Lib.BlockFx ?? Lib.Block) && toMic, voiceWord, Volatile.Read(ref enhanced));
                    if (!live && tail <= 0)
                    {
                        bus.Dispose();
                        bus = null;
                        deviceCheck = 0;
                    }
                }
                byte key = PttKey;
                if (request && key != 0 && pressed == 0)
                {
                    PttDown = true;
                    pressed = key;
                    Win.keybd_event(pressed, 0, 0, 0);
                }
#if RIPPLE_TESTS
                Probe?.Invoke(send);
#endif
                if (ForegroundUpdates && (changed || ++updates >= (media || playing ? 4 : 25) || (!playing && tail == 9)))
                {
                    updates = 0;
                    TransportChanged?.Invoke();
                }
#if RIPPLE_TESTS
                if (listen && read > 0)
                    MonitorProbe?.Invoke(local);
#endif
                if (monitor != null && (read > 0 || !playing))
                {
                    try
                    {
                        monitor.Push(listen ? local : null);
                    }
                    catch (Exception ex)
                    {
                        Error = ex.Message;
                        monitor.Dispose();
                        monitor = null;
                        retryMonitor = 200;
                    }
                }
            }
        }
        finally
        {
            if (pressed != 0)
                Win.keybd_event(pressed, 0, 2, 0);
            if (timer != IntPtr.Zero)
                Win.CloseHandle(timer);
            bus?.Dispose();
            tap?.Dispose();
            reader?.Dispose();
            monitor?.Dispose();
        }
    }
    public void Pause()
    {
        lock (gate)
        {
            if (Current == null)
                return;
            Paused = !Paused;
            if (Paused)
                SeekMs = (int)(Position * 1000);
            else
                Wake();
        }
    }
    public void Dispose()
    {
        quit = true;
        Stop();
        worker?.Join(5500);
    }
}

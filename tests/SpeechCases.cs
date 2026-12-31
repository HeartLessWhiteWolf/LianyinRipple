namespace Ripple;

internal static class SpeechCases
{
    // Opt-in only: capture arrays stay in RAM. Inject a quiet pilot on the
    // normal bus, never through a speaker. The RAW branch must not see it.
    public static int Hardware(string log)
    {
        File.WriteAllText(log,"");
        void Log(string s) => File.AppendAllText(log,s+"\n");
        try
        {
            using var raw = new RawMic();
            using var e = new MMDeviceEnumerator();
            using var device = e.GetDevice("{0.0.1.00000000}."+Devices.Installed);
            using var normal = new WasapiCapture(device,true,40) { WaveFormat=WaveFormat.CreateIeeeFloatWaveFormat(48000,1) };
            var processed=new List<float>();
            normal.DataAvailable+=(_,a)=>{lock(processed)processed.AddRange(MemoryMarshal.Cast<byte,float>(a.Buffer.AsSpan(0,a.BytesRecorded)));};
            normal.StartRecording();
            var samples=new float[4096];
            const int pilot=1120;
            static double Amplitude(List<float> input,int rate)
            {
                double x=0,y=0;
                for(int i=0;i<input.Count;i++){
                    double a=2*Math.PI*pilot*i/rate;
                    x+=input[i]*Math.Cos(a);y+=input[i]*Math.Sin(a);
                }
                return 2*Math.Sqrt(x*x+y*y)/Math.Max(1,input.Count);
            }
            static double Rms(List<float> x) => Math.Sqrt(x.Sum(v=>(double)v*v)/Math.Max(1,x.Count));
            using var engine=new Engine(new Library());
            // The DSP volume at zero must suppress the original even without sharing.
            engine.SetVoice(new Tone(Gain:0).Pack());
            var original=new List<float>();
            void Read(int ms){
                var clock=Stopwatch.StartNew();
                while (clock.ElapsedMilliseconds<ms) {
                    int n=raw.Read(samples);
                    original.AddRange(samples.AsSpan(0,n));
                }
            }
            Read(400);
            original.Clear();
            lock(processed)processed.Clear();
            Read(1100);
            bool ok;
            lock(processed){
                Log($"DSP gain=0, processed RMS {Rms(processed):F8}, RAW RMS {Rms(original):F8}, frames {processed.Count}/{original.Count}");
                ok=processed.Count>43000 && original.Count>15000 && Rms(processed)<.00001 && engine.Connected;
            }
            engine.SetMute(true);
            engine.SetVoice(0);
            Read(300);
            lock(processed)processed.Clear();
            using(var monitor=new RawMic(2)){
                var frame=new float[8192];
                int count=0;
                for(int n=0;n<45;n++){
                    var length=monitor.Read(frame);
                    count+=length;
                    if(frame.Take(length).Any(x=>Math.Abs(x)>.0001f))ok=false;
                }
                Log($"Mute monitor {count} frames");
                ok &= count>8000;
            }
            using(var mic48=new RawMic(1))
            using(var dsp=new MonitorDsp()){
                var t=Tone.Presets["自然人声"];
                var f=new float[8192]; int count=0;
                for(int n=0;n<30;n++){
                    int size=mic48.Read(f);count+=size;
                    dsp.Apply(f,size,t.Pack(),t.Extra());
                    if(!f.Take(size).All(float.IsFinite))ok=false;
                }
                ok &= count>5000;
                Log($"RAW + DSP monitor {count} frames");
            }
            engine.SetMute(false);
            engine.Stop();
            engine.Dispose();
            using(var writer=new BusWriter(Devices.Bus)){
                var tone=new float[480];
                int index=0;
                long control=Tone.Presets["机器人"].Pack();
                var clock=Stopwatch.StartNew();
                original.Clear();
                lock(processed)processed.Clear();
                for(int k=0;k<165;k++){
                    for(int j=0;j<480;j++)tone[j]=.012f*MathF.Sin((float)(2*Math.PI*pilot*index++/48000));
                    writer.Write(tone,false,control);
                    int n=raw.Read(samples);
                    if(k==34){original.Clear();lock(processed)processed.Clear();}
                    original.AddRange(samples.AsSpan(0,n));
                    if(clock.ElapsedMilliseconds>3600)throw new TimeoutException("Raw capture timeout");
                }
            }
            normal.StopRecording();
            lock(processed){
                double a=Amplitude(processed,48000),b=Amplitude(original,16000);
                Log($"Robot + test signal, processed {a:F7}, RAW {b:F7}, frames {processed.Count}/{original.Count}");
                ok &= processed.Count>40000 && original.Count>14000 && a>.007 && b<a/15;
            }
            Log(ok?"PASS":"FAIL");
            return ok?0:1;
        }
        catch(Exception ex){Log(ex.ToString());return 1;}
    }
    public static int Offline(string path)
    {
        File.WriteAllText(path,"");
        void Log(string s) => File.AppendAllText(path,s + "\n");
        try
        {
            string[] words = ["文森特卡索", "周望军", "朱丽楠", "蒋友伯", "女儿", "法国", "见面会", "落实"];
            var rules = words.Select(p => new SpeechRule(p,SpeechAction.StopClip, Cooldown:0)).ToArray();
            rules[0]=rules[0] with {Phrase="开始测试",Aliases=words[0],Sensitivity=55};
            var heard = new HashSet<string>();
            using var recognizer = new KeywordListener(rules,50);
            Action<SpeechRule> hit = r => { Log("Match " + r.Phrase); heard.Add(r.Phrase); };
            recognizer.Accept(new float[48000],hit);
            if (heard.Count != 0) throw new Exception("silence triggered a rule");
            string dir = Directory.GetDirectories("native/bin/kws","sherpa-onnx-kws-zipformer-zh-en-3M-*").Single();
            var timer = Stopwatch.StartNew();
            int samples=0;
            foreach(string wav in Directory.GetFiles(Path.Combine(dir,"test_wavs"),"zh_*.wav").Order())
            {
                Log(Path.GetFileName(wav));
                using var reader = new AudioFileReader(wav);
                if (reader.WaveFormat.SampleRate!=16000 || reader.WaveFormat.Channels!=1) throw new Exception("wrong fixture format");
                var buf = new float[4096];
                int n;
                while ((n=reader.Read(buf,0,buf.Length))>0)
                {
                    samples+=n;
                    recognizer.Accept(buf.AsSpan(0,n),hit);
                }
                recognizer.Accept(new float[16000],hit);
            }
            Log($"Detected {heard.Count} distinct keywords, {samples/16000d:F1}s of speech in {timer.Elapsed.TotalSeconds:F2}s");
            if(heard.Count<4) throw new Exception("too few matching phrases");
            Log("PASS");
            return 0;
        }
        catch(Exception e){ Log(e.ToString());return 1; }
    }
}

public partial class Shell
{
    async Task VoiceCases(string temp, Action<bool,string> check, Func<string,Task> snap)
    {
        StopAll();
        Toast.Visibility = Visibility.Collapsed;
        check(speech == null && audio.Voice == 0, "no listening or DSP by default");
        check(Mandarin.Phones("周望军") == "zh ōu w àng j ūn" && Mandarin.Phones("音乐") == "y īn y uè" && Mandarin.Phones("A?") == null, "Mandarin pronunciation lookup");
        Go(Screen.Voice);
        await snap("voice");
        ChooseVoice(Ripple.Tone.Custom);
        lib.CustomTone = new Ripple.Tone(-4,3,30,50);
        Go(Screen.Voice);
        await snap("voice-custom");
        var wave = Enumerable.Range(0,16000).Select(i => .1f*MathF.Sin(i*.1f)).ToArray();
        foreach (var tone in Ripple.Tone.Presets.Values)
        {
            var frames = wave.ToArray();
            using var dsp=new MonitorDsp();
            dsp.Apply(frames,frames.Length,tone.Pack(),tone.Extra(),16000);
            check(frames.All(float.IsFinite) && frames.All(x => Math.Abs(x)<=1) && frames.Zip(wave,(a,b)=>Math.Abs(a-b)).Average()>(tone==Ripple.Tone.Presets["自然人声"]?.001:.01), "audition modifies voice safely: " + tone);
        }
        var rule = new SpeechRule("全体起立",SpeechAction.Play,lib.Clips.First().File);
        lib.Rules = [rule, new("开启机器人", SpeechAction.ChangeVoice, "机器人"),new("恢复原声",SpeechAction.Original),new("停止音效",SpeechAction.StopClip)];
        using (var listener = new KeywordListener(lib.Rules.ToArray(),50))
            check(listener.Allow(0,1000) && !listener.Allow(0,2999) && listener.Allow(1,3000) && listener.Allow(0,4000),"independent cooldowns");
        var config = Path.Combine(temp,"voice.json");
        var snapshot = lib.Snapshot();
        snapshot.Save(config);
        var copy = Library.Load(config);
        check(copy.Rules.SequenceEqual(lib.Rules) && copy.CustomTone==lib.CustomTone, "speech and custom preset roundtrip");
        var ready = new TaskCompletionSource();
        using(var child = new SpeechSession(lib.Rules.ToArray(),50,true))
        {
            var listen = child.Listen(()=>ready.TrySetResult(), _=>throw new Exception("unexpected worker action"));
            await Task.WhenAny(ready.Task,listen).WaitAsync(TimeSpan.FromSeconds(8));
            if (listen.IsCompleted) await listen;
            check(child.Ready,"isolated recognizer initialized without opening mic");
            child.Dispose();
            await listen.WaitAsync(TimeSpan.FromSeconds(3));
        }
        lib.Appearance = "深色";
        Restyle();
        Go(Screen.Speech);
        await snap("speech");
        EditRule(rule);
        await snap("speech-edit");
        Dismiss();
        lib.Route = OutputRoute.Microphone;
        lib.Monitor=0;
        audio.PttKey=0;
        ExecuteRule(rule);
        check(audio.Current == lib.Clips[0], "voice can play a library clip");
        ExecuteRule(lib.Rules[3]);
        check(audio.Current == null,"voice can stop clip");
        voiceInstalled=true;
        micName="Test mic";
        ExecuteRule(lib.Rules[1]);
        await Task.Delay(230);
        check(audio.Connected && audio.Voice == Ripple.Tone.Presets["机器人"].Pack() && audio.Selected==0,"DSP active with no music or clip");
        using(var bus = new FileStream(audio.TestBus!,FileMode.Open,FileAccess.Read,FileShare.ReadWrite | FileShare.Delete))
        {
            bus.Position = 24;
            using var reader = new BinaryReader(bus);
            check(reader.ReadInt64()==audio.Voice,"voice preset reaches shared control word");
            check(reader.ReadInt64()==lib.ToneNow.Extra(),"extra DSP settings reach aligned header");
        }
        ExecuteRule(lib.Rules[2]);
        check(audio.Voice == 0,"voice can restore original");
        EnableVoice(true);
        StopAll();
        Toast.Visibility = Visibility.Collapsed;
        await Task.Delay(200);
        check(audio.Voice==0 && !audio.Connected && speech==null,"panic disarms voice");
        audio.SetMute(true);
        await Task.Delay(190);
        StopAll();
        await Task.Delay(120);
        using(var stream=new FileStream(audio.TestBus!,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
        {
            stream.Position=20;
            using var reader=new BinaryReader(stream);
            check(audio.Connected && audio.Muted && reader.ReadInt32()!=0 && !audio.PttDown,"standalone mute survives panic without holding PTT");
        }
        audio.SetMute(false);
        await Task.Delay(220);
        check(!audio.Connected&&!audio.Muted,"unmute releases idle bus");
    }
}

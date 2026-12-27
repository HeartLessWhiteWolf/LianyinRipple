namespace Ripple;

// A bounded two-way queue keeps disk reads, opening files and seeking off
// the 10 ms mixer thread. Each buffer belongs to exactly one side at a time.
internal sealed class ClipSource : IDisposable
{
    private sealed class Block
    {
        public readonly float[] Samples = new float[960];
        public int Channels, Frames;
        public bool Restart;
    }

    private readonly System.Collections.Concurrent.BlockingCollection<Block> free = new(12);
    private readonly System.Collections.Concurrent.ConcurrentQueue<Block> ready = new();
    private readonly CancellationTokenSource stop = new();
    private readonly Task worker;
    private volatile bool finished;
    private string? failure;

    public ClipSource(string path, double start, Library settings)
    {
        for (int i = 0; i < 12; i++)
            free.Add(new Block());
        worker = Task.Factory.StartNew(() => Produce(path, start, settings),
            CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    private void Produce(string path, double start, Library settings)
    {
        try
        {
            using var reader = new Decoder(path);
            if (start > 0)
                reader.Seek(start);
            while (!stop.IsCancellationRequested)
            {
                var block = free.Take(stop.Token);
                block.Channels = reader.Channels;
                block.Restart = false;
                int count = reader.Read(block.Samples, 480 * block.Channels);
                if (count == 0 && settings.Repeat)
                {
                    reader.Seek(0);
                    count = reader.Read(block.Samples, 480 * block.Channels);
                    block.Restart = true;
                }
                if (count == 0)
                    break;
                block.Frames = count / block.Channels;
                ready.Enqueue(block);
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
        }
        catch (Exception e)
        {
            failure = e.Message;
        }
        finally
        {
            finished = true;
        }
    }

    // -1 means the producer is still working. Only zero indicates EOF.
    public int Read(float[] dest, out int channels, ref double cursor)
    {
        channels = 1;
        bool ended = finished;
        if (!ready.TryDequeue(out var block))
        {
            if (!ended)
                return -1;
            if (failure != null)
                throw new IOException(failure);
            return 0;
        }
        channels = block.Channels;
        int frames = block.Frames;
        if (block.Restart)
            cursor = 0;
        Array.Copy(block.Samples, dest, frames * channels);
        free.Add(block);
        return frames;
    }

    public void Dispose()
    {
        stop.Cancel();
        _ = worker.ContinueWith(_ => { free.Dispose(); stop.Dispose(); }, TaskScheduler.Default);
    }
}

// Activation can take seconds. Obsolete requests dispose their result instead
// of ever attaching a previous application's audio to the new selection.
internal sealed class ProcessSource : IDisposable
{
    private readonly Task<Tap> opening;
    public ProcessSource(int pid)
    {
        opening = Task.Run(() => new Tap(pid));
    }
    public bool Read(float[] dest)
    {
        if (!opening.IsCompleted)
        {
            Array.Clear(dest);
            return false;
        }
        var tap = opening.GetAwaiter().GetResult();
        if (tap.Exited)
            throw new IOException("进程已退出，共享已停止");
        tap.Read(dest);
        return true;
    }
    public void Dispose()
    {
        _ = opening.ContinueWith(task =>
        {
            if (task.IsCompletedSuccessfully)
                task.Result.Dispose();
            else
                _ = task.Exception;
        }, TaskScheduler.Default);
    }
}

internal sealed class MonitorOutput : IDisposable
{
    private readonly BufferedWaveProvider queue = new(WaveFormat.CreateIeeeFloatWaveFormat(48000, 2))
    {
        BufferDuration = TimeSpan.FromMilliseconds(160),
        DiscardOnBufferOverflow = true
    };
    private readonly Task open;
    private WasapiOut? output;
    private MMDevice? device;
    private volatile bool stopped;
    private string? failure;
    public string Id
    {
        get;
    }
    public MonitorOutput(string id, Action<string> warn)
    {
        Id = id;
        open = Task.Run(() =>
        {
            try
            {
                using var devices = new MMDeviceEnumerator();
                if (id != "")
                {
                    try
                    {
                        Init(devices.GetDevice(id));
                        return;
                    }
                    catch (Exception)
                    {
                        CloseDevice();
                        warn("所选监听设备不可用，改用系统默认输出");
                    }
                }
                Init(devices.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia));
            }
            catch (Exception e)
            {
                CloseDevice();
                throw new IOException("监听设备不可用 · " + e.Message, e);
            }
        });
    }
    private void Init(MMDevice selected)
    {
        device = selected;
        output = new WasapiOut(selected, AudioClientShareMode.Shared, true, 40);
        output.Init(queue);
        output.PlaybackStopped += (_, e) => { failure = e.Exception?.Message; stopped = true; };
    }
    public void Clear() => queue.ClearBuffer();
    public void Push(byte[]? samples)
    {
        if (samples != null)
            queue.AddSamples(samples, 0, samples.Length);
        if (!open.IsCompleted)
            return;
        open.GetAwaiter().GetResult();
        if (stopped)
            throw new IOException("监听中断 · " + (failure ?? "输出设备已断开"));
        int min = samples == null ? 1 : samples.Length * 4;
        if (queue.BufferedBytes >= min && output!.PlaybackState != PlaybackState.Playing)
            output.Play();
    }
    private void CloseDevice()
    {
        try
        {
            output?.Dispose();
        }
        catch (Exception e) { Debug.WriteLine(e); }
        finally { output = null; device?.Dispose(); device = null; }
    }
    public void Dispose()
    {
        _ = open.ContinueWith(task => { _ = task.Exception; CloseDevice(); }, TaskScheduler.Default);
    }
}

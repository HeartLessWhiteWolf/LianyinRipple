namespace Ripple;

// Preview and WAV export consume exactly the same interleaved 16-bit frames.
// Forward edits stream from the decoder. Only reverse needs a seekable spool.
internal readonly record struct ClipEdit(Clip Clip, double Start, double End, bool Reverse, bool Fade, float Volume, int FadeMs=100)
{
    public int Frames
    {
        get
        {
            double length = End - Start;
            if (!double.IsFinite(length) || Start < 0 || End > Clip.Duration + .05 || length <= 0 || length > 600)
                throw new InvalidDataException("单次剪辑请选取 10 分钟以内的片段");
            return (int)Math.Round(length * 48000);
        }
    }
}

internal sealed class EditedAudio : IWaveProvider, IDisposable
{
    const int Block = 4096;
    readonly Decoder decoder;
    readonly FileStream? spool;
    readonly int channels, frames, ramp;
    readonly ClipEdit edit;
    readonly float[] data;
    readonly CancellationToken cancel;
    int position;
    public WaveFormat WaveFormat { get; }
    public int Position => Volatile.Read(ref position);

    public EditedAudio(ClipEdit edit, CancellationToken cancel = default)
    {
        this.cancel = cancel;
        this.edit = edit;
        frames = edit.Frames;
        cancel.ThrowIfCancellationRequested();
        decoder = new Decoder(edit.Clip.File);
        try
        {
            decoder.Seek(edit.Start);
            channels = decoder.Channels;
            WaveFormat = new WaveFormat(48000, 16, channels);
            data = new float[Block * channels];
            if (edit.Reverse)
            {
                spool = new FileStream(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()),
                    FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 65536, FileOptions.DeleteOnClose);
                int total = 0;
                while (total < frames)
                {
                    cancel.ThrowIfCancellationRequested();
                    int n = decoder.Read(data, Math.Min(Block, frames - total) * channels);
                    if (n == 0) break;
                    spool.Write(MemoryMarshal.AsBytes(data.AsSpan(0, n)));
                    total += n / channels;
                }
                frames = total;
            }
            if (frames == 0) throw new InvalidDataException("选区没有音频");
            ramp = Math.Clamp(frames / 3, 1, Math.Clamp(edit.FadeMs,1,3000)*48);
        }
        catch { Dispose(); throw; }
    }

    public int Read(byte[] buffer, int offset, int count)
    {
        int written = 0;
        int needed = count / WaveFormat.BlockAlign;
        while (needed > 0 && position < frames && !cancel.IsCancellationRequested)
        {
            int take = Math.Min(Math.Min(Block, needed), frames - position);
            if (spool == null)
            {
                take = decoder.Read(data, take * channels) / channels;
                if (take == 0)
                {
                    if (position == 0) throw new InvalidDataException("选区没有音频");
                    break;
                }
            }
            else
            {
                spool.Position = (long)(frames - position - take) * channels * sizeof(float);
                spool.ReadExactly(MemoryMarshal.AsBytes(data.AsSpan(0, take * channels)));
            }
            int bytes = take * WaveFormat.BlockAlign;
            var output = MemoryMarshal.Cast<byte, short>(buffer.AsSpan(offset + written, bytes));
            for (int i = 0; i < take; i++)
            {
                int t = position + i;
                float gain = edit.Fade ? Math.Min(1f, Math.Min(t, frames - 1 - t) / (float)ramp) : 1;
                // Reverse whole frames, never the left/right pair within a frame.
                int source = (edit.Reverse ? take - 1 - i : i) * channels;
                for (int ch = 0; ch < channels; ch++)
                {
                    float sample = Math.Clamp(data[source + ch] * gain * edit.Volume, -1, 1);
                    output[i * channels + ch] = (short)(sample * 32767);
                }
            }
            written += bytes;
            needed -= take;
            Volatile.Write(ref position, position + take);
        }
        return written;
    }

    public void Dispose()
    {
        spool?.Dispose();
        decoder.Dispose();
    }
}

public partial class Shell
{
    internal static void Cut(Clip c, double start, double end, string output, bool reverse, bool fade, float volume) =>
        Cut(new ClipEdit(c, start, end, reverse, fade, volume), output);

    internal static void Cut(ClipEdit edit, string output)
    {
        string dest = Path.GetFullPath(output);
        if (SamePath(dest, edit.Clip.File) || (edit.Clip.ImportedFrom != null && SamePath(dest, edit.Clip.ImportedFrom)))
            throw new IOException("请另存为新文件");
        using var source = new EditedAudio(edit);
        string temp = dest + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var writer = new WaveFileWriter(temp, source.WaveFormat))
            {
                var buffer = new byte[16384];
                int count;
                while ((count = source.Read(buffer, 0, buffer.Length)) > 0)
                    writer.Write(buffer, 0, count);
            }
            File.Move(temp, dest, true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }
}

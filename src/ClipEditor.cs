namespace Ripple;

public partial class Shell
{
    internal static void Cut(Clip c, double start, double end, string output, bool reverse, bool fade, float volume)
    {
        if (start < 0 || end <= start || end > c.Duration + .05 || end - start > 600)
            throw new InvalidDataException("单次剪辑请选取 10 分钟以内的片段");
        string dest = Path.GetFullPath(output);
        if (SamePath(dest, c.File) || (c.ImportedFrom != null && SamePath(dest, c.ImportedFrom)))
            throw new IOException("请另存为新文件");
        using var decoder = new Decoder(c.File);
        decoder.Seek(start);
        int frames = (int)Math.Round((end - start) * 48000);
        string temp = dest + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var writer = new WaveFileWriter(temp, new WaveFormat(48000, 16, decoder.Channels)))
            {
                WriteCut(decoder, writer, frames, reverse, fade, volume);
            }
            File.Move(temp, dest, true);
        }
        finally
        {
            if (File.Exists(temp))
                File.Delete(temp);
        }
    }

    private static void WriteCut(Decoder input, WaveFileWriter writer, int frames, bool reverse, bool fade, float volume)
    {
        const int block = 4096;
        int channels = input.Channels;
        var data = new float[block * channels];
        using var spool = reverse ? new FileStream(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()),
            FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 65536, FileOptions.DeleteOnClose) : null;
        if (spool != null)
        {
            int total = 0;
            while (total < frames)
            {
                int n = input.Read(data, Math.Min(block, frames - total) * channels);
                if (n == 0)
                    break;
                spool.Write(MemoryMarshal.AsBytes(data.AsSpan(0, n)));
                total += n / channels;
            }
            frames = total;
        }
        int ramp = Math.Clamp(frames / 3, 1, 4800);
        int pos = 0;
        while (pos < frames)
        {
            int count = Math.Min(block, frames - pos);
            if (spool == null)
            {
                count = input.Read(data, count * channels) / channels;
                if (count == 0)
                    break;
            }
            else
            {
                spool.Position = (long)(frames - pos - count) * channels * sizeof(float);
                spool.ReadExactly(MemoryMarshal.AsBytes(data.AsSpan(0, count * channels)));
                // Reverse sample frames, never the left/right pair within a frame.
                for (int i = 0; i < count / 2; i++)
                    for (int ch = 0; ch < channels; ch++)
                    {
                        int a = i * channels + ch, b = (count - 1 - i) * channels + ch;
                        (data[a], data[b]) = (data[b], data[a]);
                    }
            }
            for (int i = 0; i < count; i++)
            {
                float g = fade ? Math.Min(1f, Math.Min(pos + i, frames - 1 - pos - i) / (float)ramp) : 1;
                for (int ch = 0; ch < channels; ch++)
                {
                    int j = i * channels + ch;
                    data[j] = Math.Clamp(data[j] * g * volume, -1, 1);
                }
            }
            writer.WriteSamples(data, 0, count * channels);
            pos += count;
        }
        if (pos == 0)
            throw new InvalidDataException("选区没有音频");
    }
}

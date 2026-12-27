using System.Security.Cryptography;
namespace Ripple;

public sealed record SymbolOption(string Key, string Glyph, string Label);
public partial class Shell
{
    static readonly SymbolOption[] Symbols = [
     new("music","\uE8D6","音乐"),new("mic","\uE720","麦克风"),new("sound","\uE767","音效"),new("game","\uE7FC","游戏"),
  new("camera","\uE722","相机"),new("cloud","\uE753","云 / 雨声"),new("like","\uE8E1","掌声 / 点赞"),new("plane","\uE709","出行")
    ];
    readonly RecentCache<ImageSource?> coverImages = new(128);
    readonly RecentCache<double[]?> coverHsl = new(256);
    readonly HashSet<string> pendingCovers = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<Clip, Grid> coverOverlays = new();
    string CoverDir => Path.Combine(dataRoot, "Covers");
    static SymbolOption SymbolOf(Clip c) => Symbols.FirstOrDefault(s => s.Key == c.Symbol) ?? Symbols[0];
    static SymbolOption SymbolOfKey(string? key) => Symbols.FirstOrDefault(s => s.Key == key) ?? Symbols[0];
    static BitmapImage? LoadPicture(string path, int decodeWidth = 0)
    {
        try
        {
            if (!File.Exists(path))
                return null;
            var b = new BitmapImage();
            b.BeginInit();
            b.CacheOption = BitmapCacheOption.OnLoad;
            b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            if (decodeWidth > 0)
            {
                using var file = File.OpenRead(path);
                var frame = BitmapDecoder.Create(file, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0];
                if (frame.PixelHeight > frame.PixelWidth)
                    b.DecodePixelHeight = decodeWidth;
                else
                    b.DecodePixelWidth = decodeWidth;
            }
            b.UriSource = new Uri(Path.GetFullPath(path), UriKind.Absolute);
            b.EndInit();
            b.Freeze();
            return b;
        }
        catch { return null; }
    }
    ImageSource? CoverImage(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return null;
        if (coverImages.TryGetValue(path, out var cached))
            return cached;
        var result = LoadPicture(path, 96);
        coverImages[path] = result;
        return result;
    }
    bool HasCover(Clip c) => CoverImage(c.Cover) != null;
    static string? CoverExtension(byte[] d)
    {
        if (d.Length >= 8 && d[0] == 0x89 && d[1] == 0x50 && d[2] == 0x4E && d[3] == 0x47)
            return "png";
        if (d.Length >= 3 && d[0] == 0xFF && d[1] == 0xD8 && d[2] == 0xFF)
            return "jpg";
        if (d.Length >= 6 && d[0] == (byte)'G' && d[1] == (byte)'I' && d[2] == (byte)'F')
            return "gif";
        if (d.Length >= 2 && d[0] == (byte)'B' && d[1] == (byte)'M')
            return "bmp";
        return null;
    }
    string? SaveCoverBytes(byte[] data)
    {
        string? ext = CoverExtension(data);
        if (ext == null)
            return null;
        try
        {
            Directory.CreateDirectory(CoverDir);
            string name = Convert.ToHexString(SHA256.HashData(data), 0, 8).ToLowerInvariant() + "." + ext;
            string path = Path.Combine(CoverDir, name);
            if (!File.Exists(path) || new FileInfo(path).Length != data.Length)
                File.WriteAllBytes(path, data);
            return path;
        }
        catch { return null; }
    }
    string? StoreCover(string source)
    {
        try
        {
            if (!File.Exists(source) || new FileInfo(source).Length > 16 * 1024 * 1024 || LoadPicture(source, 96) == null)
                return null;
            return SaveCoverBytes(File.ReadAllBytes(source));
        }
        catch { return null; }
    }
    string? SaveEmbeddedCover(string audioPath)
    {
        try
        {
            using var file = TagLib.File.Create(audioPath);
            var pics = file.Tag.Pictures;
            if (pics == null || pics.Length == 0)
                return null;
            TagLib.IPicture? pick = null;
            foreach (var p in pics)
                if (p.Type == TagLib.PictureType.FrontCover && p.Data != null && p.Data.Count > 0)
                {
                    pick = p;
                    break;
                }
            if (pick == null)
                foreach (var p in pics)
                    if (p.Data != null && p.Data.Count > 0)
                    {
                        pick = p;
                        break;
                    }
            if (pick == null || pick.Data.Count < 32 || pick.Data.Count > 16u * 1024 * 1024)
                return null;
            var bytes = pick.Data.Data;
            return bytes == null ? null : SaveCoverBytes(bytes);
        }
        catch { return null; }
    }
    async Task BackfillCovers()
    {
        var pending = lib.Clips.Where(c => c.Cover == null && File.Exists(c.File)).ToList();
        if (pending.Count == 0)
            return;
        bool updated = false;
        foreach (var c in pending)
        {
            if (closing)
                return;
            if (c.Cover != null || !lib.Clips.Contains(c))
                continue;
            string? stored = await Task.Run(() => ReadEmbedded(c.File));
            if (closing || c.Cover != null || !lib.Clips.Contains(c))
            {
                ReleaseCover(stored);
                continue;
            }
            c.Cover = stored ?? "";
            updated = true;
        }
        if (updated && !closing)
        {
            SaveNow();
            if (page == Screen.Library)
                Fill();
            RefreshHotbar();
        }
    }
    string? ReadEmbedded(string path)
    {
        var file = SaveEmbeddedCover(path);
        return file != null && LoadPicture(file, 96) != null ? file : null;
    }
    internal bool SetClipCover(Clip c, string source)
    {
        string? stored = StoreCover(source);
        if (stored == null)
            return false;
        string old = c.Cover ?? "";
        c.Cover = stored;
        if (old != stored)
            ReleaseCover(old);
        return true;
    }
    internal void ClearClipCover(Clip c)
    {
        string old = c.Cover ?? "";
        c.Cover = "";
        ReleaseCover(old);
    }
    void ReleaseCover(string? old)
    {
        if (string.IsNullOrWhiteSpace(old))
            return;
        if (lib.Clips.Any(x => string.Equals(x.Cover, old, StringComparison.OrdinalIgnoreCase)) || lib.Trash.Any(t => string.Equals(t.Clip.Cover, old, StringComparison.OrdinalIgnoreCase)))
            return;
        if (pendingCovers.Contains(old))
            return;
        coverImages.Remove(old);
        coverHsl.Remove(old);
        try
        {
            string full = Path.GetFullPath(old), root = Path.GetFullPath(CoverDir) + Path.DirectorySeparatorChar;
            if (full.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                File.Delete(full);
        }
        catch { }
    }
    string ClipColor(Clip c)
    {
        if (UI.Colors.Contains(c.Tint))
            return c.Tint!;
        var hsl = CoverHsl(c.Cover);
        return hsl == null ? Accent : Theme.CoverColor(hsl);
    }
    string ClipBackdrop(Clip c) => Theme.TintBackground(ClipColor(c));
    double[]? CoverHsl(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return null;
        if (coverHsl.TryGetValue(path, out var cached))
            return cached;
        double[]? result = null;
        try
        {
            if (CoverImage(path) is BitmapSource src)
                result = DominantHsl(src);
        }
        catch { }
        coverHsl[path] = result;
        return result;
    }
    static double[]? DominantHsl(BitmapSource source)
    {
        BitmapSource src = source.Format == PixelFormats.Bgra32 ? source : new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        int w = src.PixelWidth, h = src.PixelHeight;
        if (w < 1 || h < 1)
            return null;
        var px = new byte[w * h * 4];
        src.CopyPixels(px, w * 4, 0);
        var weight = new double[24];
        var hx = new double[24];
        var hy = new double[24];
        var ss = new double[24];
        var ll = new double[24];
        for (int i = 0; i < px.Length; i += 4)
        {
            double b = px[i] / 255d, g = px[i + 1] / 255d, r = px[i + 2] / 255d;
            if (px[i + 3] < 160)
                continue;
            double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), l = (max + min) / 2, d = max - min;
            if (d < .06 || l < .08 || l > .95)
                continue;
            double s = d / (1 - Math.Abs(2 * l - 1));
            if (s < .10)
                continue;
            double hm = max == r ? ((g - b) / d + 6) % 6 : max == g ? (b - r) / d + 2 : (r - g) / d + 4, hdeg = hm * 60;
            double wt = (.35 + .9 * s) * (1 - .55 * Math.Abs(l - .55) * 2);
            if (wt <= .05)
                continue;
            int k = Math.Min(23, (int)(hdeg / 15));
            double rad = hdeg * Math.PI / 180;
            weight[k] += wt;
            hx[k] += Math.Cos(rad) * wt;
            hy[k] += Math.Sin(rad) * wt;
            ss[k] += s * wt;
            ll[k] += l * wt;
        }
        int best = -1;
        for (int k = 0; k < 24; k++)
            if (weight[k] > 0 && (best < 0 || weight[k] > weight[best]))
                best = k;
        if (best < 0)
            return null;
        double hue = Math.Atan2(hy[best], hx[best]) * 180 / Math.PI;
        if (hue < 0)
            hue += 360;
        return [hue, ss[best] / weight[best], ll[best] / weight[best]];
    }
}

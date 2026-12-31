global using System.Windows;
global using System.Windows.Controls;
global using System.Windows.Media;
global using System.Windows.Media.Animation;
global using System.Windows.Input;
global using System.Windows.Threading;
global using System.Windows.Interop;
global using System.Windows.Media.Imaging;
global using System.Windows.Controls.Primitives;
global using static Ripple.UI;
namespace Ripple;

static class UI
{
    public const string Ink = "#202547", Sub = "#7C84A1", Accent = "#5758EB", Soft = "#EFEEFF", Line = "#E7E9F3";
    static readonly RecentCache<Brush> colors = new(512);
    public static Brush B(string s)
    {
        s = Theme.Resolve(s);
        if (!colors.TryGetValue(s, out var b))
        {
            try
            {
                b = (Brush)new BrushConverter().ConvertFromString(s)!;
            }
            catch (Exception e) { throw new FormatException("颜色值无效: " + s, e); }
            b.Freeze();
            colors[s] = b;
        }
        return b;
    }
    public static TextBlock Txt(string text, double size = 14, string color = Ink, bool bold = false) => new() { Text = text, Foreground = B(color == "White" ? "Paper" : color), FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, FontSize = size, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
    public static TextBlock Icon(string code, double size = 17, string color = Sub) => new() { Text = code, FontFamily = new FontFamily("Segoe Fluent Icons"), FontSize = size, Foreground = B(color == "White" ? "Paper" : color), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
    public static StackPanel Row(params UIElement[] children)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        foreach (var c in children)
            p.Children.Add(c);
        return p;
    }
    public static StackPanel Col(params UIElement[] children)
    {
        var p = new StackPanel();
        foreach (var c in children)
            p.Children.Add(c);
        return p;
    }
    public static T M<T>(this T c, double l = 0, double t = 0, double r = 0, double b = 0) where T : FrameworkElement
    {
        c.Margin = new(l, t, r, b);
        return c;
    }
    public static T Size<T>(this T c, double width, double height) where T : FrameworkElement
    {
        c.Width = width;
        c.Height = height;
        return c;
    }
    public static T Align<T>(this T c, HorizontalAlignment x = HorizontalAlignment.Left, VerticalAlignment y = VerticalAlignment.Center) where T : FrameworkElement
    {
        c.HorizontalAlignment = x;
        c.VerticalAlignment = y;
        return c;
    }
    public static T Add<T>(this Panel p, T c, int column = 0, int row = 0) where T : UIElement
    {
        Grid.SetColumn(c, column);
        Grid.SetRow(c, row);
        p.Children.Add(c);
        return c;
    }
    public static Grid GridOf(double[]? columns = null, double[]? rows = null)
    {
        Grid g = new();
        GridLength L(double n) => n == 0 ? GridLength.Auto : n < 0 ? new(-n, GridUnitType.Star) : new(n);
        foreach (var col in columns ?? [])
            g.ColumnDefinitions.Add(new()
            {
                Width = L(col)
            });
        foreach (var row in rows ?? [])
            g.RowDefinitions.Add(new()
            {
                Height = L(row)
            });
        return g;
    }
    public static Border Box(UIElement child, string bg = "White", double radius = 16, double pad = 0, bool outline = false) => new() { Child = child, Background = B(bg), CornerRadius = new(radius), Padding = new(pad), BorderBrush = B(Line), BorderThickness = new(outline ? 1 : 0) };
    public static Button Btn(object child, Action click, string bg = "Transparent", string? tip = null)
    {
        var b = new Button { Content = child, Background = B(bg), ToolTip = tip, HorizontalContentAlignment = HorizontalAlignment.Center };
        b.Click += (_, e) => { e.Handled = true; click(); };
        return b;
    }
    public static Button IBtn(string glyph, string tip, Action click, string color = Sub, double size = 17)
    {
        var b = Btn(Icon(glyph, size, color), click, "Transparent", tip).Size(35, 34);
        b.Padding = new(0);
        return b;
    }
    public static Button Pill(string text, Action click, bool primary = false, string? glyph = null)
    {
        var c = primary ? "White" : Accent;
        var label = Txt(text, 13, c, true);
        var btn = Btn(glyph == null ? label : Row(Icon(glyph, 14, c).M(0, 0, 8), label), click, primary ? "Primary" : Soft);
        btn.Padding = new(16, 8, 16, 8);
        btn.Height = 38;
        return btn;
    }
    public static string Clock(double s) => s > 0 && s < 1 ? $"0:{s:00.00}" : TimeSpan.FromSeconds(Math.Max(0, s)).ToString(s >= 3600 ? @"h\:mm\:ss" : @"mm\:ss");
    public static ScrollViewer Scroll(UIElement c) => new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = c, PanningMode = PanningMode.VerticalOnly };
    public static void Animate(Animatable obj, DependencyProperty prop, double from, double to, int ms)
    {
        obj.BeginAnimation(prop, new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }
    public static void Appear(FrameworkElement v, bool motion, int y = 14)
    {
        if (!motion)
            return;
        var move = new TranslateTransform();
        v.RenderTransform = move;
        Animate(move, TranslateTransform.YProperty, y, 0, 330);
        v.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(.08, 1, TimeSpan.FromMilliseconds(220)));
    }
    public static readonly string[] Colors = ["#6057ED", "#008E9F", "#E27C32", "#CE5196", "#447BDC", "#15936C", "#9B5AC7", "#DB5965"];
    public static readonly string[] Tints = ["#EEEBFF", "#DEFAF7", "#FFF0DE", "#FFEAF5", "#E4EEFF", "#DDF8EE", "#F4E8FF", "#FFE7EC"];
}
sealed class Ribbon : FrameworkElement
{
    public readonly ScaleTransform Lift = new(1, 1, .70, .62);
    public readonly TranslateTransform Sway = new();
    bool running;
    public void Motion(bool on)
    {
        if (on == running)
            return;
        running = on;
        DoubleAnimation? Cycle(double low, double high, double duration) => on ? new DoubleAnimation(low, high, TimeSpan.FromSeconds(duration)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } } : null;
        Lift.BeginAnimation(ScaleTransform.ScaleYProperty, Cycle(.87, 1.12, 1.35));
        Sway.BeginAnimation(TranslateTransform.XProperty, Cycle(-9, 24, 2.75));
    }
    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < 1 || h < 1)
            return;
        dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h), 20, 20));
        var bg = new LinearGradientBrush(Theme.C(Theme.Current.Start), Theme.C(Theme.Current.End), 12);
        bg.GradientStops.Add(new(Theme.C(Theme.Current.Middle), .52));
        dc.DrawRectangle(bg, null, new(0, 0, w, h));
        void Glow(double x, double y, Color c, double radius)
        {
            var grad = new RadialGradientBrush(c, Color.FromArgb(0, c.R, c.G, c.B));
            dc.DrawEllipse(grad, null, new(x * w, y * h), radius, radius * .7);
        }
        Glow(.84, .98, Theme.C(Theme.Current.End), w * .35);
        Glow(.68, .12, Theme.C(Theme.Current.Middle), w * .26);
        Lift.CenterX = .72 * w;
        Lift.CenterY = .61 * h;
        dc.PushTransform(Sway);
        dc.PushTransform(Lift);
        for (int j = 0; j < 43; j++)
        {
            double a = j / 42d;
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                for (int k = 0; k <= 146; k++)
                {
                    double t = k / 146d;
                    var x = w * (.278 + t * .81);
                    double envelope = Math.Pow(Math.Sin(t * 2.52), 1.4);
                    var y = h * (.57 + .13 * a + envelope * (.24 * Math.Sin(10.2 * t - 3.7 * a) + .1 * Math.Sin(16 * t + 2 * a) - .18 * Math.Cos(6 * t - 1.1 * a)));
                    var p = new Point(x, y);
                    if (k == 0)
                        ctx.BeginFigure(p, false, false);
                    else
                        ctx.LineTo(p, true, false);
                }
            }
            g.Freeze();
            var penBrush = new LinearGradientBrush(Color.FromArgb(0, 255, 255, 255), Color.FromArgb((byte)(75 + 65 * a), 200, 249, 255), 0);
            penBrush.GradientStops.Add(new(Color.FromArgb((byte)(64 + 110 * a), 222, (byte)(195 + 60 * a), 255), .68));
            dc.DrawGeometry(null, new Pen(penBrush, j == 42 ? 1.65 : .9), g);
        }
        dc.Pop();
        dc.Pop();
        for (int i = 0; i < 42; i++)
        {
            double x = (.36 + ((i * 43) % 61) * .01) * w, y = (.08 + ((i * 73) % 81) * .01) * h;
            double r = i % 6 == 0 ? 1.7 : .85;
            dc.DrawEllipse(B("#80F2F8FF"), null, new(x, y), r, r);
        }
        dc.Pop();
    }
}
sealed class Wave : FrameworkElement
{
    public float[]? Values;
    public string Color = Accent; public double Progress;
    public bool Detailed;
    public double VisibleStart, VisibleWidth;
    public double SelectionEnd = 1;
    public double? CursorPosition;
    protected override void OnRender(DrawingContext dc)
    {
        var a = Values;
        if (a == null)
            return;
        if (Detailed) dc.DrawRectangle(Brushes.Transparent,null,new Rect(RenderSize));
        int n = (int)(ActualWidth / (Detailed ? 3 : 4));
        if (n < 1)
            return;
        double space = ActualWidth / n, h = ActualHeight;
        var off = B(Color);
        var on = B(Detailed ? (Theme.Dark ? "#626882" : "#C4C9DE") : "#B0B9D5");
        // Only draw bars in the viewport, including partially visible edges.
        int first = (int)(VisibleStart / space);
        int last = VisibleWidth > 0 ? Math.Min(n, (int)Math.Ceiling((VisibleStart + VisibleWidth) / space)) : n;
        for (int i = first; i < last; i++)
        {
            float max = a[i*a.Length/n];
            for (int j = i * a.Length / n; j < (i + 1) * a.Length / n; j++)
                max = Math.Max(max, a[j]);
            var v = Math.Max(3, h * Math.Pow(max, .69));
            double x = (double)i / n;
            dc.DrawRoundedRectangle(x < Progress || x >= SelectionEnd ? on : off, null, new(i * space, (h - v) / 2, space * .62, v), 1.4, 1.4);
        }
        if (Detailed)
        {
            if (Progress > 0)
                dc.DrawRoundedRectangle(B(Accent), null, new(Progress * ActualWidth - 1, -2, 2, h + 4), 1, 1);
            if (SelectionEnd < 1)
                dc.DrawRoundedRectangle(B(Accent), null, new(SelectionEnd * ActualWidth - 1, -2, 2, h + 4), 1, 1);
        }
        if (CursorPosition is double cursor)
        {
            double x = Math.Clamp(cursor, 0, 1) * ActualWidth;
            dc.DrawRoundedRectangle(B(Ink), null, new(x - 1, -3, 2, h + 6), 1, 1);
            dc.DrawEllipse(B(Ink), null, new(x, -3), 3.5, 3.5);
        }
    }
    static readonly RecentCache<float[]> cache = new(512);
    private sealed class Work
    {
        public readonly CancellationTokenSource Stop = new();
        public int Viewers;
        public readonly Task<float[]> Result;
        public Work(string key, Clip clip)
        {
            Result = Decode(key, clip, Stop.Token);
        }
    }
    // The WPF dispatcher owns pending. Decoder jobs share at most two slots.
    static readonly Dictionary<string, Work> pending = new();
    static readonly SemaphoreSlim slots = new(2);
    static async Task<float[]> Decode(string key, Clip clip, CancellationToken token)
    {
        await slots.WaitAsync(token).ConfigureAwait(false);
        try
        {
            var values = await Task.Run(() => Peaks(clip, token), token).ConfigureAwait(false);
            cache[key] = values;
            return values;
        }
        finally { slots.Release(); }
    }
    public async void Load(Clip c)
    {
        try
        {
            var key = c.File + "|" + File.GetLastWriteTimeUtc(c.File).Ticks;
            if (!cache.TryGetValue(key, out var a))
            {
                if (!pending.TryGetValue(key, out var job))
                {
                    job = new Work(key, c);
                    pending[key] = job;
                }
                job.Viewers++;
                bool attached = true;
                void Release(object? sender, RoutedEventArgs? args)
                {
                    if (!attached)
                        return;
                    attached = false;
                    Unloaded -= Release;
                    if (--job.Viewers == 0)
                    {
                        pending.Remove(key);
                        if (!job.Result.IsCompleted)
                            job.Stop.Cancel();
                    }
                }
                Unloaded += Release;
                try
                {
                    a = await job.Result;
                    if (!attached)
                        return;
                }
                finally { Release(null, null); if (job.Viewers == 0) job.Stop.Dispose(); }
            }
            Values = a;
            InvalidateVisual();
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { ToolTip = "无法读取音频"; Debug.WriteLine(e); }
    }
    static float[] Peaks(Clip c, CancellationToken token)
    {
        using var r = new AudioFileReader(c.File);
        var dst = new float[400];
        var buf = new float[4096];
        long index = 0;
        var length = Math.Max(1, r.Length / 4);
        if (c.Duration > 90)
        {
            for (int i = 0; i < 100; i++)
            {
                token.ThrowIfCancellationRequested();
                r.CurrentTime = TimeSpan.FromSeconds(c.Duration * i / 100);
                int n = r.Read(buf, 0, buf.Length);
                for (int j = 0; j < n; j++)
                {
                    int k = i * 4 + 4 * j / n;
                    dst[k] = Math.Max(dst[k], Math.Abs(buf[j]));
                }
            }
        }
        else
        {
            int n;
            while ((n = r.Read(buf, 0, buf.Length)) > 0)
            {
                token.ThrowIfCancellationRequested();
                for (int j = 0; j < n; j++)
                {
                    int k = (int)Math.Min(399, index++ * 400 / length);
                    dst[k] = Math.Max(dst[k], Math.Abs(buf[j]));
                }
            }
        }
        float max = Math.Max(.001f, dst.Max());
        for (int i = 0; i < 400; i++)
            dst[i] /= max;
        return dst;
    }
}

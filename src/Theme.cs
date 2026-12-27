using Microsoft.Win32;
namespace Ripple;

static class Theme
{
    public record Scheme(string Name, string Light, string Dark, string Button, string Start, string Middle, string End);
    public static readonly Scheme[] Schemes = [
     new("鸢尾紫","#5858E9","#B7ACFF","#5B53E8","#414DD6","#5953ED","#8963FC"),
  new("海湾蓝","#086EDB","#8AC8FF","#096AD6","#0856AE","#087CD9","#19ADD9"),
  new("松石绿","#037E72","#6EDDCF","#06796F","#045A61","#047D79","#20AF8A"),
  new("蜜桃橙","#AC4F2A","#FEB498","#B55032","#894136","#C26342","#EE9272"),
  new("蔷薇粉","#BE4173","#FF9DC2","#BD3B70","#912C65","#C74979","#EF85AB"),
  new("石墨灰","#44546C","#B6C7DD","#455771","#233449","#41536B","#758CA9")];
    public static Scheme Current = Schemes[0];
    public static bool Dark;
    public static bool SystemDark
    {
        get
        {
            try
            {
                return Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0;
            }
            catch { return false; }
        }
    }
    static Dictionary<string, string> map = new();
    public static Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);
    public static string Blend(string a, string b, double t)
    {
        var x = C(a);
        var y = C(b);
        byte L(byte m, byte n) => (byte)Math.Round(m * (1 - t) + n * t);
        return Color.FromRgb(L(x.R, y.R), L(x.G, y.G), L(x.B, y.B)).ToString();
    }
    public static string TintBackground(string color) => Blend(Dark ? "#242531" : "#FFFFFF", Resolve(color), Dark ? .24 : .11);
    public static string CoverColor(double[] hsl)
    {
        double h = hsl[0], s = Math.Clamp(hsl[1] * 1.12 + .08, .42, .86), l = hsl[2];
        l = Dark ? Math.Clamp(l + .16, .60, .74) : Math.Clamp(l, .40, .54);
        double c = (1 - Math.Abs(2 * l - 1)) * s, x = c * (1 - Math.Abs((h / 60) % 2 - 1)), m = l - c / 2;
        var (r, g, b) = h < 60 ? (c, x, 0d) : h < 120 ? (x, c, 0d) : h < 180 ? (0d, c, x) : h < 240 ? (0d, x, c) : h < 300 ? (x, 0d, c) : (c, 0d, x);
        byte B(double v) => (byte)Math.Clamp(Math.Round((v + m) * 255), 0, 255);
        return $"#{B(r):X2}{B(g):X2}{B(b):X2}";
    }
    public static string Resolve(string token) => map.GetValueOrDefault(token, token);
    public static void Set(Library l)
    {
        Dark = l.Appearance == "深色" || l.Appearance == "跟随系统" && SystemDark;
        Current = Schemes.FirstOrDefault(x => x.Name == l.Palette) ?? Schemes[0];
        var accent = Dark ? Current.Dark : Current.Light;
        var surface = Dark ? "#242531" : "#FFFFFF";
        map = new()
        {
            [Accent] = accent,
            ["Primary"] = Current.Button,
            ["White"] = surface,
            ["Paper"] = "#FFFFFF",
            [Soft] = Blend(surface, accent, Dark ? .165 : .11),
            ["#F8F8FF"] = Blend(surface, accent, .09),
            ["#BFBEFF"] = Blend(surface, accent, .51),
            [Ink] = Dark ? "#F3F3FC" : "#202547",
            [Sub] = Dark ? "#ADB2C9" : "#6A728E",
            [Line] = Dark ? "#383A4C" : "#E4E7F3",
            ["#606987"] = Dark ? "#C8C9DE" : "#606987",
            ["#F6F7FC"] = Dark ? "#191A23" : "#F6F7FC",
            ["#E8EAF4"] = Dark ? "#424459" : "#E8EAF4",
            ["#CFD3E7"] = Dark ? "#575C73" : "#CFD3E7",
            ["#BCC3D9"] = Dark ? "#595E77" : "#BCC3D9",
            ["#A0A8BD"] = Dark ? "#9BA1BE" : "#929BB3",
            ["#FFF0F3"] = Dark ? "#482E3B" : "#FFF0F3",
            ["#DB4863"] = Dark ? "#FF96A7" : "#CB3654",
            ["#D9435F"] = Dark ? "#FF96A7" : "#CB3654",
            ["#0BAE9B"] = Dark ? "#42D8BC" : "#079D8C",
            ["#0BA78F"] = Dark ? "#42D8BC" : "#008976",
            ["DangerHover"] = Dark ? "#633640" : "#FFD9D9"
        };
        foreach (var key in new[] { "#F5F7FB", "#F4F5FB", "#F6F7FD", "#F4F6FA", "#F4F4FF" })
            map[key] = Dark ? "#303244" : key;
        if (Dark)
            for (int i = 0; i < UI.Colors.Length; i++)
            {
                map[UI.Tints[i]] = Blend(surface, UI.Colors[i], .24);
                map[UI.Colors[i]] = Blend(UI.Colors[i], "#FFFFFF", .46);
            }
    }
}
public partial class Shell
{
    void ApplyResources()
    {
        foreach (var (name, key) in new Dictionary<string, string>
        {
            ["Canvas"] = "#F6F7FC",
            ["Panel"] = "White",
            ["Ink"] = Ink,
            ["Muted"] = Sub,
            ["Stroke"] = Line,
            ["Track"] = "#E8EAF4",
            ["Brand"] = Accent,
            ["AccentBg"] = "Primary",
            ["Soft"] = Soft,
            ["Form"] = "#F6F7FD",
            ["Scroll"] = "#CFD3E7",
            ["WarnBg"] = "DangerHover"
        })
            Resources[name] = B(key);
    }
    void SystemThemeChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        Dispatcher.BeginInvoke(() => { if (lib.Appearance == "跟随系统" && Theme.Dark != Theme.SystemDark) Restyle(); });
    }
    void Restyle()
    {
        bool floating = mini != null;
        mini?.Close();
        shownFilter = null;
        Theme.Set(lib);
        ApplyResources();
        Player.Children.Clear();
        BuildPlayer();
        foreach (var b in SystemButtons.Children.OfType<Button>())
            if (b.Content is TextBlock text)
                text.Foreground = B(Sub);
        Go(page);
        if (floating)
            Hotbar();
        Save();
    }
    Border AppearancePanel()
    {
        var modes = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (string mode in new[] { "浅色", "深色", "跟随系统" })
        {
            bool sel = mode == lib.Appearance;
            var b = Btn(Row(Icon(mode == "浅色" ? "\uE706" : mode == "深色" ? "\uE708" : "\uE7F8", 15, sel ? Accent : Sub).M(0, 0, 7), Txt(mode, 13, sel ? Accent : Ink, sel)),
             () => { lib.Appearance = mode; Restyle(); }, sel ? Soft : "#F6F7FD");
            modes.Add(b.M(6));
        }
        var swatches = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var palette in Theme.Schemes)
        {
            bool sel = lib.Palette == palette.Name;
            var circle = Box(sel ? Icon("\uE73E", 15, "Paper") : new Grid(), palette.Button, 15).Size(29, 29);
            var ring = Box(circle, "Transparent", 19, 3);
            ring.BorderBrush = sel ? B(Accent) : Brushes.Transparent;
            ring.BorderThickness = new(1.5);
            var b = Btn(ring, () => { lib.Palette = palette.Name; Restyle(); }, "Transparent", palette.Name);
            b.Padding = new(0);
            swatches.Add(b.M(8));
        }
        return Section("外观", SelectRow("明暗模式", "跟随系统会自动响应 Windows 的应用模式", modes), SelectRow("主题色", lib.Palette, swatches));
    }
}

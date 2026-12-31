using Microsoft.Win32;
namespace Ripple;

static class Theme
{
    // The larger surfaces are curated in pairs. Controls inherit the same
    // undertone, while artwork and semantic status colors keep their meaning.
    public sealed record Palette(string Canvas, string Rail, string Panel, string Player,
        string Ink, string Muted, string Accent, string Edge);
    public sealed record Scheme(string Name, string Button, string Start, string Middle, string End,
        Palette Light, Palette Dark)
    {
        public Palette For(bool dark) => dark ? Dark : Light;
    }
    public static readonly Scheme[] Schemes = [
        new("鸢尾紫", "#5845D3", "#414DD6", "#5953ED", "#8963FC",
            new("#EFEDFC", "#E4DFF9", "#FCFBFF", "#F6F3FF", "#27223F", "#625C7A", "#5138BD", "#DCD6EF"),
            new("#171522", "#211D31", "#29253B", "#241F36", "#F6F3FF", "#BEB6D7", "#C3B4FF", "#413A57")),
        new("海湾蓝", "#0865C1", "#0856AE", "#087CD9", "#19ADD9",
            new("#E7F2FC", "#D6E9FA", "#F9FCFF", "#EFF8FF", "#162F49", "#4D657D", "#07569F", "#C9DFEF"),
            new("#0D1928", "#112338", "#192E45", "#14293F", "#EBF6FF", "#ABC4DD", "#8DCEFF", "#2C4760")),
        new("松石绿", "#047568", "#045A61", "#047D79", "#20AF8A",
            new("#E5F4EF", "#D2ECE4", "#F8FEFB", "#ECFAF5", "#143832", "#47685F", "#006656", "#C5E0D7"),
            new("#0B1D1B", "#102A27", "#193431", "#142E2B", "#EBFCF7", "#ABD0C7", "#77E2CC", "#2D4E48")),
        new("蜜桃橙", "#B04725", "#894136", "#C26342", "#EE9272",
            new("#FCEEE5", "#F8DFD0", "#FFFBF7", "#FFF4EA", "#42291F", "#785848", "#983B1C", "#EFD6C7"),
            new("#221916", "#30221D", "#3B2B25", "#35261F", "#FFF4EA", "#DABFB1", "#FFB18A", "#594036")),
        new("蔷薇粉", "#B33165", "#912C65", "#C74979", "#EF85AB",
            new("#FCEBF2", "#F7DCE9", "#FFFAFD", "#FFF1F7", "#442237", "#78546A", "#9E2259", "#EED0E0"),
            new("#24161F", "#321F2B", "#3D2734", "#372230", "#FFF0F7", "#DEB8CF", "#FFA7CC", "#5A3A4D")),
        new("石墨灰", "#455364", "#233449", "#41536B", "#758CA9",
            new("#ECEEF1", "#DFE3E8", "#FCFCFD", "#F5F6F8", "#23292F", "#535F6B", "#364658", "#D2D7DE"),
            new("#16181B", "#1F2226", "#282C31", "#23262B", "#F6F7F9", "#BCC3CE", "#C3D2E6", "#41464D"))
    ];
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
    public static string TintBackground(string color) => Blend(Current.For(Dark).Panel, Resolve(color), Dark ? .24 : .11);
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
        var p = Current.For(Dark);
        string Shade(double weight) => Blend(p.Panel, p.Ink, weight);
        string Tint(double light, double dark) => Blend(p.Panel, p.Accent, Dark ? dark : light);
        string form = Tint(.065, .095);
        map = new()
        {
            [Accent] = p.Accent,
            ["Primary"] = Current.Button,
            ["White"] = p.Panel,
            ["Paper"] = "#FFFFFF",
            ["Rail"] = p.Rail,
            ["RailSelected"] = Dark ? Tint(.12, .21) : p.Panel,
            ["PlayerSurface"] = p.Player,
            ["#F6F7FC"] = p.Canvas,
            [Soft] = Tint(.125, .18),
            ["#F8F8FF"] = Tint(.08, .115),
            ["#BFBEFF"] = Tint(.51, .51),
            [Ink] = p.Ink,
            [Sub] = p.Muted,
            [Line] = p.Edge,
            ["#606987"] = Blend(p.Muted, p.Ink, .24),
            ["#E8EAF4"] = Shade(Dark ? .17 : .12),
            ["#CFD3E7"] = Shade(.31),
            ["#BCC3D9"] = Shade(.36),
            ["#A0A8BD"] = p.Muted,
            ["WaveInactive"] = Shade(Dark ? .35 : .29),
            ["#F0EFFF"] = Blend("#FFFFFF", Current.End, .09),
            ["#BDBEFF"] = Blend("#FFFFFF", Current.End, .34),
            ["#66212A61"] = "#66" + Current.Dark.Canvas[1..],
            ["NoticeSurface"] = Dark ? Blend(p.Canvas, p.Accent, .28) : Current.Dark.Rail,
            ["Scrim"] = "#70" + Current.Dark.Canvas[1..],
            ["#FFF0F3"] = Dark ? "#482E3B" : "#FFF0F3",
            ["#DB4863"] = Dark ? "#FF96A7" : "#CB3654",
            ["#D9435F"] = Dark ? "#FF96A7" : "#CB3654",
            ["#0BAE9B"] = Dark ? "#42D8BC" : "#079D8C",
            ["#0BA78F"] = Dark ? "#42D8BC" : "#008976",
            ["DangerHover"] = Dark ? "#633640" : "#FFD9D9"
        };
        foreach (var key in new[] { "#F5F7FB", "#F4F5FB", "#F6F7FD", "#F4F6FA", "#F4F4FF" })
            map[key] = form;
        if (Dark)
            for (int i = 0; i < UI.Colors.Length; i++)
            {
                map[UI.Tints[i]] = Blend(p.Panel, UI.Colors[i], .24);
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
            ["NavigationSurface"] = "Rail",
            ["PlayerSurface"] = "PlayerSurface",
            ["NoticeSurface"] = "NoticeSurface",
            ["Scrim"] = "Scrim",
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
            if (sel) { b.BorderBrush = B(Accent); b.BorderThickness = new(1); }
            modes.Add(b.M(6));
        }
        var swatches = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var palette in Theme.Schemes)
        {
            bool sel = Theme.Current == palette;
            var p = palette.For(Theme.Dark);
            var sample = GridOf([12, -1], [-1, 6]).Size(52, 34);
            sample.Background = B(p.Canvas);
            sample.Add(Box(new Grid(), p.Rail, 0));
            sample.Add(Box(new Grid(), p.Panel, 3).M(4, 4, 4, 3), 1);
            sample.Add(Box(new Grid(), p.Accent, 2).Size(sel ? 9 : 20, 4).Align().M(8), 1);
            var footer = sample.Add(Box(new Grid(), p.Player, 0), 0, 1);
            Grid.SetColumnSpan(footer, 2);
            if (sel)
                sample.Add(Box(Icon("\uE73E", 10, "Paper"), palette.Button, 8).Size(16, 16)
                    .Align(HorizontalAlignment.Right).M(0, 0, 4), 1);
            var ring = Box(sample, p.Canvas, 7, 2);
            ring.BorderBrush = B(sel ? Accent : Line);
            ring.BorderThickness = new(2);
            var b = Btn(ring, () => { if (!sel) { lib.Palette = palette.Name; Restyle(); } }, "Transparent", palette.Name);
            System.Windows.Automation.AutomationProperties.SetName(b, palette.Name);
            b.Padding = new(0);
            swatches.Add(b.M(8));
        }
        return Section("外观", SelectRow("明暗模式", "跟随系统会自动响应 Windows 的应用模式", modes), SelectRow("界面主题", Theme.Current.Name, swatches));
    }
}

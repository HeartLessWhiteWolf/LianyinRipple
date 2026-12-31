namespace Ripple;

// Each preset uses the same vector drawing for the selector and the large preview.
internal static class ToneArt
{
    static readonly Dictionary<string, (string Color, string Description)> Styles = new()
    {
        ["自然人声"] = ("#119A85", "清晰自然"),
        ["低沉"] = ("#4676DF", "低音厚实"),
        ["轻盈"] = ("#079F89", "明亮清脆"),
        ["机器人"] = ("#7360ED", "电子质感"),
        ["对讲机"] = ("#E5832B", "窄频通话"),
        ["深渊"] = ("#D94D6F", "低吼混响"),
        ["空灵"] = ("#AC62D7", "轻柔缥缈"),
        ["回声"] = ("#168FB7", "空间回响"),
        [Tone.Custom] = ("#56708F", "自由调节")
    };

    static readonly Dictionary<string, DrawingImage> Images = new();
    public static string Caption(string name) => Styles[name].Description;
    public static string ColorFor(string name) => Styles[name].Color;
    public static Image Picture(string name, int size)
    {
        if (!Images.TryGetValue(name, out var image))
        {
            var drawing = new DrawingGroup();
            using (var dc = drawing.Open()) Draw(dc, name);
            image = new DrawingImage(drawing);
            image.Freeze();
            Images.Add(name, image);
        }
        return new Image { Source = image, Width = size, Height = size, IsHitTestVisible = false };
    }

    static void Draw(DrawingContext dc, string name)
    {
        string color = ColorFor(name);
        Brush Mix(string to, double amount) => B(Theme.Blend(color, to, amount));
        Brush deep = Mix("#171545", .53), light = Mix("#FFFFFF", .65), white = Brushes.White;
        Brush fill = new LinearGradientBrush(Theme.C(Theme.Blend(color, "#FFFFFF", .35)), Theme.C(color), 72);
        void Path(string data, Brush brush) => dc.DrawGeometry(brush, null, Geometry.Parse(data));
        void Stroke(string data, Brush brush, double width = 3) => dc.DrawGeometry(null,
            new Pen(brush, width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round },
            Geometry.Parse(data));
        void Rect(double x, double y, double w, double h, double r, Brush brush) =>
            dc.DrawRoundedRectangle(brush, null, new(x, y, w, h), r, r);
        void Dot(double x, double y, double r, Brush brush) => dc.DrawEllipse(brush, null, new(x, y), r, r);
        dc.DrawRectangle(Brushes.Transparent, null, new(0, 0, 64, 64));
        switch (name)
        {
            case "自然人声":
            case "低沉":
                Dot(45, 18, 9, light);
                Path("M5,50 L23,15 Q26,10 29,15 L48,50 Q49,54 45,54 H8 Q3,54 5,50Z", fill);
                Path("M16,29 L23,15 Q26,10 29,15 L36,28 L29,25 L25,30 L22,26Z", white);
                Path("M24,54 L40,28 Q43,24 46,28 L59,50 Q61,54 57,54Z", deep);
                Stroke("M34,47 L43,33", light, 2);
                break;
            case "轻盈":
                Path("M13,49 Q11,26 35,13 Q48,6 56,8 Q59,18 52,30 L41,33 L49,34 Q43,44 31,46 L25,43 L26,48 Q19,50 13,49Z", fill);
                Stroke("M9,56 Q21,35 46,18", deep, 3.8);
                Stroke("M25,36 L25,30 M32,30 L39,29", white, 2.6);
                break;
            case "机器人":
                Stroke("M32,11 V22", deep, 4);
                Dot(32, 10, 5, fill);
                Rect(4, 27, 56, 17, 5, deep);
                Rect(9, 17, 46, 36, 12, fill);
                Rect(15, 24, 34, 20, 8, deep);
                Rect(22, 29, 5, 9, 2.5, white);
                Rect(37, 29, 5, 9, 2.5, white);
                Stroke("M28,48 H36", light, 2.5);
                break;
            case "对讲机":
                Rect(18, 5, 6, 20, 3, deep);
                Rect(37, 12, 9, 9, 2, deep);
                Rect(13, 24, 7, 16, 3, deep);
                Rect(16, 17, 34, 42, 8, fill);
                Rect(21, 22, 24, 14, 4, deep);
                Stroke("M26,30 H29 L31,26 L34,32 L36,29 H40", white, 1.7);
                Stroke("M25,43 H41 M25,49 H41", white);
                break;
            case "深渊":
                Path("M15,26 Q6,23 8,8 Q15,17 26,17 H38 Q49,17 56,8 Q58,23 49,26Z", deep);
                Path("M8,37 Q8,16 32,16 Q56,16 56,37 Q56,56 32,56 Q8,56 8,37Z", fill);
                Path("M17,30 L28,36 Q18,45 17,30 M47,30 L36,36 Q46,45 47,30", deep);
                Stroke("M26,46 Q32,42 38,46", deep, 2.8);
                break;
            case "空灵":
                Dot(32, 33, 19, fill);
                Stroke("M13,34 Q-3,48 13,47 Q38,44 57,25 Q63,17 48,21", deep, 4);
                Stroke("M16,44 Q39,38 53,25", light, 3.4);
                Path("M15,5 Q16,13 23,14 Q16,15 15,23 Q14,15 7,14 Q14,13 15,5", fill);
                Dot(52, 48, 3, light);
                break;
            case "回声":
                Rect(6, 25, 7, 14, 3.5, deep);
                Path("M15,24 L27,14 Q31,11 31,16 V48 Q31,53 27,50 L15,40Z", fill);
                Stroke("M38,23 Q47,32 38,41 M46,15 Q63,32 46,49", fill, 5);
                break;
            default:
                Stroke("M14,11 V53 M32,11 V53 M50,11 V53", fill, 5);
                foreach (var (x,y) in new[] { (14,22), (32,42), (50,28) })
                {
                    Dot(x,y,7.5,deep);
                    Dot(x,y,3.5,white);
                }
                break;
        }
    }
}

using System.Windows;
using System.Windows.Media;

namespace LiveTranslatorOverlay.Core;

// Original medals on a 96-unit drawing board. The miniature dies have
// their own outlines, so a 16-pixel ranking never needs to resolve fine engraving.
internal static class MedalArt
{
    private static readonly Dictionary<(string, bool), DrawingImage> Plates = new();

    internal static DrawingImage Get(CommunityBadge badge, bool small)
    {
        if (Plates.TryGetValue((badge.Id, small), out var plate)) return plate;
        var drawing = new DrawingGroup();
        using (var dc = drawing.Open())
        {
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 96, 96));
            Draw(dc, badge.Id, small);
        }
        var result = new DrawingImage(drawing);
        result.Freeze();
        return Plates[(badge.Id, small)] = result;
    }

    private static void Draw(DrawingContext dc, string id, bool small)
    {
        static Color C(string hex) => (Color)ColorConverter.ConvertFromString("#" + hex);
        static Brush B(string hex) => new SolidColorBrush(C(hex));
        static Brush Fade(string top, string bottom) => new LinearGradientBrush(C(top), C(bottom), 90);
        static Pen Stroke(Brush ink, double width) => new(ink, width)
        {
            LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round
        };
        void Shape(string path, Brush? fill, Brush? edge = null, double w = 2) =>
            dc.DrawGeometry(fill, edge == null ? null : Stroke(edge, w), Geometry.Parse(path));
        // One light source and a narrow rim keep the silhouettes quiet at gallery size.
        var (light, mid, dark) = id switch
        {
            "Active Translator" => ("86E9FF", "147DFF", "163DBB"),
            "Dedicated" => ("89FFE3", "019FA0", "045470"),
            "Veteran" => ("FFD69D", "E57928", "A03917"),
            "Legend" => ("FFB89E", "FC3655", "AD1158"),
            "Top Translator" => ("FFF1A8", "FFB220", "CB5900"),
            "Donor" => ("A6FCFF", "00AAE7", "0561BC"),
            "Supporter" => ("C7FF8B", "35BA60", "007154"),
            "Insider" => ("E4BDFF", "9558FF", "5229C0"),
            _ => throw new ArgumentOutOfRangeException(nameof(id))
        };
        void Circle(double radius, Brush brush) =>
            dc.DrawEllipse(brush, null, new Point(48, 48), radius, radius);

        var field = new LinearGradientBrush
        {
            StartPoint = new Point(.25, 0), EndPoint = new Point(.75, 1),
            GradientStops = { new(C(light), 0), new(C(mid), .46), new(C(dark), 1) }
        };
        if (!small)
        {
            Circle(45, Fade(light, dark));
            Circle(42, Fade(dark, light));
        }
        Circle(small ? 46 : 40, field);
        Brush face = small ? Brushes.White : Fade("FFFFFF", "F1F6FF");
        var tint = small ? Brushes.White : B("CFFFFFFF");
        if (small) dc.PushTransform(new ScaleTransform(1.21, 1.21, 48, 48));
        switch (id)
        {
            case "Active Translator":
                Shape("M24 44V52 M36 35V61 M48 24V72 M60 31V65 M72 42V54", null, face, small ? 8 : 7);
                break;
            case "Dedicated":
                Shape("M45 33 Q35 26 23 28 Q20 28 20 32 V61 Q20 64 23 64 Q35 62 45 69 Z", tint);
                Shape("M51 33 Q61 26 73 28 Q76 28 76 32 V61 Q76 64 73 64 Q61 62 51 69 Z", face);
                break;
            case "Veteran":
                dc.DrawRoundedRectangle(face, null, new Rect(37, 20, 22, 36), 11, 11);
                Shape("M27 45 A21 21 0 0 0 69 45 M48 66V74", null, face, small ? 7 : 6);
                break;
            case "Legend":
                Shape("M43 19 C51 35 21 44 28 62 Q31 71 42 75 C35 65 47 58 48 49 Q62 64 54 75 C74 69 76 48 63 35 Q64 43 58 46 Q59 29 43 19Z", face);
                break;
            case "Top Translator":
                Shape("M32 33H22 Q23 51 38 52 M64 33H74 Q73 51 58 52", null, tint, 6);
                Shape("M30 27H66 Q66 55 52 59 V65 L61 69 Q64 73 59 73 H37 Q32 73 35 69 L44 65 V59 Q30 55 30 27Z", face);
                break;
            case "Donor":
                Shape("M48 71 C41 66 21 53 21 41 C21 26 39 21 48 34 C57 21 75 26 75 41 C75 53 55 66 48 71Z", face);
                break;
            case "Supporter":
                Shape("M46 56 Q24 56 22 34 Q45 34 46 56Z", tint);
                Shape("M49 50 Q48 26 74 24 Q74 48 49 50Z", face);
                Shape("M48 71 Q47 53 53 47 M49 61L43 54", null, face, 6);
                break;
            case "Insider":
                Shape("M20 41L33 27H63L76 41 48 72Z", tint);
                Shape("M37 41L48 27 59 41 48 72Z M20 41L33 27 37 41Z M59 41L63 27 76 41Z", face);
                if (small) Shape("M24 42H72", null, B(dark), 5);
                break;
        }
        if (small) dc.Pop();
    }
}

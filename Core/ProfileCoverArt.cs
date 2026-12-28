using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LiveTranslatorOverlay.Core.Profiles;

namespace LiveTranslatorOverlay.Core;

internal static class ProfileCoverArt
{
    // Load the photo once for the draft. Limit the long side before decoding it.
    internal static BitmapSource ReadPhoto(string path)
    {
        using var input = File.OpenRead(path);
        var frame = BitmapFrame.Create(input, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
        if (frame.PixelWidth < 1 || frame.PixelHeight < 1 ||
            (long)frame.PixelWidth * frame.PixelHeight > 64_000_000)
            throw new InvalidDataException("Choose a photo up to 64 megapixels.");
        bool wide = frame.PixelWidth >= frame.PixelHeight;
        int dimension = Math.Min(1600, Math.Max(frame.PixelWidth, frame.PixelHeight));
        input.Position = 0;
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = input;
        if (wide) image.DecodePixelWidth = dimension;
        else image.DecodePixelHeight = dimension;
        image.EndInit();
        image.Freeze();
        return image;
    }

    internal static string SavePhoto(BitmapSource photo)
    {
        string file = $"cover-{Guid.NewGuid():N}.png";
        string folder = ProfileManager.GetAvatarsDirectory();
        Directory.CreateDirectory(folder);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(photo, null, null, null));
        using var output = new FileStream(Path.Combine(folder, file), FileMode.CreateNew, FileAccess.Write);
        encoder.Save(output);
        return file;
    }

    // A small landscape print with a quiet left edge for the overlapping portrait.
    internal static DrawingBrush Scene(string style, Color tint, Color accent)
    {
        static Color Hex(string hex) => (Color)ColorConverter.ConvertFromString("#" + hex);
        static SolidColorBrush Ink(string hex) => new(Hex(hex));
        static Color Blend(Color a, Color b, double t) => Color.FromRgb(
            (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
        static LinearGradientBrush Fade(Color top, Color bottom) => new(top, bottom, 90);
        var sky = style switch
        {
            "ocean" => ("124788", "55DED2"),
            "sakura" => ("B45482", "FFCDC1"),
            "golden" => ("C15661", "FFDC85"),
            "emerald" => ("127676", "CDFAA2"),
            "cybergrid" => ("171636", "CF54BE"),
            "obsidian" => ("13161F", "717C92"),
            "nebula" => ("251247", "8958DA"),
            _ => ("071636", "298CA0")
        };
        var bounds = new Rect(0, 0, 360, 132);
        var art = new DrawingGroup { ClipGeometry = new RectangleGeometry(bounds) };
        using (var dc = art.Open())
        {
            void Fill(string path, Brush brush) => dc.DrawGeometry(brush, null, Geometry.Parse(path));
            void Line(string path, Brush brush, double width) =>
                dc.DrawGeometry(null, new Pen(brush, width), Geometry.Parse(path));
            void Dot(double x, double y, double r, Brush brush) => dc.DrawEllipse(brush, null, new Point(x, y), r, r);
            void Glow(double x, double y, double r, Color c) =>
                Dot(x, y, r, new RadialGradientBrush(c, Color.FromArgb(0, c.R, c.G, c.B)));
            void Sun(double x, double y, double r)
            {
                Glow(x, y, r * 3, Hex("90FFDAAA"));
                Dot(x, y, r, Fade(Hex("FFFFEC"), Hex("FFDF9B")));
            }

            var baseColor = Blend(Hex(sky.Item1), tint, .46);
            var horizon = Blend(Hex(sky.Item2), accent, .13);
            dc.DrawRectangle(Fade(baseColor, horizon), null, bounds);
            var distant = new SolidColorBrush(Blend(baseColor, horizon, .44));
            var near = new SolidColorBrush(Blend(baseColor, Hex("071324"), .64));
            var dark = Ink("0A1527");
            var light = Ink("E6FFF8E6");
            if (style is "aurora" or "nebula" or "cybergrid")
            {
                var stars = new Random(117);
                for (int i = 0; i < 95; i++)
                {
                    double x = stars.Next(360), y = stars.Next(96);
                    Dot(x, y, i % 7 == 0 ? .95 : .45, light);
                    if (i % 17 == 0)
                    {
                        dc.DrawEllipse(light, null, new Point(x, y), .38, 2.7);
                        dc.DrawEllipse(light, null, new Point(x, y), 2, .38);
                    }
                }
            }

            switch (style)
            {
                case "nebula":
                    Glow(274, 72, 118, Hex("B4976EEF"));
                    dc.PushTransform(new RotateTransform(-22, 248, 62));
                    var planet = new LinearGradientBrush(Hex("FFE8D1"), Hex("5C319D"), 135);
                    planet.GradientStops.Add(new GradientStop(Blend(accent, Hex("ED82D0"), .65), .44));
                    dc.DrawEllipse(null, new Pen(Ink("70FFE3DE"), 6), new Point(248, 62), 86, 13);
                    Dot(248, 62, 41, planet);
                    Line("M162 62 A86 13 0 0 0 334 62", Ink("FFD1E7"), 5);
                    Line("M150 62 A98 17 0 0 0 346 62", Ink("B9FFEFFD"), 1);
                    dc.Pop();
                    Dot(134, 37, 9, Fade(Hex("D6CCFD"), baseColor));
                    break;
                case "cybergrid":
                    Sun(243, 61, 35);
                    for (int i = 0; i < 6; i++)
                        dc.DrawRectangle(distant, null, new Rect(206, 61 + 5 * i, 74, 1 + i * .45));
                    Fill("M0 86 L39 55 66 73 100 44 157 83 182 63 216 86 278 85 307 54 320 62 355 27 360 37 V132 H0Z", near);
                    var neon = new Pen(new SolidColorBrush(accent), .7);
                    for (int i = -15; i <= 15; i++)
                        dc.DrawLine(neon, new Point(180 + i * 13, 86), new Point(180 + i * 59, 132));
                    foreach (double y in new[] { 86, 89, 94, 101, 111, 126 })
                        dc.DrawLine(neon, new Point(0, y), new Point(360, y));
                    break;
                case "sakura":
                    Sun(190, 52, 26);
                    Fill("M0 98 Q35 66 90 87 L132 80 183 52 192 52 238 80 266 72 360 89 V132 H0Z", distant);
                    Fill("M153 69 L183 52 192 52 218 69 198 62 190 66 180 60Z", light);
                    Fill("M0 97 Q60 71 154 101 T360 85 V132 H0Z", Ink("914D587A"));
                    Fill("M360 1 Q304 34 234 31 Q257 36 283 34 L253 54 296 33 326 30 310 52 341 27 360 23Z", Ink("402136"));
                    var petals = new Random(32);
                    for (int i = 0; i < 76; i++)
                    {
                        int x = petals.Next(234, 371);
                        double y = 77 - x * .19 + petals.Next(-22, 20);
                        var petal = Ink(i % 3 == 0 ? "FF9AAC" : "FFE4DF");
                        double r = petals.Next(2, 5);
                        for (int k = 0; k < 5; k++)
                            Dot(x + r * Math.Cos(k * Math.Tau / 5), y + r * Math.Sin(k * Math.Tau / 5), r * .78, petal);
                        Dot(x, y, 1, Ink("D14D72"));
                    }
                    for (int i = 0; i < 21; i++)
                        dc.DrawEllipse(light, null, new Point(petals.Next(95, 360), petals.Next(20, 132)), 2, 1);
                    break;
                case "ocean":
                case "golden":
                    Sun(238, 58, 26);
                    Fill("M0 64 L48 71 104 52 152 68 191 73 212 78 291 76 324 60 360 68 V90 H0Z", distant);
                    dc.DrawRectangle(Fade(horizon, baseColor), null, new Rect(0, 78, 360, 54));
                    for (int i = 0; i < 18; i++)
                        dc.DrawEllipse(light, null, new Point(238 + 7 * Math.Sin(i * 4), 79 + 2 * i), 18 - .85 * i, .7);
                    Line("M156 35 Q160 32 165 38 Q169 31 174 33 M141 44 Q145 43 148 46 Q150 42 155 42", near, 1.6);
                    Fill("M0 88 Q57 103 137 91 T305 98 L360 87 V132 H0Z", new SolidColorBrush(Color.FromArgb(120, tint.R, tint.G, tint.B)));
                    Fill("M0 113 Q60 90 153 113 T323 110 L360 96 V132 H0Z", near);
                    if (style == "ocean")
                    {
                        Fill("M278 90 L289 88 V63 L279 84Z M292 88 V68 L300 87Z", light);
                        Fill("M275 91 H304 L298 95 H281Z", dark);
                    }
                    else Fill("M360 48 L333 58 329 85 286 96 271 132 H360Z", dark);
                    break;
                default:
                    if (style == "aurora")
                    {
                        var ribbon = Fade(Colors.Transparent, Hex("AD6DFFCB"));
                        ribbon.GradientStops.Add(new GradientStop(Color.FromArgb(96, accent.R, accent.G, accent.B), .67));
                        Fill("M-15 -15 H365 V3 C295 7 304 41 215 33 S88 103 -15 39Z", ribbon);
                        Fill("M0 -10 H360 V26 C307 73 261 12 192 51 S71 79 0 25Z", Fade(Colors.Transparent, Hex("907FF7CF")));
                        Line("M125 71 C185 65 190 22 270 43 S333 39 360 26", Ink("5DF4FFF4"), 1.1);
                        Dot(281, 63, 10, light);
                    }
                    else Sun(244, 52, 22);
                    Fill("M0 89 L51 53 77 69 119 47 170 82 192 69 211 74 249 54 295 79 331 48 360 65 V132 H0Z", distant);
                    Fill("M0 80 L57 56 124 89 173 68 187 76 226 45 258 75 271 72 305 89 360 57 V132 H0Z", near);
                    Fill("M195 70 L226 45 249 67 230 56 225 62 219 56 214 61 211 59Z", Ink("BADDFFFF"));
                    Fill("M0 85 Q56 91 113 112 T225 110 Q314 85 360 97 V132 H0Z", dark);
                    var trees = new Random(8);
                    for (int i = 0; i < 74; i++)
                    {
                        double x = 5 * i, h = (15 + trees.Next(22)) * (.2 + Math.Abs(x - 189) / 125);
                        dc.PushTransform(new TranslateTransform(x, 117 - h + 10 * Math.Sin(x / 70)));
                        dc.PushTransform(new ScaleTransform(h / 40, h / 40));
                        Fill("M0 0 L5 14 2 13 8 24 4 23 11 37 1 34 1 49 -1 49 -1 34 -11 37 -4 23 -8 24 -2 13 -5 14Z", dark);
                        dc.Pop();
                        dc.Pop();
                    }
                    break;
            }
        }
        art.Freeze();
        return new DrawingBrush(art) { Stretch = Stretch.UniformToFill, AlignmentX = AlignmentX.Center };
    }
}

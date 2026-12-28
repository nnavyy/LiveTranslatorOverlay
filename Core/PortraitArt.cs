using System.Windows;
using System.Windows.Media;
using LiveTranslatorOverlay.Core.Profiles;

namespace LiveTranslatorOverlay.Core;

// Original portrait layers share a 120-unit canvas with the profile rim. Keep the eyes
// and mouth on fixed anchors so eyewear fits every head and expression.
internal sealed class PortraitArt
{
    private const string Ink = "#241E32", Cream = "#FFF4DE", White = "#FFFFFF",
        Shade = "#392D173F", Light = "#70FFFFFF", Coral = "#FF8290";
    private readonly DrawingContext dc;
    private readonly Portrait p;
    private PortraitArt(DrawingContext context, Portrait parts) => (dc, p) = (context, parts);

    public static DrawingImage Draw(Portrait parts)
    {
        var drawing = new DrawingGroup();
        using (var context = drawing.Open())
        {
            context.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 120, 120));
            var art = new PortraitArt(context, parts);
            art.Outfit();
            if (parts.Hat == "phones")
            {
                art.Line("M21 60 C16 6 103 5 99 59", 9);
                art.Line("M21 60 C16 6 103 5 99 59", 4.2, parts.HatColor);
                art.Line("M31 32 Q42 21 59 21", 1.8, White);
            }
            art.Head();
            art.Face();
            art.Glasses();
            art.Hat();
        }
        var image = new DrawingImage(drawing);
        image.Freeze();
        return image;
    }

    private static SolidColorBrush Brush(string hex) => new((Color)ColorConverter.ConvertFromString(hex));
    private static Pen? Edge(double width, string color = Ink) => width == 0 ? null : new Pen(Brush(color), width)
        { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };

    private void Fill(string color, string path, double width = 0) =>
        dc.DrawGeometry(Brush(color), Edge(width), Geometry.Parse(path));
    private void Line(string path, double width = 2, string color = Ink) =>
        dc.DrawGeometry(null, Edge(width, color), Geometry.Parse(path));
    private void Oval(string color, double x, double y, double rx, double ry, double width = 0) =>
        dc.DrawEllipse(Brush(color), Edge(width), new Point(x, y), rx, ry);

    private void Outfit()
    {
        Fill(p.Dye, "M21 112 Q22 83 47 78 L76 78 Q96 84 99 112 Z", 3);
        Fill(Shade, "M22 111 Q25 89 39 85 L33 111 Z M77 82 Q95 88 97 111 L87 111 Z");
        switch (p.Outfit)
        {
            case "hood":
                Fill(p.Dye, "M60 98 C50 94 26 96 23 83 Q21 72 40 74 L82 74 Q100 76 92 87 Q86 94 67 98 Z", 2.8);
                Fill(Shade, "M29 80 Q43 89 84 82 Q80 87 63 96 Q37 92 29 80");
                Line("M30 84 Q35 89 45 90", 2, Light);
                Line("M53 96 L51 106 M73 96 L75 107", 4);
                Line("M53 96 L51 106 M73 96 L75 107", 1.8, Cream);
                break;
            case "denim":
                Fill(Cream, "M45 81 L60 113 H73 L79 81 Z", 2);
                Fill(p.Dye, "M42 74 L31 88 L44 89 L40 95 L59 109 L49 81 Z M77 79 L73 107 L85 94 L81 88 L91 87 L83 75Z", 2.4);
                Oval(Cream, 46, 94, 2.2, 2.2, 1);
                Line("M34 99 L41 103 M85 99 L89 96", 1.6, Light);
                break;
            case "sailor":
                Fill("#344264", "M28 94 L37 79 L84 79 L93 94 L72 113 H52 Z", 2);
                Fill(Cream, "M31 85 L39 79 L64 96 L82 79 L91 86 L72 102 L64 96 L53 102 Z", 2.4);
                Fill(p.Dye, "M63 98 Q42 85 49 107 L62 103 L78 108 Q82 88 68 98Z", 2.2);
                Oval(p.Dye, 64, 100, 4, 4, 2);
                break;
            case "scarf":
                Fill("#433852", "M22 112 Q24 89 42 82 H76 Q93 88 98 112Z", 2.5);
                Fill(p.Dye, "M39 88 Q40 97 33 106 L49 112 L54 91Z", 2.6);
                Line("M39 99 L49 103", 3, Cream);
                Fill(p.Dye, "M33 72 Q24 79 31 87 C35 99 84 101 91 88 Q96 78 86 73 Z", 3);
                Fill(Shade, "M32 81 Q63 89 91 81 Q84 93 55 92 Q35 92 32 81");
                Line("M43 87 L42 92 M49 88 L48 93 M79 88 L80 93", 3, Cream);
                break;
        }
    }

    private void Head()
    {
        bool cat = p.Head == "tabby", fox = p.Head == "fox";
        switch (p.Head)
        {
            case "fox":
                Fill(p.Fur, "M24 58 Q14 44 22 18 Q24 13 48 34 L73 34 Q95 14 97 18 Q104 40 97 57 Z", 3);
                Fill(Coral, "M26 48 L25 25 L42 40 Z M79 39 L94 25 L94 49 Z", 1.8);
                Fill(Ink, "M19 36 Q20 12 25 17 L38 26 Q24 20 19 36 M83 27 Q98 7 100 34 Q94 23 83 27");
                break;
            case "bun":
                Fill(p.Fur, "M37 45 C14 23 33 2 45 14 Q54 21 52 38 L69 38 C69 2 99 7 90 30 L82 46 Z", 3);
                Fill(Coral, "M39 38 C23 16 45 7 46 36 Z M74 36 C78 9 96 14 81 37Z");
                break;
            case "cub":
                Oval(p.Fur, 34, 38, 15, 15, 3);
                Oval(p.Fur, 86, 37, 14, 14, 3);
                Oval(Shade, 34, 39, 9, 9);
                Oval(Shade, 86, 38, 8, 8);
                break;
            default:
                Fill(p.Fur, "M24 57 Q18 42 26 19 Q28 14 49 34 L72 34 Q90 14 92 19 Q103 40 97 57 Z", 3);
                Fill(Coral, "M27 49 Q24 37 30 26 L44 40 Z M79 40 L89 26 Q95 37 93 48 Z", 1.6);
                break;
        }
        const string fluffy = "M24 57 Q17 59 16 65 L23 66 L18 71 Q29 86 61 86 Q93 86 102 70 L97 67 L104 65 L97 57";
        const string soft = "M24 57 C13 82 43 86 61 86 C84 86 106 79 97 57";
        string jaw = fox || cat ? fluffy : soft;
        string dome = p.Head == "bun" ? " C94 25 31 25 24 57" : " C94 16 31 16 24 57";
        Fill(p.Fur, jaw + dome + "Z");
        dc.PushClip(Geometry.Parse(jaw + dome + "Z"));
        Fill(Shade, "M18 41 Q34 19 79 27 C38 27 18 60 42 79 L79 88 H12Z");
        if (fox)
        {
            Fill(Cream, "M15 51 C44 54 45 75 59 67 Q65 61 72 67 C83 74 88 53 106 51 V92 H11Z");
            Fill(Cream, "M39 48 Q43 41 50 47 Q51 51 39 48 M76 46 Q82 41 86 48 Q76 50 76 46");
            Fill(Shade, "M58 28 L64 42 L70 28 Z");
        }
        if (cat)
        {
            Fill(Shade, "M44 29 Q60 67 53 27 L60 27 Q64 63 69 27 L75 28 Q72 63 84 29 Z M16 58 L36 64 L16 64 M18 69 L35 69 L20 76 M100 58 L88 63 L102 64 M102 69 L89 69 L101 75");
            Fill(Cream, "M43 86 Q49 76 53 72 Q63 60 74 69 Q82 73 87 86Z");
        }
        if (p.Head == "cub") Oval(Cream, 65, 72, 17, 11);
        if (p.Head == "bun") Fill(Cream, "M31 83 Q49 74 62 75 T96 82 L80 90 H42Z");
        Fill(Shade, "M13 57 Q27 84 66 82 Q86 82 104 69 V93 H12Z");
        Line("M38 40 Q45 33 55 33", 3.5, Light);
        dc.Pop();
        Line(jaw, 3);
        Line(fox || cat ? "M44 33 Q62 24 77 33" : "M97 57" + dome, 3);
        if (cat) Line("M17 64 L29 67 M18 74 L29 71 M96 66 L105 63 M96 70 L104 73", 1.7);
    }

    private void Face()
    {
        Oval("#BFFF8490", 38, 69, 6.8, 3.6);
        Oval("#BFFF8490", 89, 68, 5.7, 3.4);
        for (int i = 0; i < 2; i++)
        {
            dc.PushTransform(new TranslateTransform(i == 0 ? 46 : 81, 59));
            switch (p.Mood)
            {
                case "wink" when i == 1:
                    Line("M5 -5 L-5 1 L5 3", 3.6);
                    break;
                case "laugh":
                    Line("M-6 2 Q0 -8 6 2", 3.7);
                    break;
                case "dream":
                    Line("M-7 -1 Q0 6 6 -1", 3.3);
                    Line("M-4 2 L-5 4 M3 2 L4 4", 1.8);
                    break;
                case "star":
                    Fill("#FFDB63", "M0 -10 L3 -4 10 -3 5 2 6 9 0 6 -6 9 -5 2 -10 -3 -3 -4Z", 2.3);
                    break;
                case "chill":
                case "grump":
                    if (p.Mood == "grump") dc.PushTransform(new RotateTransform(i == 0 ? 26 : -26));
                    Fill(Ink, "M-5 -2 H5 C6 10 -6 10 -5 -2Z");
                    Line("M-7 -2 H7", 3.4);
                    Oval(White, 2, 0, 1.6, 1.6);
                    if (p.Mood == "grump") dc.Pop();
                    break;
                default:
                    Oval(Ink, 0, 0, 6, 8.3);
                    Oval("#765474", 0, 4, 3.8, 2.5);
                    Oval(White, 1.6, -3, 2.4, 2.4);
                    Oval(White, -2, 3.4, 1, 1);
                    break;
            }
            dc.Pop();
        }
        Fill(Ink, "M60 66 Q65 64 70 66 Q70 69 65 70 Q60 69 60 66");
        switch (p.Mood)
        {
            case "laugh":
            case "wink":
            case "star":
                Fill(Ink, "M57 70 Q65 73 73 70 C72 84 58 84 57 70Z", 1.4);
                Fill(Coral, "M60 76 Q65 73 70 76 Q65 83 60 76");
                break;
            case "wow":
                Oval(Ink, 65, 76, 3.6, 4);
                break;
            case "grump":
                Line("M59 75 Q65 70 71 75", 2.4);
                break;
            default:
                Line("M65 69 Q64 76 57 72 M65 69 Q66 76 73 72", 2.3);
                break;
        }
    }

    private void Glasses()
    {
        if (p.Glasses == "none") return;
        Line("M23 54 L33 56 M58 58 Q64 54 69 58 M94 55 L98 53", 3);
        foreach (int x in new[] { 46, 81 })
        {
            dc.PushTransform(new TranslateTransform(x, 59));
            if (p.Glasses == "round") Oval("#24FFFFFF", 0, 0, 13.3, 13.3, 2.4);
            else Fill(p.Glasses == "sun" ? "#373451" : "#24FFFFFF",
                "M-13 -9 Q-15 -9 -13 2 Q-12 11 -3 11 H4 Q12 11 13 1 L14 -6 Q14 -10 10 -10 Z", 2.8);
            if (p.Glasses == "sun")
            {
                Fill("#7876A0", "M-11 4 L1 -8 H7 L-8 8 Z M-5 9 L11 -7 V-3 L-1 9Z");
                Line("M-10 -6 H-4", 1.7, White);
            }
            else Line("M-9 -5 L-6 -8", 1.8, White);
            dc.Pop();
        }
    }

    private void Hat()
    {
        switch (p.Hat)
        {
            case "phones":
                Fill(p.HatColor, "M96 49 Q108 47 108 59 Q109 74 98 73 L95 70Z", 2.6);
                Fill(Ink, "M93 51 Q93 46 100 48 L102 71 Q99 76 94 73 Z", 1);
                Fill(Ink, "M18 46 Q30 41 31 51 L31 71 Q30 80 18 76Z", 2);
                Fill(p.HatColor, "M22 47 C5 46 7 77 21 76 Q26 76 26 71 L26 53 Q26 47 22 47Z", 2.6);
                Fill(Shade, "M11 60 Q15 72 25 66 Q27 78 17 73 Q11 70 11 60");
                Line("M15 55 Q16 51 21 51", 2.4, White);
                Line("M15 62 V64 M19 59 V67 M23 61 V64", 1.8);
                break;
            case "knit":
            case "frog":
                Fill(p.HatColor, "M24 45 C22 5 91 3 95 39 L85 43 L37 52 Z", 3);
                Fill(Shade, "M26 40 Q24 25 48 19 Q36 26 37 39Z");
                if (p.Hat == "knit")
                {
                    Oval(p.HatColor, 52, 17, 8, 7, 2.6);
                    Line("M41 32 Q45 26 49 25 M57 30 L58 25 M74 30 L68 24", 2.2, Shade);
                }
                else
                {
                    foreach (int x in new[] { 40, 78 })
                    {
                        Oval(p.HatColor, x, 24, 11, 10, 2.6);
                        Oval(Cream, x, 24, 7, 7);
                        Oval(Ink, x + 1, 24, 3.7, 4.7);
                        Oval(White, x + 2, 22, 1.4, 1.4);
                    }
                }
                Fill(p.HatColor, "M24 37 Q58 26 94 34 Q101 36 98 46 C75 40 43 44 23 51 Q17 48 21 40Z", 2.8);
                Line("M27 40 Q47 33 77 35", 2, Light);
                if (p.Hat == "knit")
                {
                    Line("M28 41 L29 46 M34 39 L35 44 M40 38 L41 43 M46 37 L47 42 M52 36 L53 41 M58 36 L59 40 M64 36 L65 40 M86 36 L87 42 M92 37 L93 42", 1.6, Shade);
                    Fill(Cream, "M69 34 H83 V44 H69Z", 1.5);
                    Line("M73 39 H79", 1.8);
                }
                else Line("M53 36 Q59 42 66 36", 2.2);
                break;
            case "sprout":
                Line("M59 31 Q62 24 65 22", 3);
                Fill(p.HatColor, "M61 27 Q40 32 40 15 Q57 12 61 27Z M62 26 Q65 9 83 15 Q81 28 62 26Z", 2.5);
                Line("M49 21 L56 25 M68 22 L74 19", 1.6, Shade);
                break;
            case "cap":
                Fill(p.HatColor, "M21 49 C24 7 81 4 90 34 Q57 36 21 49Z", 3);
                Fill(Shade, "M23 46 Q31 13 62 18 Q43 22 43 40Z");
                Oval(p.HatColor, 52, 17, 4, 2, 2);
                Line("M38 35 Q40 26 49 22", 2, Light);
                Fill(p.HatColor, "M44 41 Q101 20 106 42 Q105 49 90 46 Q70 40 44 41Z", 2.7);
                Fill(Cream, "M66 20 L68 25 L74 26 L69 29 L69 34 L64 31 L59 34 L60 28 L56 25 L62 25 Z");
                break;
            case "flower":
                dc.PushTransform(new TranslateTransform(34, 39));
                for (int i = 0; i < 6; i++)
                {
                    dc.PushTransform(new RotateTransform(60 * i));
                    Oval(Cream, 0, -8, 5, 6.8, 1.8);
                    dc.Pop();
                }
                Oval(p.HatColor, 0, 0, 6, 6, 2);
                dc.Pop();
                break;
            case "bow":
                Fill(p.HatColor, "M38 34 Q18 28 20 40 Q21 54 40 39 Q58 44 54 28 Q51 18 38 34Z", 2.8);
                Line("M27 40 L37 37 L47 31", 2.6, Shade);
                Oval(p.HatColor, 38, 36, 5.3, 5.3, 2);
                Oval(White, 36, 34, 1.5, 1.5);
                break;
        }
    }
}

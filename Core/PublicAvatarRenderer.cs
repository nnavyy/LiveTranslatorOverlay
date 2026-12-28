using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using LiveTranslatorOverlay.Core.Profiles;
using ShapePath = System.Windows.Shapes.Path;

namespace LiveTranslatorOverlay.Core
{
    /// <summary>
    /// Composes layered portraits, classic illustrations or photos with profile decorations.
    /// </summary>
    public static class PublicAvatarRenderer
    {
        public static FrameworkElement BuildAvatar(UserProfile? profile, double size, ImageSource? photo = null)
        {
            var p = (profile ?? new UserProfile()).Clone(profile?.Id ?? "default", profile?.Name ?? "Translator");
            p.Normalize();
            var comp = p.Avatar;

            Color accent = UiAssets.ParseHexColor(comp.AccentColorHex, Color.FromRgb(0x38, 0xBD, 0xF8));
            Color banner = UiAssets.ParseHexColor(comp.BannerColorHex, Color.FromRgb(0x1E, 0x29, 0x3B));
            Color glow = MixColors(accent, Colors.White, 0.32);

            var root = new Canvas
            {
                Width = 120,
                Height = 120,
                ClipToBounds = false
            };

            bool isHex = comp.FrameStyle == "hex";
            Geometry portraitClip = isHex
                ? CreateHexGeometry(60, 60, 48)
                : new EllipseGeometry(new Point(60, 60), 49, 49);

            // Subtle ambient rim glow behind portrait when neon/prismatic/laurel
            if (comp.FrameStyle is "neon" or "prismatic" or "laurel" or "crest")
            {
                var halo = new Ellipse
                {
                    Width = 110,
                    Height = 110,
                    Fill = new RadialGradientBrush(
                        Color.FromArgb(0x46, accent.R, accent.G, accent.B),
                        Colors.Transparent)
                };
                Canvas.SetLeft(halo, 5);
                Canvas.SetTop(halo, 5);
                root.Children.Add(halo);
            }

            // Portrait surface (character illustration or custom/Google photo)
            var portraitContainer = new Grid
            {
                Width = 120,
                Height = 120,
                Clip = portraitClip,
                Background = new SolidColorBrush(Color.FromRgb(0x12, 0x13, 0x1A))
            };

            ImageSource? source = photo ?? UiAssets.LoadProfileAvatar(p);

            if (source != null)
            {
                // The portrait drawing has ears near the top corners. Fit them inside
                // the rim and keep the shoulders aligned with the bottom of the crop.
                bool layered = source is DrawingImage && comp.CharacterId == "mix";
                double inset = isHex ? 12 : 8;
                portraitContainer.Children.Add(new Image
                {
                    Source = source,
                    Margin = layered ? new Thickness(inset, inset + 4, inset, inset - 4) : new Thickness(0),
                    Stretch = Stretch.UniformToFill,
                    SnapsToDevicePixels = true
                });
            }
            else
            {
                portraitContainer.Children.Add(new Border
                {
                    Background = new LinearGradientBrush(banner, accent, 45)
                });
            }

            root.Children.Add(portraitContainer);

            // Frame decorations around portrait
            DrawFrame(root, comp.FrameStyle, accent, glow);

            // Corner flair ornament anchored on rim so portrait remains unobstructed
            DrawFlair(root, comp.FlairStyle, accent, glow);

            return new Viewbox
            {
                Width = size,
                Height = size,
                Stretch = Stretch.Uniform,
                Child = root
            };
        }

        public static Border BuildProfileBanner(UserProfile? profile, double height = 78,
            CornerRadius? cornerRadius = null, ImageSource? draft = null)
        {
            var p = profile?.Clone(profile.Id) ?? new UserProfile();
            p.Normalize();
            var comp = p.Avatar;
            var photo = draft ?? UiAssets.LoadAvatarFileFromAvatarsDir(p.CoverImage);
            var tint = UiAssets.ParseHexColor(comp.BannerColorHex, Color.FromRgb(30, 41, 59));
            var accent = UiAssets.ParseHexColor(p.AccentColorHex, Colors.DeepSkyBlue);
            return new Border
            {
                Height = height,
                CornerRadius = cornerRadius ?? new CornerRadius(15, 15, 0, 0),
                Background = photo == null ? ProfileCoverArt.Scene(comp.BannerStyle, tint, accent)
                    : new ImageBrush(photo) { Stretch = Stretch.UniformToFill }
            };
        }

        private static void DrawFrame(Canvas root, string frameStyle, Color accent, Color glow)
        {
            var cutout = new SolidColorBrush(Color.FromRgb(0x16, 0x18, 0x20));

            switch (frameStyle)
            {
                case "none":
                    var subtleRing = new Ellipse
                    {
                        Width = 100,
                        Height = 100,
                        Stroke = new SolidColorBrush(Color.FromArgb(0x45, 0xFF, 0xFF, 0xFF)),
                        StrokeThickness = 2
                    };
                    Canvas.SetLeft(subtleRing, 10);
                    Canvas.SetTop(subtleRing, 10);
                    root.Children.Add(subtleRing);
                    break;

                case "hex":
                    root.Children.Add(new ShapePath
                    {
                        Data = CreateHexGeometry(60, 60, 50),
                        Stroke = cutout,
                        StrokeThickness = 4.5
                    });
                    root.Children.Add(new ShapePath
                    {
                        Data = CreateHexGeometry(60, 60, 50),
                        Stroke = new LinearGradientBrush(glow, accent, 45),
                        StrokeThickness = 3.2
                    });
                    root.Children.Add(new ShapePath
                    {
                        Data = CreateHexGeometry(60, 60, 55),
                        Stroke = new SolidColorBrush(Color.FromArgb(0x55, accent.R, accent.G, accent.B)),
                        StrokeThickness = 1.4
                    });
                    break;

                case "double":
                    AddCircle(root, 50, cutout, 5);
                    AddCircle(root, 50.5, new SolidColorBrush(accent), 3.0);
                    AddCircle(root, 56, new SolidColorBrush(Color.FromArgb(0x78, glow.R, glow.G, glow.B)), 1.6);
                    break;

                case "laurel":
                    AddCircle(root, 50, cutout, 5);
                    AddCircle(root, 50.5, new LinearGradientBrush(Color.FromRgb(0xFE, 0xF0, 0x8A), Color.FromRgb(0xD9, 0x77, 0x06), 45), 3.2);
                    // Symmetrical golden laurel arcs along bottom sides
                    var laurelBrush = new SolidColorBrush(Color.FromRgb(0xFA, 0xCC, 0x15));
                    root.Children.Add(new ShapePath
                    {
                        Data = Geometry.Parse("M19,90 C10,76 9,58 15,44 M24,96 C15,84 14,68 18,54"),
                        Stroke = laurelBrush,
                        StrokeThickness = 2.6,
                        StrokeStartLineCap = PenLineCap.Round,
                        StrokeEndLineCap = PenLineCap.Round
                    });
                    root.Children.Add(new ShapePath
                    {
                        Data = Geometry.Parse("M101,90 C110,76 111,58 105,44 M96,96 C105,84 106,68 102,54"),
                        Stroke = laurelBrush,
                        StrokeThickness = 2.6,
                        StrokeStartLineCap = PenLineCap.Round,
                        StrokeEndLineCap = PenLineCap.Round
                    });
                    break;

                case "prismatic":
                    var prismBrush = new LinearGradientBrush
                    {
                        StartPoint = new Point(0, 0),
                        EndPoint = new Point(1, 1),
                        GradientStops =
                        {
                            new GradientStop(Color.FromRgb(0x38, 0xBD, 0xF8), 0.0),
                            new GradientStop(Color.FromRgb(0xC0, 0x84, 0xFC), 0.5),
                            new GradientStop(Color.FromRgb(0xFB, 0x71, 0x85), 1.0)
                        }
                    };
                    AddCircle(root, 50, cutout, 5);
                    var prismRing = AddCircle(root, 51, prismBrush, 4.2);
                    prismRing.Effect = new DropShadowEffect { Color = Color.FromRgb(0xC0, 0x84, 0xFC), BlurRadius = 10, ShadowDepth = 0, Opacity = 0.55 };
                    break;

                case "crest":
                    AddCircle(root, 50, cutout, 5);
                    AddCircle(root, 50.5, new LinearGradientBrush(glow, accent, 45), 3.4);
                    // Cardinal metallic diamond accents
                    var diamondBrush = new SolidColorBrush(glow);
                    foreach (var (cx, cy) in new[] { (60.0, 9.0), (60.0, 111.0), (9.0, 60.0), (111.0, 60.0) })
                    {
                        root.Children.Add(new ShapePath
                        {
                            Data = Geometry.Parse(FormattableString.Invariant($"M{cx},{cy - 4.5} L{cx + 4.5},{cy} L{cx},{cy + 4.5} L{cx - 4.5},{cy} Z")),
                            Fill = diamondBrush,
                            Stroke = cutout,
                            StrokeThickness = 1.2
                        });
                    }
                    break;

                case "ring":
                    AddCircle(root, 50, cutout, 5);
                    AddCircle(root, 50.5, new LinearGradientBrush(glow, accent, 45), 3.4);
                    break;

                case "neon":
                default:
                    AddCircle(root, 50, cutout, 5);
                    var neonRing = AddCircle(root, 50.5, new LinearGradientBrush(glow, accent, 45), 3.6);
                    neonRing.Effect = new DropShadowEffect { Color = accent, BlurRadius = 12, ShadowDepth = 0, Opacity = 0.65 };
                    break;
            }
        }

        private static Ellipse AddCircle(Canvas root, double radius, Brush stroke, double thickness)
        {
            var e = new Ellipse
            {
                Width = radius * 2,
                Height = radius * 2,
                Stroke = stroke,
                StrokeThickness = thickness
            };
            Canvas.SetLeft(e, 60 - radius);
            Canvas.SetTop(e, 60 - radius);
            root.Children.Add(e);
            return e;
        }

        private static void DrawFlair(Canvas root, string flairStyle, Color accent, Color glow)
        {
            if (flairStyle == "none") return;

            switch (flairStyle)
            {
                case "crown":
                    var crown = new ShapePath
                    {
                        Data = Geometry.Parse("M44,12 L50,3 L60,9 L70,3 L76,12 L73,18 H47 Z"),
                        Fill = new SolidColorBrush(Color.FromRgb(0xFA, 0xCC, 0x15)),
                        Stroke = new SolidColorBrush(Color.FromRgb(0x42, 0x20, 0x06)),
                        StrokeThickness = 1.4
                    };
                    root.Children.Add(crown);
                    break;

                case "sparkles":
                    var spark = new ShapePath
                    {
                        Data = Geometry.Parse("M96,12 L98.5,18.5 L105,21 L98.5,23.5 L96,30 L93.5,23.5 L87,21 L93.5,18.5 Z M107,28 L108.5,31.5 L112,33 L108.5,34.5 L107,38 L105.5,34.5 L102,33 L105.5,31.5 Z"),
                        Fill = new SolidColorBrush(Color.FromRgb(0xFE, 0xF0, 0x8A))
                    };
                    root.Children.Add(spark);
                    break;

                case "bubble":
                    var bubble = new Border
                    {
                        Width = 26,
                        Height = 22,
                        CornerRadius = new CornerRadius(9, 9, 9, 3),
                        Background = new SolidColorBrush(accent),
                        BorderBrush = new SolidColorBrush(Color.FromRgb(0x12, 0x13, 0x1A)),
                        BorderThickness = new Thickness(1.8),
                        Child = new ShapePath
                        {
                            Data = Geometry.Parse("M5,11 A1.5,1.5 0 1,1 5,8 A1.5,1.5 0 1,1 5,11 M11,11 A1.5,1.5 0 1,1 11,8 A1.5,1.5 0 1,1 11,11 M17,11 A1.5,1.5 0 1,1 17,8 A1.5,1.5 0 1,1 17,11"),
                            Fill = Brushes.White,
                            Stretch = Stretch.Uniform,
                            Margin = new Thickness(4, 5, 4, 5)
                        }
                    };
                    Canvas.SetLeft(bubble, 86);
                    Canvas.SetTop(bubble, 86);
                    root.Children.Add(bubble);
                    break;

                case "headphones":
                    root.Children.Add(new ShapePath
                    {
                        Data = Geometry.Parse("M78 97 V91 A13 13 0 0 1 104 91 V97"),
                        Stroke = new SolidColorBrush(glow), StrokeThickness = 3
                    });
                    root.Children.Add(new ShapePath
                    {
                        Data = Geometry.Parse("M76 91H84V103H76Z M98 91H106V103H98Z"),
                        Fill = new SolidColorBrush(accent), Stroke = Brushes.Black, StrokeThickness = 1
                    });
                    break;
                case "wave":
                    var badge = new Border
                    {
                        Width = 26,
                        Height = 26,
                        CornerRadius = new CornerRadius(13),
                        Background = new SolidColorBrush(Color.FromRgb(0x12, 0x13, 0x1A)),
                        BorderBrush = new SolidColorBrush(accent),
                        BorderThickness = new Thickness(1.8),
                        Child = new ShapePath
                        {
                            Data = Geometry.Parse("M4,13 V9 M8,15 V6 M12,13 V8"),
                            Stroke = new SolidColorBrush(glow),
                            StrokeThickness = 2.0,
                            StrokeStartLineCap = PenLineCap.Round,
                            StrokeEndLineCap = PenLineCap.Round,
                            Stretch = Stretch.Uniform,
                            Margin = new Thickness(5)
                        }
                    };
                    Canvas.SetLeft(badge, 86);
                    Canvas.SetTop(badge, 86);
                    root.Children.Add(badge);
                    break;

                case "moon":
                    root.Children.Add(new ShapePath
                    {
                        Data = Geometry.Parse("M104,14 A9,9 0 1,0 112,26 A7,7 0 1,1 104,14 Z"),
                        Fill = new SolidColorBrush(Color.FromRgb(0xFE, 0xF0, 0x8A))
                    });
                    break;

                case "star":
                    var starBadge = new Border
                    {
                        Width = 24,
                        Height = 24,
                        CornerRadius = new CornerRadius(12),
                        Background = new SolidColorBrush(Color.FromRgb(0x12, 0x13, 0x1A)),
                        BorderBrush = new SolidColorBrush(accent),
                        BorderThickness = new Thickness(1.6),
                        Child = new ShapePath
                        {
                            Data = Geometry.Parse("M8,1 L10,5.5 L15,6 L11.3,9.2 L12.4,14 L8,11.4 L3.6,14 L4.7,9.2 L1,6 L6,5.5 Z"),
                            Fill = new SolidColorBrush(Color.FromRgb(0xFA, 0xCC, 0x15)),
                            Stretch = Stretch.Uniform,
                            Margin = new Thickness(4)
                        }
                    };
                    Canvas.SetLeft(starBadge, 86);
                    Canvas.SetTop(starBadge, 86);
                    root.Children.Add(starBadge);
                    break;
            }
        }

        private static Geometry CreateHexGeometry(double cx, double cy, double r)
        {
            var points = new PointCollection(6);
            for (int i = 0; i < 6; i++)
            {
                double angle = (60 * i - 30) * Math.PI / 180.0;
                points.Add(new Point(cx + r * Math.Cos(angle), cy + r * Math.Sin(angle)));
            }
            var figure = new PathFigure { StartPoint = points[0], IsClosed = true };
            for (int i = 1; i < points.Count; i++)
                figure.Segments.Add(new LineSegment(points[i], true));
            return new PathGeometry(new[] { figure });
        }

        private static Color MixColors(Color a, Color b, double weightB)
        {
            double w = Math.Clamp(weightB, 0, 1);
            return Color.FromRgb(
                (byte)Math.Round(a.R * (1 - w) + b.R * w),
                (byte)Math.Round(a.G * (1 - w) + b.G * w),
                (byte)Math.Round(a.B * (1 - w) + b.B * w));
        }
    }
}

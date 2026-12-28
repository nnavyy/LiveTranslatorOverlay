using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using ShapePath = System.Windows.Shapes.Path;

namespace LiveTranslatorOverlay.Core
{
    /// <summary>
    /// Single Source of Truth WPF renderer for all CommunityBadge medallions, shelves, and achievement cards.
    /// </summary>
    public static class CommunityBadgeVisual
    {
        internal static CommunityBadge[] ForLocalProfile(CommunityClient client, long seconds)
        {
            var session = client.GetCachedSession();
            long guest = client.GetGuestDonations()?.TotalDonatedCents ?? 0;
            bool donated = guest > 0 || session?.History?.Any(h =>
                string.Equals(h.OfferId, "donation", StringComparison.OrdinalIgnoreCase) && h.Cents > 0) == true;
            bool leads = seconds > 0 && Profiles.ProfileManager.Instance.GetAllProfiles().All(p => seconds >= p.TotalAudioSeconds);
            var ids = CommunityBadge.ResolveIds(session?.ActiveTier, (session?.TotalDonatedCents ?? 0) + guest,
                donated, seconds, leads);
            return CommunityBadge.All.Where(b => ids.Contains(b.Id)).ToArray();
        }

        public static UIElement CreateIcon(CommunityBadge badge, double size = 20, Thickness? margin = null, bool unlocked = true, long? activeSeconds = null)
        {
            FrameworkElement medal;
            if (SystemParameters.HighContrast || !CommunityBadge.All.Contains(badge))
            {
                var canvas = new Canvas { Width = 28, Height = 28 };
                foreach (var path in new[] { badge.Body, badge.Detail })
                    canvas.Children.Add(new ShapePath
                    {
                        Data = Geometry.Parse(path), Stroke = SystemColors.WindowTextBrush,
                        StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Round
                    });
                medal = new Viewbox { Child = canvas };
            }
            else
            {
                medal = new Image
                {
                    Source = MedalArt.Get(badge, size <= 28), Stretch = Stretch.Uniform,
                    Opacity = unlocked ? 1 : .58, SnapsToDevicePixels = true
                };
            }
            medal.Width = medal.Height = size;
            medal.Margin = margin ?? new Thickness();
            var tier = activeSeconds is long seconds
                ? TranslationLevels.Goals.LastOrDefault(g => g.Badge == badge && g.Seconds <= seconds)
                : null;
            string name = tier?.Name ?? badge.Name;
            medal.ToolTip = $"{name} · {badge.TierTag}\n{badge.Description}";
            AutomationProperties.SetName(medal, $"{name}, {(unlocked ? "earned" : "locked")}");
            return medal;
        }

        public static Border CreateBadgeShelf(IEnumerable<CommunityBadge> badges, double iconSize = 20, long? activeSeconds = null)
        {
            var badgeArray = badges.ToArray();
            var row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            for (int i = 0; i < badgeArray.Length; i++)
            {
                row.Children.Add(CreateIcon(
                    badgeArray[i],
                    size: iconSize,
                    margin: new Thickness(0, 0, i == badgeArray.Length - 1 ? 0 : 5, 0),
                    unlocked: true, activeSeconds: activeSeconds));
            }

            return new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(0xE8, 0x11, 0x12, 0x18)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(0x28, 0xFF, 0xFF, 0xFF)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(7, 4, 7, 4),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = badgeArray.Length > 0 ? Visibility.Visible : Visibility.Collapsed,
                Child = row
            };
        }

        private static TextBlock Label(string text, double size, string color, bool bold = false) => new()
        {
            Text = text, Foreground = ParseBrush(color, SystemColors.WindowTextBrush), FontSize = size,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center
        };

        private static FrameworkElement StarTrack(CommunityBadge badge, long seconds)
        {
            var row = new UniformGrid { Rows = 1, Columns = 3, MaxWidth = 130, Margin = new Thickness(0, 9, 0, 0) };
            var star = Geometry.Parse("M10 1 L12.9 6.8 19.3 7.8 14.65 12.3 15.75 18.7 10 15.7 4.25 18.7 5.35 12.3 .7 7.8 7.1 6.8 Z");
            star.Freeze();
            foreach (var goal in TranslationLevels.Goals.Where(g => g.Badge == badge))
            {
                bool earned = seconds >= goal.Seconds;
                var ink = ParseBrush(earned ? badge.Color : "#898E9F", SystemColors.WindowTextBrush);
                var mark = new ShapePath
                {
                    Data = star, Width = 16, Height = 16, Stretch = Stretch.Uniform,
                    StrokeLineJoin = PenLineJoin.Round, StrokeThickness = 1.4, Stroke = ink,
                    Fill = earned ? ink : Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Center
                };
                string hours = $"{goal.Seconds / 3600} h";
                string hint = $"{goal.Name}, {hours} active, {(earned ? "earned" : "locked")}";
                AutomationProperties.SetName(mark, hint);
                var time = Label(hours, 11.5, earned ? "#F4F5FA" : "#B9BDCD");
                time.Margin = new Thickness(0, 3, 0, 0);
                row.Children.Add(new StackPanel { ToolTip = hint, Children = { mark, time } });
            }
            return row;
        }

        internal static Border CreateShowcaseCard(CommunityBadge badge, bool unlocked, string requirement, bool next = false, long? seconds = null)
        {
            string state = unlocked ? "Earned" : next ? "Up next" : "Locked";
            if (seconds.HasValue && unlocked)
            {
                int stars = TranslationLevels.Goals.Count(g => g.Badge == badge && g.Seconds <= seconds.Value);
                state = stars == 3 ? "Complete" : $"{stars} of 3 stars";
            }
            var label = Label(state, 11.5, unlocked || next ? badge.Color : "#ACB1C1", true);
            var glyph = new ShapePath
            {
                Width = 10, Height = 10, Stretch = Stretch.Uniform, Stroke = label.Foreground,
                StrokeThickness = 1.5, StrokeLineJoin = PenLineJoin.Round, VerticalAlignment = VerticalAlignment.Center,
                Data = Geometry.Parse(unlocked ? "M1 6L4 9 11 2" : next ? "M1 6H11 M6 1L11 6 6 11" :
                    "M2 5H10V12H2Z M3 5V3A3 3 0 0 1 9 3V5"),
                Margin = new Thickness(0, 1, 5, 0)
            };
            var status = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 7, 0, 0), Children = { glyph, label } };
            var title = Label(badge.Name, 14, "#F7F7FC", true);
            var description = Label(requirement, 12, "#BDC0CF");
            description.Margin = new Thickness(0, 2, 0, 0);
            var panel = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Children = { CreateIcon(badge, 80, new Thickness(0, 0, 0, 7), unlocked, seconds), title,
                    seconds.HasValue ? StarTrack(badge, seconds.Value) : description, status }
            };
            var card = new Border
            {
                Background = ParseBrush(unlocked ? badge.AccentFill : "#1C1D25", SystemColors.WindowBrush),
                BorderBrush = ParseBrush(next ? badge.Color : unlocked ? "#65" + badge.Color[1..] : "#353641", SystemColors.WindowTextBrush),
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(13), Padding = new Thickness(6, 12, 6, 13),
                Margin = new Thickness(4), Child = panel
            };
            AutomationProperties.SetName(card, $"{badge.Name}, {state}, {requirement}");
            return card;
        }

        internal static FrameworkElement Collection(long seconds, ISet<string> unlocked)
        {
            var panel = new StackPanel { Margin = new Thickness(20, 18, 20, 18) };
            seconds = Math.Max(0, seconds);
            var (level, next, ratio) = TranslationLevels.At(seconds);
            var milestones = new UniformGrid { Columns = 4 };
            var support = new UniformGrid { Columns = 3 };
            foreach (var (badge, goal) in CommunityBadge.Milestones)
            {
                bool got = seconds >= goal;
                milestones.Children.Add(CreateShowcaseCard(badge, got, $"{goal / 3600} h active", badge == next?.Badge, seconds));
            }
            foreach (var badge in CommunityBadge.SupportBadges)
                support.Children.Add(CreateShowcaseCard(badge, unlocked.Contains(badge.Id),
                    badge == CommunityBadge.Donor ? "Any donation" : badge == CommunityBadge.Supporter ? "$19.99 license" : "$100 license"));

            TextBlock Left(string text, double size, string color, bool bold = false)
            {
                var t = Label(text, size, color, bold);
                t.TextAlignment = TextAlignment.Left;
                t.HorizontalAlignment = HorizontalAlignment.Stretch;
                return t;
            }
            var count = Left($"Level {level} of {TranslationLevels.Goals.Count}", 13, "#CED3E0", true);
            count.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(count, Dock.Right);
            panel.Children.Add(new DockPanel { Margin = new Thickness(4, 0, 4, 8),
                Children = { count, Left("Translation time", 22, "#F4F5FA", true) } });
            var caption = next == null ? "All stars earned" : $"{TranslationLevels.Duration(next.Seconds - seconds)} to {next.Name}";
            var trail = Left($"{TranslationLevels.Duration(seconds)} active   ·   {caption}", 13, "#C3C8D9");
            trail.Margin = new Thickness(4, 0, 4, 8);
            panel.Children.Add(trail);
            var track = new Grid { Height = 5, Margin = new Thickness(4, 0, 4, 12) };
            track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ratio, GridUnitType.Star) });
            track.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1 - ratio, GridUnitType.Star) });
            var bed = new Border { Background = ParseBrush("#323641", SystemColors.GrayTextBrush), CornerRadius = new CornerRadius(3) };
            Grid.SetColumnSpan(bed, 2);
            track.Children.Add(bed);
            track.Children.Add(new Border { Background = ParseBrush(next?.Badge.Color ?? "#67D9BE", SystemColors.HighlightBrush),
                CornerRadius = new CornerRadius(3) });
            panel.Children.Add(track);
            panel.Children.Add(milestones);

            var champion = CommunityBadge.TopTranslator;
            bool leads = unlocked.Contains(champion.Id);
            var cup = CreateIcon(champion, 60, new Thickness(0, 0, 15, 0), leads);
            var rank = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children =
            {
                Left(champion.Name, 15, "#FFDA88", true),
                Left(leads ? "Your profile leads in active time on this PC." : "Lead the profiles on this PC in active translation time.", 12.5, "#D0C8BB")
            }};
            panel.Children.Add(new Border { Margin = new Thickness(4, 10, 4, 16), Padding = new Thickness(14, 8, 14, 8),
                Background = ParseBrush("#272219", SystemColors.WindowBrush), CornerRadius = new CornerRadius(12),
                Child = new DockPanel { Children = { cup, rank } } });
            var heading = Left("Community support", 17, "#F4F5FA", true);
            heading.Margin = new Thickness(4, 0, 4, 6);
            panel.Children.Add(heading);
            panel.Children.Add(support);
            panel.SizeChanged += (_, _) =>
            {
                milestones.Columns = panel.ActualWidth < 560 ? 2 : 4;
                support.Columns = panel.ActualWidth < 400 ? 1 : 3;
            };
            return panel;
        }

        public static Border CreateCompactOfferBadge(CommunityBadge badge)
        {
            var ink = ParseBrush(badge.Color, SystemColors.WindowTextBrush);
            Color accentColor = ink is SolidColorBrush sc ? sc.Color : Color.FromRgb(0x38, 0xBD, 0xF8);

            var row = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    CreateIcon(badge, size: 22, margin: new Thickness(0, 0, 8, 0), unlocked: true),
                    new StackPanel
                    {
                        VerticalAlignment = VerticalAlignment.Center,
                        Children =
                        {
                            new TextBlock
                            {
                                Text = badge.Name,
                                FontSize = 11.5,
                                FontWeight = FontWeights.SemiBold,
                                Foreground = ink
                            },
                            new TextBlock
                            {
                                Text = badge.TierTag,
                                FontSize = 10.5,
                                Foreground = new SolidColorBrush(Color.FromRgb(0x9A, 0x9A, 0xA6))
                            }
                        }
                    }
                }
            };

            return new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(0x20, accentColor.R, accentColor.G, accentColor.B)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(0x55, accentColor.R, accentColor.G, accentColor.B)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(8, 5, 10, 5),
                HorizontalAlignment = HorizontalAlignment.Left,
                ToolTip = $"{badge.Name} · {badge.TierTag}\n{badge.Description}",
                Child = row
            };
        }

        public static Border CreateChip(CommunityBadge badge, bool showTierTag = false)
        {
            var ink = ParseBrush(badge.Color, SystemColors.WindowTextBrush);
            Color accentColor = ink is SolidColorBrush sc ? sc.Color : Color.FromRgb(0x38, 0xBD, 0xF8);

            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(CreateIcon(badge, size: 18, margin: new Thickness(0, 0, 6, 0), unlocked: true));
            row.Children.Add(new TextBlock
            {
                Text = showTierTag ? $"{badge.Name} · {badge.TierTag}" : badge.Name,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = ink,
                VerticalAlignment = VerticalAlignment.Center
            });

            return new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(0x1E, accentColor.R, accentColor.G, accentColor.B)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(0x66, accentColor.R, accentColor.G, accentColor.B)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(8, 4, 11, 4),
                Margin = new Thickness(0, 0, 6, 6),
                ToolTip = $"{badge.Name} · {badge.TierTag}\n{badge.Description}",
                Child = row
            };
        }

        private static Brush ParseBrush(string color, Brush highContrast) =>
            SystemParameters.HighContrast ? highContrast : (Brush)new BrushConverter().ConvertFromInvariantString(color)!;
    }
}

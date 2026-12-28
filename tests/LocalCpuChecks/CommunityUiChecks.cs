using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using LiveTranslatorOverlay.Core;

internal static class CommunityUiChecks
{
    public static void Run(string screenshots)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try { CheckSupport(screenshots); }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error != null) throw new InvalidOperationException("Community window check failed.", error);
    }

    private static void CheckSupport(string screenshots)
    {
        var fixture = Directory.CreateTempSubdirectory("community-ui-");
        AppContext.SetData("LiveTranslatorOverlay.DataDirectory", fixture.FullName);
        AppContext.SetData("LiveTranslatorOverlay.HardwareSeed", "community-layout-fixture");
        Directory.CreateDirectory(screenshots);
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var window = new CommunityWindow(null!, TimeSpan.Zero, showSupport: true)
        {
            WindowStartupLocation = WindowStartupLocation.Manual, Left = -10000, Top = -10000,
            ShowActivated = false, ShowInTaskbar = false
        };
        try
        {
            window.Show();
            var layout = (Panel)window.Content;
            // The bitmap contains the client area; include the native window's background.
            layout.SetCurrentValue(Panel.BackgroundProperty, window.Background);
            var tabs = Visuals<TabControl>(layout).Single();
            var support = (ScrollViewer)((TabItem)tabs.SelectedItem).Content;
            Check(tabs.SelectedIndex == 1, "Support opens directly");
            foreach (var (width, height) in new[] { (718, 718), (480, 600) })
            {
                window.Width = width;
                window.Height = height;
                support.ScrollToTop();
                Refresh(window);
                Snapshot(layout, Path.Combine(screenshots, $"support-{width}.png"));
                var close = Visuals<Button>(layout).Single(b => b.IsCancel);
                var terms = Visuals<Button>(layout).Single(b => Equals(b.Content, "Terms and privacy"));
                bool Fits(FrameworkElement element)
                {
                    var bounds = element.TransformToAncestor(layout).TransformBounds(new Rect(element.RenderSize));
                    return bounds.Width > 0 && bounds.Height > 0 && bounds.Left >= -1 && bounds.Right <= layout.ActualWidth + 1 &&
                        bounds.Top >= -1 && bounds.Bottom <= layout.ActualHeight + 1;
                }
                Check(support.ScrollableWidth == 0 && Fits(close) && Fits(terms), $"{width} DIP window scrolls vertically with both footer actions in view");
            }
            var radios = Visuals<RadioButton>(support).ToDictionary(AutomationProperties.GetAutomationId);
            Check(radios.Count == 3 && radios["SupportOffer_donation"].IsChecked == true, "Guest starts with the donation amount");
            var account = Visuals<Expander>(support).Single(x => AutomationProperties.GetAutomationId(x) == "SupportAccount");
            var submit = Visuals<Button>(support).Single(x => AutomationProperties.GetAutomationId(x) == "SupportSubmit");
            Check(!account.IsExpanded, "Account details are initially collapsed");
            radios["SupportOffer_supporter"].IsChecked = true;
            Check(Equals(submit.Content, "Sign in to continue"), "A lifetime tier offers sign-in");
            submit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Refresh(window);
            var device = Visuals<Expander>(account).Single(x => AutomationProperties.GetAutomationId(x) == "SupportDeviceDetails");
            Check(account.IsExpanded && !device.IsExpanded && Visuals<TextBox>(account).Count(x =>
                x.IsVisible && AutomationProperties.GetLabeledBy(x) is TextBlock) == 2, "Sign-in opens labeled email and code fields with device details collapsed");
            window.Width = 718; window.Height = 718;
            var frame = new DispatcherFrame();
            var settle = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            settle.Tick += (_, _) => { settle.Stop(); frame.Continue = false; };
            settle.Start();
            Dispatcher.PushFrame(frame);
            var email = Visuals<TextBox>(account).Single(x => AutomationProperties.GetName(x) == "Email address");
            email.BringIntoView();
            Refresh(window);
            Snapshot(layout, Path.Combine(screenshots, "account-718.png"));
            tabs.SelectedIndex = 2;
            Refresh(window);
            var achievements = (ScrollViewer)((TabItem)tabs.SelectedItem).Content;
            foreach (int width in new[] { 718, 480 })
            {
                window.Width = width;
                Refresh(window);
                var cards = Visuals<System.Windows.Controls.Primitives.UniformGrid>(achievements).First();
                Check(cards.Columns == (width == 718 ? 4 : 2) && cards.Children.Count == 4 &&
                    achievements.ScrollableWidth == 0 && cards.ActualWidth <= achievements.ViewportWidth,
                    $"Achievements reflows at {width} DIP without horizontal scrolling");
                Snapshot(layout, Path.Combine(screenshots, $"achievements-{width}.png"));
            }
            tabs.SelectedIndex = 0;
            var rankings = (ScrollViewer)((TabItem)tabs.SelectedItem).Content;
            foreach (int width in new[] { 718, 480 })
            {
                window.Width = width;
                rankings.ScrollToTop();
                Refresh(window);
                var edit = Visuals<Button>(rankings).Single(x => Equals(x.Content, "Edit profile"));
                Check(rankings.ScrollableWidth == 0 && edit.IsVisible && edit.ActualWidth > 0,
                    $"Rankings shows the profile editor action at {width} DIP");
                Snapshot(layout, Path.Combine(screenshots, $"ranking-card-{width}.png"));
            }
        }
        finally
        {
            window.Close();
            app.Shutdown();
            fixture.Delete(recursive: true);
        }
    }

    private static void Refresh(Window window)
    {
        window.UpdateLayout();
        window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        window.UpdateLayout();
    }

    private static IEnumerable<T> Visuals<T>(DependencyObject root) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match) yield return match;
            foreach (var descendant in Visuals<T>(child)) yield return descendant;
        }
    }

    private static void Snapshot(FrameworkElement content, string path)
    {
        var image = new RenderTargetBitmap((int)Math.Ceiling(content.ActualWidth), (int)Math.Ceiling(content.ActualHeight),
            96, 96, PixelFormats.Pbgra32);
        image.Render(content);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var stream = new FileStream(path, FileMode.CreateNew);
        encoder.Save(stream);
        Console.WriteLine($"Rendered {path}");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        Console.WriteLine($"PASS: {message}");
    }
}

using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using LiveTranslatorOverlay.Core;

namespace LiveTranslatorOverlay;

public partial class MainWindow
{
    private void BtnPrivacy_Click(object sender, RoutedEventArgs e) => ShowPrivacyDialog(this);

    internal static void ShowPrivacyDialog(Window? owner)
    {
        var window = new Window
        {
            Title = "Privacy, terms and license",
            Owner = owner,
            Width = 700,
            Height = 600,
            MinWidth = 370,
            MinHeight = 315,
            WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
            Icon = UiAssets.AppIcon,
            Background = new SolidColorBrush(Color.FromRgb(18, 18, 23)),
            Foreground = Brushes.White,
            Content = App.CreateTermsView(selectedTab: 1),
            ShowInTaskbar = false
        };
        if (window.Content is FrameworkElement view)
            view.Margin = new Thickness(20, 16, 20, 16);
        window.SourceInitialized += (_, _) => CaptureExclusion.ExcludeFromCapture(window);
        window.ShowDialog();
    }

    private void BtnDeveloperWindow_Click(object sender, RoutedEventArgs e)
    {
        if (_developerWindow != null && _developerWindow.IsLoaded)
        {
            _developerWindow.Activate();
            return;
        }

        _developerWindow = new DeveloperWindow(this)
        {
            Owner = this
        };
        _developerWindow.Closed += (_, _) => _developerWindow = null;
        _developerWindow.ShowDialog();
    }

    private void BtnDeveloper_Click(object sender, RoutedEventArgs e) => BtnDeveloperWindow_Click(sender, e);
}

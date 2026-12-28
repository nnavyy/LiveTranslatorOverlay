using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LiveTranslatorOverlay;
using LiveTranslatorOverlay.Core;
using LiveTranslatorOverlay.Core.Auth;
using LiveTranslatorOverlay.Core.Localization;
using LiveTranslatorOverlay.Core.Profiles;

internal static class DevProfileChecks
{
    public static void Run(Action<bool, string> check, string output)
    {
        Directory.CreateDirectory(output);
        Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        AppContext.SetData("LiveTranslatorOverlay.HardwareSeed", "profile-layout-fixture");
        var studio = new ProfileStudioWindow(new UserProfile { Name = "Akira", LanguageTag = "EN · JP · ID",
            Bio = "Here for the stories.", TotalAudioSeconds = 12 * 3600 + 34 * 60, Avatar = new AvatarComposition { CharacterId = "kitsune" } });
        var presets = (Panel)studio.FindName("QuickLooks");
        check(((FrameworkElement)studio.FindName("DevAppearance")).Visibility == Visibility.Visible && presets.Children.Count == 4,
            "Profile editor offers four visual styles");
        static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        static UserProfile Draft(ProfileStudioWindow editor) => (UserProfile)typeof(ProfileStudioWindow)
            .GetField("_working", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(editor)!;
        ((TextBox)studio.FindName("TxtProfileBio")).Text = "Here for the stories.";
        ((CheckBox)studio.FindName("ChkPublicUsage")).IsChecked = false;
        Click((Button)presets.Children[1]);
        check(Draft(studio).Avatar.BannerStyle == "sakura" && Draft(studio).Avatar.CharacterId == "kitsune" &&
            Draft(studio).Bio == "Here for the stories." && ((CheckBox)studio.FindName("ChkPublicUsage")).IsChecked == false,
            "Changing a style preserves portrait, identity and visibility");
        var tabs = (Panel)studio.FindName("PortraitTabs");
        var choices = (Panel)studio.FindName("PanelPrimaryOptions");
        var swatches = (Panel)studio.FindName("PanelPrimaryColors");
        void Pick(Panel panel, string id) => Click(panel.Children.OfType<Button>().Single(b => Equals(b.Tag, id)));
        Pick(choices, "echo");
        Snapshot(studio, Path.Combine(output, "studio.png"));
        void AssemblePortrait(bool capture)
        {
            Pick(tabs, "Head");
            Pick(choices, "tabby");
            Pick(swatches, Portrait.Furs[5]);
            if (capture) Snapshot(studio, Path.Combine(output, "heads.png"));
            Pick(tabs, "Mood");
            Pick(choices, "wink");
            if (capture) Snapshot(studio, Path.Combine(output, "mood.png"));
            Pick(tabs, "Outfit");
            Pick(choices, "scarf");
            Pick(swatches, Portrait.Dyes[2]);
            if (capture) Snapshot(studio, Path.Combine(output, "outfit.png"));
            Pick(tabs, "Hats");
            Pick(choices, "sprout");
            Pick(swatches, Portrait.Dyes[5]);
            if (capture) Snapshot(studio, Path.Combine(output, "hats.png"));
            Pick(tabs, "Glasses");
            Pick(choices, "round");
            if (capture) Snapshot(studio, Path.Combine(output, "glasses.png"));
        }
        AssemblePortrait(true);
        var mix = new Portrait("tabby", "wink", "sprout", "round", "scarf", Portrait.Furs[5], Portrait.Dyes[2], Portrait.Dyes[5]);
        var composed = Draft(studio).Avatar;
        check(composed.CharacterId == "mix" && composed.Parts == mix && composed.BannerStyle == "sakura" &&
            AvatarComposition.TryParseSpec(composed.ToCompactSpec(), out var decoded) && decoded.Parts == mix,
            "Head, expression, hat, glasses, clothes and three colors change independently and round-trip");
        Click((Button)presets.Children[2]);
        check(Draft(studio).Avatar.Parts == mix, "Styles preserve every portrait part");
        Click((Button)studio.FindName("BtnUndoLook"));
        Pick(tabs, "Classic");
        Pick(choices, "owl");
        check(Draft(studio).Avatar.CharacterId == "owl", "Classic art remains selectable");
        Click((Button)studio.FindName("BtnUndoLook"));
        check(Draft(studio).Avatar.Parts == mix && Draft(studio).Avatar.CharacterId == "mix", "Undo restores layered portrait");
        Pick(tabs, "Looks");
        while (Draft(studio).Avatar.CharacterId != "kitsune" && ((Button)studio.FindName("BtnUndoLook")).IsEnabled)
            Click((Button)studio.FindName("BtnUndoLook"));
        check(Draft(studio).Avatar.CharacterId == "kitsune", "Undo restores original classic portrait");
        Click((Button)studio.FindName("BtnUndoLook"));
        check(Draft(studio).Avatar.BannerStyle == "aurora", "Undo restores the previous appearance");
        var options = (Panel)studio.FindName("PanelPrimaryOptions");
        var coverHost = (ContentControl)studio.FindName("BannerPreviewHost");
        Click((Button)studio.FindName("EditCover"));
        check(((RadioButton)studio.FindName("PartTabBanner")).IsChecked == true && options.Children.Count == 8,
            "Editing the banner opens eight illustrated scenes");
        Click((Button)options.Children[4]);
        check(Draft(studio).Avatar.BannerStyle == "ocean" && ((Border)coverHost.Content).Background is DrawingBrush,
            "Choosing a scene updates the live banner");
        Snapshot(studio, Path.Combine(output, "banner.png"));
        studio.PreviewCover(Path.Combine(output, "studio.png"));
        string folder = ProfileManager.GetAvatarsDirectory();
        check(((Border)coverHost.Content).Background is ImageBrush &&
            (!Directory.Exists(folder) || !Directory.EnumerateFiles(folder, "cover-*.png").Any()),
            "Photo banners stay in memory until save");
        Click((Button)studio.FindName("BtnRemoveCover"));
        check(((Border)coverHost.Content).Background is DrawingBrush, "Removing a photo restores the selected scene");
        Click((Button)studio.FindName("BtnUndoLook"));
        check(((Border)coverHost.Content).Background is ImageBrush, "Undo restores the photo draft");
        Click((Button)studio.FindName("BtnUndoLook"));
        Click((Button)studio.FindName("EditDetails"));
        object unchanged = coverHost.Content;
        ((TextBox)studio.FindName("TxtProfileBio")).Text = "Translating live from Tokyo.";
        check(((TextBlock)studio.FindName("PreviewBioText")).Text == "Translating live from Tokyo." &&
            ReferenceEquals(coverHost.Content, unchanged), "Typing updates the bio without recreating the artwork");
        var show = (CheckBox)studio.FindName("ChkShowBadges");
        var shelf = (ContentControl)studio.FindName("PreviewBadgeShelfHost");
        show.IsChecked = false;
        check(shelf.Visibility == Visibility.Collapsed, "Hidden badges disappear from the card");
        show.IsChecked = true;
        check(shelf.Visibility == Visibility.Visible && shelf.Content != null, "Visible badges return to the live preview");
        Snapshot(studio, Path.Combine(output, "about.png"));
        ((RadioButton)studio.FindName("PartTabFrame")).IsChecked = true;
        Click((Button)options.Children[6]);
        check(options.Children.Count == 8 && Draft(studio).Avatar.FrameStyle == "double", "Frames update independently");
        Snapshot(studio, Path.Combine(output, "frames.png"));
        ((RadioButton)studio.FindName("PartTabFlair")).IsChecked = true;
        Click((Button)options.Children[5]);
        check(options.Children.Count == 8 && Draft(studio).Avatar.FlairStyle == "wave", "Flair updates independently");
        Snapshot(studio, Path.Combine(output, "flair.png"));
        Click((Button)studio.FindName("EditPortrait"));
        Click((Button)studio.FindName("BtnRandomizeAvatar"));
        check(options.Children.Count == 8 && Draft(studio).Avatar.CharacterId != "kitsune" &&
            Draft(studio).Avatar.BannerStyle == "ocean" && Draft(studio).Avatar.FrameStyle == "double" &&
            Draft(studio).Avatar.FlairStyle == "wave", "Shuffle always changes just the character");
        Click((Button)studio.FindName("BtnUndoLook"));
        AssemblePortrait(false);
        var strip = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (int size in new[] { 182, 90, 78, 48, 42 })
            strip.Children.Add(PublicAvatarRenderer.BuildAvatar(Draft(studio), size));
        var bounds = new Size(440, 182);
        strip.Measure(bounds);
        strip.Arrange(new Rect(bounds));
        strip.UpdateLayout();
        Render(strip, bounds, new SolidColorBrush(Color.FromRgb(26, 28, 34)), Path.Combine(output, "sizes.png"));
        var crops = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4 };
        var cropProfile = Draft(studio).Clone(null);
        cropProfile.Avatar.FlairStyle = "none";
        foreach (var frame in new[] { "ring", "hex" })
        {
            cropProfile.Avatar.FrameStyle = frame;
            foreach (var look in Portrait.Looks)
            {
                cropProfile.Avatar.Parts = look.Value;
                crops.Children.Add(PublicAvatarRenderer.BuildAvatar(cropProfile, 154));
            }
        }
        var gridSize = new Size(616, 616);
        crops.Measure(gridSize);
        crops.Arrange(new Rect(gridSize));
        crops.UpdateLayout();
        Render(crops, gridSize, new SolidColorBrush(Color.FromRgb(26, 28, 34)), Path.Combine(output, "crops.png"));
        Pick(tabs, "Looks");
        studio.Width = studio.MinWidth;
        studio.Height = studio.MinHeight;
        Snapshot(studio, Path.Combine(output, "compact.png"));
        var saveButton = (Button)studio.FindName("BtnSaveProfile");
        Point end = saveButton.TranslatePoint(new Point(saveButton.ActualWidth, saveButton.ActualHeight), (UIElement)studio.Content);
        check(end.X <= ((FrameworkElement)studio.Content).ActualWidth && end.Y <= ((FrameworkElement)studio.Content).ActualHeight &&
            ((ScrollViewer)studio.FindName("OptionsScroll")).ScrollableWidth == 0 &&
            ((Button)studio.FindName("BtnSaveProfile")).ActualWidth >= 120, "Small editor keeps controls and save accessible");
        var saved = Draft(studio).Clone(null);
        studio.Close();
        var manager = ProfileManager.Instance;
        static ProfileStudioWindow EditWithPhoto(UserProfile profile, string photoPath, string action)
        {
            var dialog = new ProfileStudioWindow(profile)
            {
                WindowStartupLocation = WindowStartupLocation.Manual, Left = -10000, Top = -10000,
                ShowActivated = false, ShowInTaskbar = false
            };
            dialog.PreviewCover(photoPath);
            dialog.Loaded += (_, _) => dialog.Dispatcher.InvokeAsync(() => Click((Button)dialog.FindName(action)));
            dialog.ShowDialog();
            return dialog;
        }
        var canceled = EditWithPhoto(saved, Path.Combine(output, "studio.png"), "BtnCancel");
        check(canceled.SavedProfile == null && (!Directory.Exists(folder) || !Directory.EnumerateFiles(folder, "cover-*.png").Any()),
            "Cancel closes the editor without saving the banner");
        var confirmed = EditWithPhoto(saved, Path.Combine(output, "studio.png"), "BtnSaveProfile");
        var reopened = manager.GetActiveProfile();
        check(reopened.Avatar.Parts == mix && reopened.Avatar.CharacterId == "mix" &&
            manager.ImportProfileJson(manager.ExportProfileJson(reopened.Id), "", false).Avatar.Parts == mix,
            "Save, reopen and JSON transfer keep the custom portrait");
        check(confirmed.SavedProfile?.CoverImage == reopened.CoverImage && PublicAvatarRenderer.BuildProfileBanner(reopened).Background is ImageBrush &&
            !manager.ExportProfileJson(reopened.Id).Contains(reopened.CoverImage), "Saved covers render locally and stay out of profile exports");
        reopened.CoverImage = "../outside.png";
        reopened.Normalize();
        check(reopened.CoverImage == "", "Profile cover paths cannot point outside local storage");
        reopened.CoverImage = $"cover-{Guid.NewGuid():N}.png";
        check(PublicAvatarRenderer.BuildProfileBanner(reopened).Background is DrawingBrush,
            "Unavailable photos fall back to the selected scene");
        reopened.CoverImage = "";
        manager.SaveProfile(reopened, activate: true);
        var main = new MainWindow();
        ((RadioButton)main.FindName("TabBtnProfiles")).IsChecked = true;
        var tab = (StackPanel)main.FindName("TabProfiles");
        tab.BeginAnimation(UIElement.OpacityProperty, null);
        tab.Opacity = 1;
        tab.Measure(new Size(306, double.PositiveInfinity));
        tab.Arrange(new Rect(0, 0, 306, Math.Ceiling(tab.DesiredSize.Height)));
        tab.UpdateLayout();
        check(((TextBlock)main.FindName("TxtPublicProfileName")).Text == saved.Name &&
            ((TextBlock)main.FindName("TxtPublicProfileBio")).Text == saved.Bio &&
            ((ContentControl)main.FindName("MainProfileBadges")).Content != null, "Saved profile card reflects name, bio and medals");
        Render(tab, new Size(306, Math.Ceiling(tab.ActualHeight)), new SolidColorBrush(Color.FromRgb(16, 17, 21)), Path.Combine(output, "profile.png"));
        main.Close();

        var account = new GoogleAccountWindow();
        check(account.FindName("PanelOAuthSetup") == null && account.FindName("TxtClientId") == null &&
            account.FindName("BtnImportOAuthJson") == null, "No Google Cloud controls in the account UI");
        Snapshot(account, Path.Combine(output, "connect.png"));
        account.Close();
        const string id = "123-test.apps.googleusercontent.com";
        var parsed = GoogleOAuthConfig.FromPublicId(id);
        check(parsed.IsConfigured && parsed.ClientSecret.Length == 0 &&
            !GoogleOAuthConfig.FromPublicId("https://example.com").IsConfigured &&
            !GoogleOAuthConfig.FromPublicId(id + "\\nextra").IsConfigured, "Publisher file accepts a public Google ID only");
        var uri = new Uri(GoogleAuthService.Instance.BuildAuthorizationUri(parsed.ClientId, "http://127.0.0.1:5000/callback/", "challenge", "state"));
        check(uri.Host == "accounts.google.com" && uri.Query.Contains("prompt=select_account") &&
            uri.Query.Contains("code_challenge_method=S256") && !uri.Query.Contains("secret"), "Request the Google account chooser with PKCE");
        GoogleOAuthConfig.SaveUserConfig(id);
        var ready = new GoogleAccountWindow();
        check(((FrameworkElement)ready.FindName("BtnGoogleSignIn")).Visibility == Visibility.Visible,
            "Configured accounts can retry sign-in");
        Snapshot(ready, Path.Combine(output, "google.png"));
        ready.Close();
        int attempts = 0;
        var picker = new GoogleAccountWindow((token, chooseAccount) =>
        {
            if (chooseAccount && token.CanBeCanceled) attempts++;
            return Task.FromCanceled<GoogleAccountSession>(new CancellationToken(true));
        }) { ConnectOnOpen = true };
        picker.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
        picker.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
        check(attempts == 1, "One account chooser opens on entry, including after a duplicate Loaded event");
        picker.Close();
        var expired = new GoogleAccountWindow((token, _) =>
        {
            if (!token.WaitHandle.WaitOne(TimeSpan.FromSeconds(2)))
                throw new TimeoutException();
            return Task.FromCanceled<GoogleAccountSession>(token);
        }, TimeSpan.Zero) { ConnectOnOpen = true };
        expired.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
        check(((TextBlock)expired.FindName("TxtStatus")).Text == LocalizationManager.Instance.Get("GoogleSignInExpired"),
            "An expired chooser tells the user to restart from the app");
        expired.Close();
        var rejected = new GoogleAccountWindow((_, _) =>
            Task.FromException<GoogleAccountSession>(new GoogleClientConfigurationException())) { ConnectOnOpen = true };
        rejected.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
        check(((TextBlock)rejected.FindName("TxtStatus")).Text == LocalizationManager.Instance.Get("GoogleClientRejected"),
            "Rejected desktop credentials are distinct from network failures");
        rejected.Close();
        int[] hours = [1, 3, 6, 10, 20, 35, 50, 100, 150, 200, 350, 500];
        for (int i = 0; i < hours.Length; i++)
        {
            long threshold = hours[i] * 3600L;
            var before = TranslationLevels.At(threshold - 1);
            var after = TranslationLevels.At(threshold);
            check(before.Level == i && before.Next?.Seconds == threshold &&
                before.Next.Stars == i % 3 + 1 && before.Progress is > .99 and < 1 &&
                after.Level == i + 1 && after.Progress == (i == hours.Length - 1 ? 1 : 0) &&
                CommunityBadge.ForActiveSeconds(threshold) == before.Next.Badge,
                $"Level {i + 1} unlocks at {hours[i]} hours without changing badge IDs");
        }
        check(TranslationLevels.At(-1) is (0, _, 0) && TranslationLevels.At(long.MaxValue) is (12, null, 1),
            "Level progress stays within the available range");
        foreach (var (seconds, count) in new[] { (0L, 0), (3599L, 0), (3600L, 1), (36000L, 4), (180000L, 7), (720000L, 10), (1800000L, 12) })
        {
            var gallery = (StackPanel)CommunityBadgeVisual.Collection(seconds, new HashSet<string>());
            if (seconds == 3599)
                check(((TextBlock)gallery.Children[1]).Text.Contains("Under 1 min to Active Translator"),
                    "Time remaining before an award never reads zero");
            check(((TextBlock)((DockPanel)gallery.Children[0]).Children[0]).Text == $"Level {count} of 12",
                $"Gallery shows level {count} at {seconds} seconds");
        }
        foreach (int width in new[] { 674, 409 })
        {
            var gallery = CommunityBadgeVisual.Collection(12 * 3600 + 34 * 60, new HashSet<string> { "Donor", "Supporter", "Top Translator" });
            var host = new Window { Width = width + 16, SizeToContent = SizeToContent.Height,
                Background = new SolidColorBrush(Color.FromRgb(18,18,23)), Content = gallery };
            Snapshot(host, Path.Combine(output, $"gallery-{width}.png"));
            check(gallery.ActualWidth <= width, $"Medals fit the {width} DIP gallery");
            host.Close();
        }
        var sheet = new StackPanel { Margin = new Thickness(12) };
        foreach (double size in new double[] { 96, 22, 16 })
        {
            var icons = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1 };
            foreach (var badge in CommunityBadge.Milestones.Select(m => m.Badge).Append(CommunityBadge.TopTranslator).Concat(CommunityBadge.SupportBadges))
                icons.Children.Add(CommunityBadgeVisual.CreateIcon(badge, size, new Thickness(4, 10, 4, 10)));
            sheet.Children.Add(icons);
        }
        var sample = new Window { Width = 904, SizeToContent = SizeToContent.Height, Background = new SolidColorBrush(Color.FromRgb(18,18,23)), Content = sheet };
        Snapshot(sample, Path.Combine(output, "medals.png"));
        sample.Close();

        string avatarRoot = ProfileManager.GetAvatarsDirectory();
        Directory.CreateDirectory(avatarRoot);
        foreach (string image in new[] { "google.png", "upload.png" })
            File.Copy(Path.Combine(output, "studio.png"), Path.Combine(avatarRoot, image));
        // Load an isolated local fixture as a new session. No browser or identity service is involved.
        var session = new GoogleAccountSession { UserId = "test-only", DisplayName = "Fixture", CachedAvatarFile = "google.png" };
        typeof(GoogleAuthService).GetMethod("SetCurrentSession", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(GoogleAuthService.Instance, [session]);
        var editor = new ProfileStudioWindow(new UserProfile { AvatarKind = "custom", AvatarValue = "upload.png" });
        check(((FrameworkElement)editor.FindName("CardAvatarBuilder")).Visibility == Visibility.Visible,
            "Photo users retain banner, frame and flair controls");
        ((RadioButton)editor.FindName("RbSourceGoogle")).IsChecked = true;
        check(Draft(editor).AvatarValue == "google.png", "Google photo is selectable");
        ((RadioButton)editor.FindName("RbSourceCustom")).IsChecked = true;
        check(Draft(editor).AvatarValue == "upload.png", "Switching back restores the uploaded photo");
        Pick((Panel)editor.FindName("PanelPrimaryOptions"), "mochi");
        check(Draft(editor).AvatarKind == "illustrated" && Draft(editor).Avatar.Parts == Portrait.Looks[2].Value,
            "A custom look replaces a photo only on selection");
        Click((Button)editor.FindName("BtnUndoLook"));
        check(Draft(editor).AvatarKind == "custom" && Draft(editor).AvatarValue == "upload.png", "Undo restores photo source");
        editor.Close();
    }

    private static void Snapshot(Window window, string path)
    {
        var view = (FrameworkElement)window.Content;
        var size = new Size(window.Width - 16, double.IsNaN(window.Height) ? 608 : window.Height - 40);
        if (window is ProfileStudioWindow)
        {
            // The detached WPF content otherwise reverts to its desired size after tab changes.
            view.Width = size.Width - view.Margin.Left - view.Margin.Right;
            view.Height = size.Height - view.Margin.Top - view.Margin.Bottom;
        }
        view.Measure(size);
        if (double.IsNaN(window.Height)) size.Height = view.DesiredSize.Height;
        view.Arrange(new Rect(size));
        view.UpdateLayout();
        if (double.IsNaN(window.Height))
        {
            // Responsive grids may change their column count during the first arrange.
            view.Measure(new Size(size.Width, double.PositiveInfinity));
            size.Height = Math.Ceiling(view.DesiredSize.Height);
            view.Arrange(new Rect(size));
            view.UpdateLayout();
        }
        Render(view, size, window.Background, path);
    }

    private static void Render(FrameworkElement view, Size size, Brush background, string path)
    {
        var image = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, PixelFormats.Pbgra32);
        var drawing = new DrawingVisual();
        using (var dc = drawing.RenderOpen())
        {
            dc.DrawRectangle(background, null, new Rect(size));
            // Use the layout bounds so transparent margins cannot stretch circular medals.
            var offset = VisualTreeHelper.GetOffset(view);
            var surface = new VisualBrush(view)
            {
                AutoLayoutContent = false,
                ViewboxUnits = BrushMappingMode.Absolute,
                Viewbox = new Rect(offset.X, offset.Y, view.ActualWidth, view.ActualHeight)
            };
            dc.DrawRectangle(surface, null, surface.Viewbox);
        }
        image.Render(drawing);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var file = File.Create(path);
        encoder.Save(file);
    }
}

using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using LiveTranslatorOverlay.Core.Auth;
using LiveTranslatorOverlay.Core.Profiles;
using LiveTranslatorOverlay.Core.Security;
using ShapePath = System.Windows.Shapes.Path;

namespace LiveTranslatorOverlay.Core;

public sealed class CommunityWindow : Window
{
    private readonly CancellationTokenSource _lifetime = new();

    public CommunityWindow(Window owner, TimeSpan localUsage, bool showSupport)
    {
        Owner = owner;
        Title = "Live Translator Community";
        Icon = UiAssets.AppIcon;
        var workArea = SystemParameters.WorkArea;
        double maxWidth = workArea.Width > 32 ? workArea.Width - 32 : 740;
        double maxHeight = workArea.Height > 32 ? workArea.Height - 32 : 760;
        MinWidth = Math.Min(480, maxWidth);
        MinHeight = Math.Min(400, maxHeight);
        Width = Math.Clamp(740, MinWidth, maxWidth);
        Height = Math.Clamp(760, MinHeight, maxHeight);
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        FontSize = 14;
        if (!SystemParameters.HighContrast)
        {
            try
            {
                Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri("pack://application:,,,/PresentationFramework.Fluent;component/Themes/Fluent.Dark.xaml")
                });
            }
            catch { }
            try
            {
                Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri("pack://application:,,,/LiveTranslatorOverlay;component/Themes/Icons.xaml")
                });
                Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri("pack://application:,,,/LiveTranslatorOverlay;component/Themes/DesignSystem.xaml")
                });
            }
            catch { }
            Resources.MergedDictionaries.Add(CommunityStyles);
            try
            {
                var activeProfile = ProfileManager.Instance.GetActiveProfile();
                UiAssets.ApplyAccentColor(Resources, activeProfile.AccentColorHex);
            }
            catch { }
        }
        Background = PodiumBrush("#121217", SystemColors.WindowBrush);
        Foreground = PodiumBrush("#F2F2F7", SystemColors.WindowTextBrush);
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var tabs = new TabControl { Background = Background };
        ApplyStyle(tabs, "CommunityTabControl");
        var rankingsTab = new TabItem { Header = "Rankings", Content = Rankings(localUsage) };
        var supportTab = new TabItem { Header = "Support", Content = Offers() };
        ApplyStyle(rankingsTab, "CommunityTabItem");
        ApplyStyle(supportTab, "CommunityTabItem");
        tabs.Items.Add(rankingsTab);
        tabs.Items.Add(supportTab);
        var achievements = new TabItem { Header = "Achievements" };
        ApplyStyle(achievements, "CommunityTabItem");
        tabs.Items.Add(achievements);
        tabs.SelectionChanged += (_, args) =>
        {
            if (args.OriginalSource != tabs || tabs.SelectedItem != achievements) return;
            achievements.Content = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = BadgeGuideCard(new CommunityClient(AppSettings.DataDirectory), localUsage)
            };
        };
        tabs.SelectedIndex = showSupport ? 1 : 0;

        var footer = FooterBar();
        DockPanel.SetDock(footer, Dock.Bottom);
        var layout = new DockPanel { LastChildFill = true };
        layout.Children.Add(footer);
        layout.Children.Add(tabs);
        Content = layout;

        SourceInitialized += (_, _) => CaptureExclusion.ExcludeFromCapture(this);
        Closed += (_, _) => { _lifetime.Cancel(); _lifetime.Dispose(); };
    }

    private Border FooterBar()
    {
        var terms = ActionButton("Terms and privacy", bottomMargin: 0);
        terms.Click += (_, _) => MainWindow.ShowPrivacyDialog(this);
        var close = ActionButton("Close", bottomMargin: 0, rightMargin: 0);
        close.MinWidth = 88;
        close.IsCancel = true;
        close.ToolTip = "Close window (Esc)";
        close.Click += (_, _) => Close();
        DockPanel.SetDock(close, Dock.Right);
        var bar = new DockPanel { LastChildFill = false };
        bar.Children.Add(terms);
        bar.Children.Add(close);
        return new Border
        {
            Background = PodiumBrush("#16161D", SystemColors.WindowBrush),
            BorderBrush = PodiumBrush("#2D2D3A", SystemColors.WindowTextBrush),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(24, 12, 24, 12),
            Child = bar
        };
    }

    private UIElement Rankings(TimeSpan usage)
    {
        var client = new CommunityClient(AppSettings.DataDirectory);
        var panel = new StackPanel { Margin = new Thickness(24, 16, 24, 16) };

        UIElement headerMark = (UIElement?)UiAssets.CreateLogoControl(32)
            ?? PodiumAvatar(
                PodiumBrush(CommunityPodium.AvatarFill, SystemColors.WindowBrush),
                PodiumBrush(CommunityPodium.AvatarInk, SystemColors.WindowTextBrush));
        if (headerMark is FrameworkElement feMark)
        {
            feMark.Margin = new Thickness(16, 0, 0, 0);
            feMark.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(feMark, Dock.Right);
        }
        var subtitle = MutedLine($"Guest handle {client.GetDeviceIdentity().GuestDisplayTag} · Optional login for global rankings", size: 13, bottom: 0);
        panel.Children.Add(new DockPanel
        {
            Margin = new Thickness(0, 0, 0, 12),
            Children =
            {
                headerMark,
                new StackPanel { Children = { Heading("Community rankings", 24, bottom: 2), subtitle } }
            }
        });

        Action? reloadRankings = null;
        panel.Children.Add(UserProfileCard(client, usage, () => reloadRankings?.Invoke()));

        panel.Children.Add(MutedLine("Board and nickname search", size: 12, bottom: 6, semiBold: true));
        var board = new ComboBox
        {
            ItemsSource = new[] { "All-time usage", "This month (UTC)", "Supporters" },
            SelectedIndex = 0,
            MinWidth = 156,
            Margin = new Thickness(0, 0, 8, 0)
        };
        ApplyStyle(board, "CommunityComboBox");
        System.Windows.Automation.AutomationProperties.SetName(board, "Ranking category");

        var search = new TextBox
        {
            MaxLength = 24,
            MinWidth = 120,
            Padding = new Thickness(10, 6, 30, 6)
        };
        ApplyStyle(search, "CommunityTextBox");
        System.Windows.Automation.AutomationProperties.SetName(search, "Search by nickname");

        var placeholder = new TextBlock
        {
            Text = "Search nickname…",
            Foreground = PodiumBrush("#8C8C9A", SystemColors.GrayTextBrush),
            FontSize = 13,
            Margin = new Thickness(12, 0, 30, 0),
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };
        var clearSearch = new Button
        {
            Content = "✕",
            Visibility = Visibility.Collapsed,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0),
            Width = 24,
            Height = 24,
            Padding = new Thickness(0),
            FontSize = 12,
            ToolTip = "Clear search"
        };
        ApplyStyle(clearSearch, "CommunityIconButton");
        System.Windows.Automation.AutomationProperties.SetName(clearSearch, "Clear search");

        var searchHost = new Grid { Margin = new Thickness(0, 0, 8, 0) };
        searchHost.Children.Add(search);
        searchHost.Children.Add(placeholder);
        searchHost.Children.Add(clearSearch);

        var refresh = ActionButton("Find", primary: true, bottomMargin: 0, rightMargin: 0);
        refresh.MinWidth = 72;

        var filters = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        filters.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        filters.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        filters.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(board, 0);
        Grid.SetColumn(searchHost, 1);
        Grid.SetColumn(refresh, 2);
        filters.Children.Add(board);
        filters.Children.Add(searchHost);
        filters.Children.Add(refresh);
        panel.Children.Add(filters);

        var profile = new Popup
        {
            AllowsTransparency = true,
            StaysOpen = false,
            Placement = PlacementMode.Bottom,
            VerticalOffset = 6
        };
        panel.Children.Add(profile);
        void OpenProfile(CommunityRank entry, Button origin)
        {
            profile.IsOpen = false;
            profile.PlacementTarget = origin;
            profile.Child = Profile(entry, () =>
            {
                profile.IsOpen = false;
                origin.Focus();
            });
            profile.IsOpen = true;
        }
        profile.Closed += (_, _) => profile.Child = null;

        var podium = new ContentControl();
        panel.Children.Add(podium);

        var loadingBar = new ProgressBar
        {
            IsIndeterminate = true,
            Height = 3,
            Margin = new Thickness(0, 0, 0, 8),
            Foreground = PodiumBrush("#0A84FF", SystemColors.HighlightBrush),
            Background = PodiumBrush("#32323E", SystemColors.ControlDarkBrush),
            BorderThickness = new Thickness(0),
            Visibility = Visibility.Collapsed
        };
        var status = Line("", bottom: 0);
        status.VerticalAlignment = VerticalAlignment.Center;
        System.Windows.Automation.AutomationProperties.SetLiveSetting(status, System.Windows.Automation.AutomationLiveSetting.Polite);
        var statusAction = ActionButton("Retry", bottomMargin: 0, rightMargin: 0);
        statusAction.Margin = new Thickness(12, 0, 0, 0);
        statusAction.Visibility = Visibility.Collapsed;
        DockPanel.SetDock(statusAction, Dock.Right);
        var statusRow = new DockPanel { LastChildFill = true };
        statusRow.Children.Add(statusAction);
        statusRow.Children.Add(status);
        var message = Surface(new StackPanel { Children = { loadingBar, statusRow } }, tinted: false);
        message.Margin = new Thickness(0, 0, 0, 12);
        panel.Children.Add(message);

        var scoreColumn = Column("Audio time", "Score", 124);
        var results = new DataGrid
        {
            AutoGenerateColumns = false,
            IsReadOnly = true,
            CanUserAddRows = false,
            CanUserDeleteRows = false,
            CanUserSortColumns = false,
            CanUserResizeColumns = false,
            CanUserReorderColumns = false,
            HeadersVisibility = DataGridHeadersVisibility.Column,
            GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
            HorizontalGridLinesBrush = PodiumBrush("#2D2D38", SystemColors.ControlLightBrush),
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Background = PodiumBrush("#202127", SystemColors.WindowBrush),
            Foreground = Foreground,
            BorderThickness = new Thickness(0),
            MaxHeight = 180,
            RowHeight = 36
        };
        ApplyStyle(results, "CommunityDataGrid");
        results.Columns.Add(Column("Rank", "Rank", 64, muted: true));
        results.Columns.Add(NicknameColumn(OpenProfile));
        results.Columns.Add(scoreColumn);
        System.Windows.Automation.AutomationProperties.SetName(results, "Ranking results");

        var tableBorder = new Border
        {
            Background = PodiumBrush("#202127", SystemColors.WindowBrush),
            BorderBrush = PodiumBrush("#383844", SystemColors.WindowTextBrush),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(1),
            Child = results
        };

        var rangeLabel = MutedLine("", size: 12.5, bottom: 0);
        rangeLabel.VerticalAlignment = VerticalAlignment.Bottom;
        DockPanel.SetDock(rangeLabel, Dock.Right);
        var standingsHeader = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        standingsHeader.Children.Add(rangeLabel);
        standingsHeader.Children.Add(Heading("Full rankings", 16, bottom: 0));
        var standings = new StackPanel
        {
            Margin = new Thickness(0, 0, 0, 8),
            Children = { standingsHeader, tableBorder }
        };
        panel.Children.Add(standings);

        var previous = ActionButton("Previous", bottomMargin: 0, rightMargin: 8);
        var next = ActionButton("Next", bottomMargin: 0, rightMargin: 0);
        var pageLabel = MutedLine("", size: 12.5, bottom: 0);
        pageLabel.VerticalAlignment = VerticalAlignment.Center;
        pageLabel.Margin = new Thickness(12, 0, 0, 0);
        var pages = new WrapPanel { Margin = new Thickness(0, 2, 0, 0), Children = { previous, next, pageLabel } };
        panel.Children.Add(pages);


        int offset = 0;
        bool busy = false;
        Action? currentStatusAction = null;
        statusAction.Click += (_, _) => currentStatusAction?.Invoke();

        void UpdateSearchChrome()
        {
            bool hasText = search.Text.Length > 0;
            placeholder.Visibility = hasText ? Visibility.Collapsed : Visibility.Visible;
            clearSearch.Visibility = hasText ? Visibility.Visible : Visibility.Collapsed;
        }
        search.TextChanged += (_, _) => UpdateSearchChrome();

        void SetMessageStyle(bool isError)
        {
            if (isError)
            {
                message.Background = PodiumBrush("#361F25", SystemColors.WindowBrush);
                message.BorderBrush = PodiumBrush("#8A4550", SystemColors.WindowTextBrush);
                status.Foreground = PodiumBrush("#FFD6DC", SystemColors.WindowTextBrush);
            }
            else
            {
                message.Background = PodiumBrush("#24242C", SystemColors.WindowBrush);
                message.BorderBrush = PodiumBrush("#383844", SystemColors.WindowTextBrush);
                status.Foreground = PodiumBrush("#D8D8E2", SystemColors.WindowTextBrush);
            }
        }

        async Task Load(int page)
        {
            if (busy || board.SelectedIndex < 0) return;
            var token = _lifetime.Token;
            busy = true;
            board.IsEnabled = search.IsEnabled = refresh.IsEnabled = clearSearch.IsEnabled = previous.IsEnabled = next.IsEnabled = false;
            var category = (CommunityBoard)board.SelectedIndex;
            string query = search.Text;
            scoreColumn.Header = category == CommunityBoard.Supporters ? "Contributed" : "Audio time";
            SetMessageStyle(isError: false);
            loadingBar.Visibility = Visibility.Visible;
            statusAction.Visibility = Visibility.Collapsed;
            currentStatusAction = null;
            status.Text = "Loading rankings…";
            message.Visibility = Visibility.Visible;
            profile.IsOpen = false;
            podium.Content = null;
            standings.Visibility = Visibility.Collapsed;
            pages.Visibility = Visibility.Collapsed;
            results.ItemsSource = null;
            try
            {
                var data = await client.ReadAsync(category, query, page, token);
                if (token.IsCancellationRequested) return;
                if (!data.Available && data.Message != CommunityClient.Unavailable)
                {
                    var localPreview = client.BuildLocalPreviewPage(category, usage, query);
                    if (localPreview.Available || !string.IsNullOrWhiteSpace(query))
                        data = localPreview;
                }
                offset = page;
                loadingBar.Visibility = Visibility.Collapsed;
                bool isError = !data.Available && data.Message == CommunityClient.Unavailable;
                SetMessageStyle(isError);
                status.Text = data.Message;
                if (isError)
                {
                    statusAction.Content = "Retry";
                    statusAction.Visibility = Visibility.Visible;
                    currentStatusAction = async () => await Load(offset);
                }
                else if (data.Available && data.Entries.Length == 0 && !string.IsNullOrWhiteSpace(query))
                {
                    statusAction.Content = "Clear search";
                    statusAction.Visibility = Visibility.Visible;
                    currentStatusAction = async () => { search.Clear(); await Load(0); };
                }
                message.Visibility = data.Message.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
                var leaders = data.PodiumEntries(query, page);
                if (leaders.Count > 0) podium.Content = Podium(leaders, category, OpenProfile);
                results.ItemsSource = data.Entries.Select(entry => new { entry.Rank, entry.Nickname, Score = entry.ScoreLabel(category), Entry = entry }).ToArray();
                standings.Visibility = data.Entries.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
                rangeLabel.Text = data.Entries.Length > 0 ? $"Showing {offset + 1}–{offset + data.Entries.Length}" : "";
                previous.IsEnabled = data.Available && offset > 0;
                next.IsEnabled = data.Available && data.Entries.Length == CommunityClient.PageSize;
                int pageNumber = (offset / CommunityClient.PageSize) + 1;
                pageLabel.Text = $"Page {pageNumber}";
                pages.Visibility = previous.IsEnabled || next.IsEnabled ? Visibility.Visible : Visibility.Collapsed;
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            finally
            {
                if (!token.IsCancellationRequested)
                {
                    loadingBar.Visibility = Visibility.Collapsed;
                    board.IsEnabled = search.IsEnabled = refresh.IsEnabled = clearSearch.IsEnabled = true;
                }
                busy = false;
            }
        }

        clearSearch.Click += async (_, _) => { search.Clear(); search.Focus(); await Load(0); };
        refresh.Click += async (_, _) => await Load(0);
        reloadRankings = () => _ = Load(0);
        search.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await Load(0); };
        previous.Click += async (_, _) => await Load(Math.Max(0, offset - CommunityClient.PageSize));
        next.Click += async (_, _) => await Load(offset + CommunityClient.PageSize);
        board.SelectionChanged += async (_, _) => await Load(0);
        Loaded += async (_, _) => await Load(0);
        var rankingsScroll = new ScrollViewer
        {
            Content = panel,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        SmoothScrollBehavior.Attach(rankingsScroll);
        return rankingsScroll;
    }

    private Border UserProfileCard(CommunityClient client, TimeSpan localUsage, Action? onProfileSaved = null)
    {
        var bannerHost = new ContentControl
        {
            Height = 112,
            HorizontalContentAlignment = HorizontalAlignment.Stretch
        };
        var avatarHost = new ContentControl
        {
            Width = 78,
            Height = 78
        };
        var avatarFrame = new Border
        {
            Width = 84,
            Height = 84,
            CornerRadius = new CornerRadius(42),
            Background = PodiumBrush("#1A1A22", SystemColors.WindowBrush),
            Padding = new Thickness(3),
            Margin = new Thickness(0, -38, 12, 0),
            VerticalAlignment = VerticalAlignment.Top,
            Child = avatarHost
        };

        var nameText = Heading("", 17, bottom: 2);
        var languageLine = MutedLine("", size: 12, bottom: 0, semiBold: true);
        var bioLine = MutedLine("", size: 13, bottom: 0);
        bioLine.Margin = new Thickness(0, 8, 0, 0);
        var tierLine = MutedLine("", size: 12.5, bottom: 0);
        var metricAudioVal = Heading(GuestAudioUsage.Format(localUsage), 15, bottom: 0);
        var metricStandingVal = Heading("Local only", 15, bottom: 0);

        var nicknameBox = new TextBox { MaxLength = 24, Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 4, 0, 8) };
        ApplyStyle(nicknameBox, "CommunityTextBox");
        var publicUsageBox = new CheckBox { Content = "List my active time on public rankings", Foreground = PodiumBrush("#D4D4DE", SystemColors.WindowTextBrush), Margin = new Thickness(0, 0, 14, 6) };
        var publicSupportBox = new CheckBox { Content = "Show my total support publicly", Foreground = PodiumBrush("#D4D4DE", SystemColors.WindowTextBrush), Margin = new Thickness(0, 0, 14, 6) };
        var showMedalsBox = new CheckBox { Content = "Show my badges publicly", Foreground = PodiumBrush("#D4D4DE", SystemColors.WindowTextBrush), IsChecked = true, Margin = new Thickness(0, 0, 0, 6) };
        var saveProfileBtn = ActionButton("Save ranking profile", primary: true, bottomMargin: 0, rightMargin: 8);
        var editAvatarBtn = ActionButton("Edit profile", primary: false, bottomMargin: 0, rightMargin: 8);
        var googleAccountBtn = ActionButton("Google Account", primary: false, bottomMargin: 0, rightMargin: 8);
        var saveStatus = MutedLine("", size: 12, bottom: 0);
        saveStatus.VerticalAlignment = VerticalAlignment.Center;

        var earnedBadgesRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
        var milestoneHint = MutedLine("", size: 11.5, bottom: 0);
        milestoneHint.Margin = new Thickness(0, 4, 0, 0);

        var rankingForm = new StackPanel
        {
            Margin = new Thickness(0, 10, 0, 0),
            Children =
            {
                MutedLine("Public ranking nickname (3–24 chars)", size: 12, bottom: 2),
                nicknameBox,
                new WrapPanel { Children = { publicUsageBox, publicSupportBox, showMedalsBox } },
                new WrapPanel { Margin = new Thickness(0, 4, 0, 0), Children = { saveProfileBtn, saveStatus } }
            }
        };
        var rankingOptions = new Expander
        {
            Header = "Ranking settings", Margin = new Thickness(0, 10, 0, 0), Content = rankingForm
        };
        ApplyStyle(rankingOptions, "CommunityExpander");
        var profileActions = new WrapPanel
        {
            Margin = new Thickness(0, 12, 0, 0),
            Children = { editAvatarBtn, googleAccountBtn }
        };

        void OpenGoogleAccountDialog()
        {
            var dlg = new GoogleAccountWindow { Owner = this, ConnectOnOpen = true };
            dlg.ShowDialog();
            NotifyAccountChanged();
            onProfileSaved?.Invoke();
        }

        void OpenAvatarBuilder()
        {
            var dlg = new ProfileStudioWindow(ProfileManager.Instance.GetActiveProfile(), isNewProfile: false)
            {
                Owner = this
            };
            if (dlg.ShowDialog() == true) nicknameBox.Clear();
            NotifyAccountChanged();
            onProfileSaved?.Invoke();
        }

        googleAccountBtn.Click += (_, _) => OpenGoogleAccountDialog();
        editAvatarBtn.Click += (_, _) => OpenAvatarBuilder();

        void BindProfileState()
        {
            var session = client.GetCachedSession();
            var googleSession = GoogleAccountSession.Load(AppSettings.DataDirectory);
            var activeProfile = ProfileManager.Instance.GetActiveProfile();
            var prof = client.GetCachedProfile();
            var hw = client.GetDeviceIdentity();

            bool hasAccount = session != null || googleSession != null;
            string defaultName = !string.IsNullOrWhiteSpace(prof?.Nickname)
                ? prof.Nickname
                : !string.IsNullOrWhiteSpace(session?.DisplayName)
                    ? session.DisplayName
                    : !string.IsNullOrWhiteSpace(googleSession?.DisplayName)
                        ? googleSession.DisplayName
                        : activeProfile?.Name ?? hw.GuestDisplayTag;

            string handle = hasAccount ? defaultName : (!string.IsNullOrWhiteSpace(activeProfile?.Name) ? activeProfile.Name : hw.GuestDisplayTag);
            bannerHost.Content = PublicAvatarRenderer.BuildProfileBanner(activeProfile, height: 112, cornerRadius: new CornerRadius(12, 12, 0, 0));
            avatarHost.Content = PublicAvatarRenderer.BuildAvatar(activeProfile, 78);

            nameText.Text = handle;
            languageLine.Text = activeProfile?.LanguageTag ?? "";
            languageLine.Visibility = languageLine.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            languageLine.Foreground = new SolidColorBrush(UiAssets.ParseHexColor(activeProfile?.AccentColorHex, Colors.LightBlue));
            bioLine.Text = activeProfile?.Bio ?? "";
            bioLine.Visibility = bioLine.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (session != null)
            {
                string googleTag = googleSession != null ? $" · Google ({googleSession.Email})" : "";
                tierLine.Text = $"{session.Email} · {session.TierDisplayName}{googleTag}";
            }
            else if (googleSession != null)
            {
                string email = string.IsNullOrWhiteSpace(googleSession.Email) ? googleSession.DisplayName : googleSession.Email;
                tierLine.Text = $"Google connected · {email}";
            }
            else
            {
                tierLine.Text = "";
            }

            tierLine.Visibility = hasAccount ? Visibility.Visible : Visibility.Collapsed;
            long activeSeconds = Math.Max((long)Math.Floor(localUsage.TotalSeconds), activeProfile?.TotalAudioSeconds ?? 0);
            metricAudioVal.Text = GuestAudioUsage.Format(TimeSpan.FromSeconds(activeSeconds));

            var myBadges = CommunityBadgeVisual.ForLocalProfile(client, activeSeconds);
            earnedBadgesRow.Children.Clear();
            if (prof?.ShowMedals != false && myBadges.Length > 0)
            {
                earnedBadgesRow.Visibility = Visibility.Visible;
                earnedBadgesRow.Children.Add(CommunityBadgeVisual.CreateBadgeShelf(myBadges, iconSize: 22, activeSeconds: activeSeconds));
            }
            else
            {
                earnedBadgesRow.Visibility = Visibility.Collapsed;
            }

            var (level, next, _) = TranslationLevels.At(activeSeconds);
            milestoneHint.Text = next == null
                ? $"Level {level} · All stars earned"
                : $"Level {level} · {TranslationLevels.Duration(next.Seconds - activeSeconds)} to {next.Name}";

            metricStandingVal.Text = prof?.PublicUsage == true
                ? "Public opt-in"
                : hasAccount ? "Signed in (local/private)" : "Local only";

            if (hasAccount)
            {
                rankingOptions.Visibility = Visibility.Visible;
                if (string.IsNullOrWhiteSpace(nicknameBox.Text))
                    nicknameBox.Text = prof?.Nickname ?? session?.DisplayName ?? googleSession?.DisplayName ?? activeProfile?.Name ?? "";
                publicUsageBox.IsChecked = prof?.PublicUsage ?? false;
                publicSupportBox.IsChecked = prof?.PublicSupport ?? false;
                showMedalsBox.IsChecked = prof?.ShowMedals ?? true;
                googleAccountBtn.Content = googleSession != null ? "Google account" : "Connect Google";
            }
            else
            {
                rankingOptions.Visibility = Visibility.Collapsed;
                googleAccountBtn.Content = "Sign in with Google";
            }
        }

        _accountRefreshCallbacks.Add(BindProfileState);
        BindProfileState();

        saveProfileBtn.Click += async (_, _) =>
        {
            saveProfileBtn.IsEnabled = false;
            try
            {
                bool pubUsage = publicUsageBox.IsChecked == true;
                bool pubSupp = publicSupportBox.IsChecked == true;
                bool showMedals = showMedalsBox.IsChecked == true;
                var res = await client.SaveProfileAsync(nicknameBox.Text, pubUsage, pubUsage, pubSupp, showMedals, _lifetime.Token);
                saveStatus.Text = res.Message;
                BindProfileState();
                if (res.Success) onProfileSaved?.Invoke();
            }
            finally
            {
                if (!_lifetime.IsCancellationRequested) saveProfileBtn.IsEnabled = true;
            }
        };

        var topRow = new Grid();
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var identityStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 6, 0, 0), Children = { nameText, languageLine, tierLine } };
        var activeMetricLabel = MutedLine("Active translation", size: 11, bottom: 2);
        activeMetricLabel.ToolTip = "Total verified active translation hours";
        var metricsWrap = new WrapPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 12, 0, 4),
            Children =
            {
                new StackPanel { Margin = new Thickness(0, 0, 24, 0), Children = { activeMetricLabel, metricAudioVal } },
                new StackPanel { Margin = new Thickness(0, 0, 24, 0), Children = { MutedLine("Standing", size: 11, bottom: 2), metricStandingVal } },
                earnedBadgesRow
            }
        };
        Grid.SetColumn(avatarFrame, 0);
        Grid.SetColumn(identityStack, 1);
        topRow.Children.Add(avatarFrame);
        topRow.Children.Add(identityStack);

        var bodyStack = new StackPanel
        {
            Margin = new Thickness(16, 0, 16, 14),
            Children = { topRow, bioLine, metricsWrap, milestoneHint, profileActions, rankingOptions }
        };
        var card = new Border
        {
            Background = PodiumBrush("#1A1A22", SystemColors.WindowBrush),
            BorderBrush = PodiumBrush("#2D2D3A", SystemColors.WindowTextBrush),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(0),
            Margin = new Thickness(0, 0, 0, 12),
            ClipToBounds = true,
            Child = new StackPanel { Children = { bannerHost, bodyStack } }
        };
        return card;
    }

    private sealed class EntryBadgeStripConverter : IValueConverter
    {
        public object? Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            if (value is not CommunityRank entry) return null;
            var badges = CommunityBadge.For(entry).Take(4).ToArray();
            if (badges.Length == 0) return null;
            var strip = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(7, 0, 0, 0)
            };
            foreach (var badge in badges)
                strip.Children.Add(CommunityBadgeVisual.CreateIcon(badge, size: 16, margin: new Thickness(0, 0, 4, 0)));
            return strip;
        }

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) => Binding.DoNothing;
    }

    private DataGridTemplateColumn NicknameColumn(Action<CommunityRank, Button> openProfile)
    {
        var text = new FrameworkElementFactory(typeof(TextBlock));
        text.SetBinding(TextBlock.TextProperty, new Binding("Nickname"));
        text.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
        text.SetValue(TextBlock.TextWrappingProperty, TextWrapping.NoWrap);
        text.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);

        var badgeHost = new FrameworkElementFactory(typeof(ContentPresenter));
        badgeHost.SetBinding(ContentPresenter.ContentProperty, new Binding("Entry") { Converter = new EntryBadgeStripConverter() });
        badgeHost.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);

        var rowPanel = new FrameworkElementFactory(typeof(StackPanel));
        rowPanel.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
        rowPanel.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        rowPanel.AppendChild(text);
        rowPanel.AppendChild(badgeHost);

        var button = new FrameworkElementFactory(typeof(Button));
        button.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
        button.SetValue(HorizontalContentAlignmentProperty, HorizontalAlignment.Left);
        button.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        button.SetValue(MarginProperty, new Thickness(6, 0, 6, 0));
        button.SetBinding(TagProperty, new Binding("Entry"));
        button.SetBinding(ToolTipProperty, new Binding("Nickname") { StringFormat = "View profile · {0}" });
        button.SetBinding(System.Windows.Automation.AutomationProperties.NameProperty, new Binding("Nickname"));
        if (!SystemParameters.HighContrast && TryFindResource("CommunityLinkButton") is Style linkStyle)
            button.SetValue(StyleProperty, linkStyle);
        else
            button.SetValue(StyleProperty, HighContrastLinkStyle());
        button.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler((sender, _) =>
        {
            if (sender is Button { Tag: CommunityRank entry } origin) openProfile(entry, origin);
        }));
        button.AppendChild(rowPanel);

        return new DataGridTemplateColumn
        {
            Header = "Nickname",
            CellTemplate = new DataTemplate { VisualTree = button },
            Width = new DataGridLength(1, DataGridLengthUnitType.Star)
        };
    }

    private static UserProfile? TryFindLocalProfile(string nickname)
    {
        if (string.IsNullOrWhiteSpace(nickname)) return null;
        try
        {
            var all = ProfileManager.Instance.GetAllProfiles();
            var match = all.FirstOrDefault(p => string.Equals(p.Name, nickname, StringComparison.OrdinalIgnoreCase));
            if (match != null) return match;
            var cachedState = UserProfileStore.Load(AppSettings.DataDirectory);
            if (cachedState != null && string.Equals(cachedState.Nickname, nickname, StringComparison.OrdinalIgnoreCase))
                return ProfileManager.Instance.GetActiveProfile();
        }
        catch { }
        return null;
    }

    private Border Podium(IReadOnlyList<CommunityRank> leaders, CommunityBoard category, Action<CommunityRank, Button> openProfile)
    {
        var row = new Grid { MaxWidth = leaders.Count * 192 };
        var stageInk = PodiumBrush(CommunityPodium.StageInk, SystemColors.WindowTextBrush);
        var mutedStageInk = PodiumBrush("#CEC2E6", SystemColors.WindowTextBrush);
        var avatarInk = PodiumBrush(CommunityPodium.AvatarInk, SystemColors.WindowTextBrush);

        for (int index = 0; index < leaders.Count; index++)
        {
            row.ColumnDefinitions.Add(new ColumnDefinition());
            var leader = leaders[index];
            var (height, fill, ink) = CommunityPodium.Step(leader.Rank);
            var stepFill = PodiumBrush(fill, SystemColors.ControlBrush);
            var stepInk = PodiumBrush(ink, SystemColors.ControlTextBrush);
            var localProf = TryFindLocalProfile(leader.Nickname);
            FrameworkElement avatar = localProf != null
                ? PublicAvatarRenderer.BuildAvatar(localProf, 48)
                : PodiumAvatar(stepInk, avatarInk, size: 42);
            avatar.Margin = new Thickness(0, 0, 0, 4);

            var name = new TextBlock
            {
                Text = leader.Nickname,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = PodiumBrush("#E9DAFF", SystemColors.HotTrackBrush),
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.NoWrap,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            var profile = new Button
            {
                Content = name,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 2),
                ToolTip = $"View profile · {leader.Nickname}"
            };
            if (!SystemParameters.HighContrast && TryFindResource("CommunityLinkButton") is Style linkStyle)
                profile.Style = linkStyle;
            else
                profile.Style = HighContrastLinkStyle();
            System.Windows.Automation.AutomationProperties.SetName(profile, leader.Nickname);
            profile.Click += (_, _) => openProfile(leader, profile);

            var podiumBadges = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 4)
            };
            foreach (var badge in CommunityBadge.For(leader).Take(3))
                podiumBadges.Children.Add(CommunityBadgeVisual.CreateIcon(badge, size: 18, margin: new Thickness(2, 0, 2, 0)));

            var step = new Border
            {
                Background = stepFill,
                BorderBrush = stepInk,
                BorderThickness = SystemParameters.HighContrast ? new Thickness(1) : new Thickness(0),
                CornerRadius = new CornerRadius(10, 10, 4, 4),
                MinHeight = height,
                Padding = new Thickness(8, 6, 8, 6),
                Child = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Children =
                    {
                        PodiumText($"#{leader.Rank}", 14, stepInk),
                        PodiumText(leader.ScoreLabel(category), 17, stepInk)
                    }
                }
            };
            var entryChildren = new UIElement[] { avatar, profile };
            var entry = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(6, 0, 6, 0)
            };
            foreach (var child in entryChildren) entry.Children.Add(child);
            if (podiumBadges.Children.Count > 0) entry.Children.Add(podiumBadges);
            entry.Children.Add(step);
            Grid.SetColumn(entry, CommunityPodium.Column(index, leaders.Count));
            row.Children.Add(entry);
        }

        var heading = Heading("Top 3", 18, bottom: 0);
        heading.Foreground = stageInk;
        heading.VerticalAlignment = VerticalAlignment.Center;
        var unit = MutedLine(category == CommunityBoard.Supporters ? "Verified contributions" : "Audio translation time", size: 12.5, bottom: 0);
        unit.Foreground = mutedStageInk;
        unit.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(unit, Dock.Right);
        var stageHeader = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        stageHeader.Children.Add(unit);
        stageHeader.Children.Add(heading);

        var stage = new Border
        {
            Background = PodiumBrush(CommunityPodium.StageFill, SystemColors.WindowBrush),
            BorderBrush = PodiumBrush(CommunityPodium.StageOutline, SystemColors.WindowTextBrush),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(16, 10, 16, 10),
            Margin = new Thickness(0, 0, 0, 8),
            Child = new StackPanel { Children = { stageHeader, row } }
        };
        if (SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast)
        {
            var shift = new TranslateTransform();
            row.RenderTransform = shift;
            var duration = TimeSpan.FromMilliseconds(220);
            shift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(8, 0, duration)
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                FillBehavior = FillBehavior.Stop
            });
            row.BeginAnimation(OpacityProperty, new DoubleAnimation(0.75, 1, duration) { FillBehavior = FillBehavior.Stop });
        }
        return stage;
    }

    private static Border Profile(CommunityRank entry, Action closeProfile)
    {
        var close = new Button
        {
            Content = "Close",
            Padding = new Thickness(12, 5, 12, 5),
            Margin = new Thickness(10, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Top,
            ToolTip = "Close profile (Esc)"
        };
        if (!SystemParameters.HighContrast) close.Style = (Style)CommunityStyles["CommunityButton"];
        System.Windows.Automation.AutomationProperties.SetName(close, "Close profile");
        close.Click += (_, _) => closeProfile();

        var localProf = TryFindLocalProfile(entry.Nickname);
        FrameworkElement avatar = localProf != null
            ? PublicAvatarRenderer.BuildAvatar(localProf, 42)
            : PodiumAvatar(
                PodiumBrush(CommunityPodium.AvatarFill, SystemColors.WindowBrush),
                PodiumBrush(CommunityPodium.AvatarInk, SystemColors.WindowTextBrush),
                size: 40);
        avatar.Margin = new Thickness(0, 0, 12, 0);

        var nameText = new TextBlock
        {
            Text = entry.Nickname,
            FontSize = 17,
            FontWeight = FontWeights.SemiBold,
            Foreground = PodiumBrush(CommunityPodium.StageInk, SystemColors.WindowTextBrush),
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = TextWrapping.NoWrap,
            ToolTip = entry.Nickname
        };
        var rankLine = new TextBlock
        {
            Text = $"Rank #{entry.Rank}",
            FontSize = 12.5,
            Foreground = PodiumBrush("#CEC2E6", SystemColors.WindowTextBrush),
            Margin = new Thickness(0, 2, 0, 0)
        };
        var nameStack = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children = { nameText, rankLine }
        };

        var header = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(avatar, 0);
        Grid.SetColumn(nameStack, 1);
        Grid.SetColumn(close, 2);
        header.Children.Add(avatar);
        header.Children.Add(nameStack);
        header.Children.Add(close);

        var divider = new Border
        {
            Height = 1,
            Background = PodiumBrush("#463A5C", SystemColors.ControlLightBrush),
            Margin = new Thickness(0, 0, 0, 10)
        };

        var contributionsLabel = new TextBlock
        {
            Text = "Verified contributions",
            FontSize = 12,
            Foreground = PodiumBrush("#CEC2E6", SystemColors.WindowTextBrush),
            Margin = new Thickness(0, 0, 0, 2)
        };
        var contributionsValue = Heading(entry.SupportLabel, 18, bottom: 12);

        var tierLabel = new TextBlock
        {
            Text = "Badges & achievements",
            FontSize = 12,
            Foreground = PodiumBrush("#A1A1AA", SystemColors.WindowTextBrush),
            Margin = new Thickness(0, 0, 0, 6)
        };
        var resolvedBadges = CommunityBadge.For(entry).ToArray();
        UIElement badgesContent;
        if (resolvedBadges.Length > 0)
            badgesContent = CommunityBadgeVisual.CreateBadgeShelf(resolvedBadges, iconSize: 22);
        else
        {
            badgesContent = new TextBlock
            {
                Text = "No public badges yet",
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = PodiumBrush("#F2F2F7", SystemColors.WindowTextBrush)
            };
        }

        var card = new Border
        {
            Width = 360,
            Background = PodiumBrush("#16161D", SystemColors.WindowBrush),
            BorderBrush = PodiumBrush("#323242", SystemColors.WindowTextBrush),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(16),
            Child = new StackPanel
            {
                Children = { header, divider, contributionsLabel, contributionsValue, tierLabel, badgesContent }
            }
        };
        if (!SystemParameters.HighContrast)
        {
            card.Resources.MergedDictionaries.Add(CommunityStyles);
            card.Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 18, ShadowDepth = 4, Opacity = 0.48 };
        }
        card.SetValue(System.Windows.Documents.TextElement.ForegroundProperty,
            PodiumBrush(CommunityPodium.StageInk, SystemColors.WindowTextBrush));
        card.PreviewKeyDown += (_, args) =>
        {
            if (args.Key != Key.Escape) return;
            closeProfile();
            args.Handled = true;
        };
        card.Loaded += (_, _) => close.Focus();
        return card;
    }

    private UIElement Offers()
    {
        var panel = new StackPanel { Margin = new Thickness(24, 16, 24, 16) };

        panel.Children.Add(Heading("Support & Account", 24, bottom: 4));

        var intro = Line(
            "Core translation is free with no sign-in required. Choose an optional account and support tier below.",
            size: 13.5, bottom: 14);
        intro.Foreground = PodiumBrush("#D4D4DE", SystemColors.WindowTextBrush);
        panel.Children.Add(intro);

        var client = new CommunityClient(AppSettings.DataDirectory);
        var (accountCard, expandEmailSignIn) = AccountSection(client);
        panel.Children.Add(SupportTierAndFormSection(client, expandEmailSignIn));
        panel.Children.Add(accountCard);
        panel.Children.Add(UpdateChannelCard(client));

        var offersScroll = new ScrollViewer
        {
            Content = panel,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        SmoothScrollBehavior.Attach(offersScroll);
        return offersScroll;
    }

    private readonly List<Action> _accountRefreshCallbacks = [];

    private void NotifyAccountChanged()
    {
        foreach (var cb in _accountRefreshCallbacks) cb();
    }

    private static string FormatLedgerStatus(string? rawStatus) => (rawStatus ?? "").Trim().ToLowerInvariant() switch
    {
        "verified" => "Verified",
        "pending" => "Pending verification",
        "cancelled" or "revoked" => "Cancelled",
        "staged-preview" or "tracked-staging" => "Preview",
        "guest-tracked" => "Recorded (Guest)",
        _ => string.IsNullOrWhiteSpace(rawStatus) ? "Recorded" : rawStatus
    };

    private (UIElement Card, Action ExpandEmailSignIn) AccountSection(CommunityClient client)
    {
        var hw = client.GetDeviceIdentity();
        var provenance = EntitlementSignature.GetRunningBinaryProvenance();
        string binShort = provenance.Sha256.Length >= 12 ? provenance.Sha256[..12] : "dev";

        var stepHeading = Heading("Account", 15.5, bottom: 4);
        var accountSummaryText = MutedLine("", size: 13, bottom: 8);
        accountSummaryText.Foreground = PodiumBrush("#E5E5F0", SystemColors.WindowTextBrush);

        var googleBtn = ActionButton("Continue with Google", primary: false, bottomMargin: 8, rightMargin: 8);
        var refreshBtn = ActionButton("Refresh status", bottomMargin: 8, rightMargin: 8);
        var signOutBtn = ActionButton("Sign out", bottomMargin: 8, rightMargin: 0);
        var historyList = new StackPanel { Margin = new Thickness(0, 2, 0, 8) };

        var otpHelp = MutedLine(
            client.HasOnlineAccountService
                ? "We will send a 6-digit verification code to your email."
                : "Preview mode: enter your email and any 6 digits (e.g. 123456) to test email sign-in.",
            size: 12, bottom: 6);
        var emailLabel = MutedLine("Email address", size: 11.5, bottom: 2);
        var emailBox = new TextBox { MaxLength = 254, Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 0, 0, 6) };
        System.Windows.Automation.AutomationProperties.SetLabeledBy(emailBox, emailLabel);
        System.Windows.Automation.AutomationProperties.SetName(emailBox, "Email address");
        ApplyStyle(emailBox, "CommunityTextBox");
        var codeLabel = MutedLine("6-digit verification code", size: 11.5, bottom: 2);
        var codeBox = new TextBox { MaxLength = 6, Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 0, 0, 8) };
        System.Windows.Automation.AutomationProperties.SetLabeledBy(codeBox, codeLabel);
        ApplyStyle(codeBox, "CommunityTextBox");
        var sendCodeBtn = ActionButton("Send code", bottomMargin: 6, rightMargin: 8);
        var verifyBtn = ActionButton("Verify & Sign in", primary: true, bottomMargin: 6, rightMargin: 0);
        var authStatus = MutedLine("", size: 12, bottom: 0);
        authStatus.Foreground = PodiumBrush("#B8F2D0", SystemColors.WindowTextBrush);

        var techDetailsExpander = new Expander
        {
            Header = "Technical device details",
            IsExpanded = false,
            Margin = new Thickness(0, 6, 0, 0),
            Content = MutedLine(
                $"Guest handle: {hw.GuestDisplayTag} · Salted HWID: {HardwareFingerprint.FormatShortHash(hw.FingerprintHash)} · Binary SHA-256: {binShort}",
                size: 11.5, bottom: 0)
        };
        System.Windows.Automation.AutomationProperties.SetAutomationId(techDetailsExpander, "SupportDeviceDetails");
        ApplyStyle(techDetailsExpander, "CommunityExpander");

        var emailOtpExpander = new Expander
        {
            Header = "Account & email sign-in",
            IsExpanded = false,
            Margin = new Thickness(0, 2, 0, 0),
            Content = new StackPanel
            {
                Margin = new Thickness(4, 8, 4, 2),
                Children =
                {
                    otpHelp,
                    emailLabel,
                    emailBox,
                    codeLabel,
                    codeBox,
                    new WrapPanel { Children = { sendCodeBtn, verifyBtn } },
                    authStatus,
                    techDetailsExpander
                }
            }
        };
        System.Windows.Automation.AutomationProperties.SetAutomationId(emailOtpExpander, "SupportAccount");
        ApplyStyle(emailOtpExpander, "CommunityExpander");

        void RefreshView()
        {
            var session = client.GetCachedSession();
            var googleSession = GoogleAccountSession.Load(AppSettings.DataDirectory);
            googleBtn.Content = googleSession != null ? "Manage Google Account" : "Continue with Google";

            historyList.Children.Clear();
            if (session == null)
            {
                string googleLine = googleSession != null
                    ? $"Google account connected: {googleSession.DisplayName} ({googleSession.Email}).\n"
                    : "";
                accountSummaryText.Text =
                    $"{googleLine}Guest donations use {hw.GuestDisplayTag}. Google connects your local profile. Sign in by email to claim a lifetime tier or edit your ranking nickname.";
                emailOtpExpander.Visibility = Visibility.Visible;
                refreshBtn.Visibility = signOutBtn.Visibility = Visibility.Collapsed;

                var guestLedger = client.GetGuestDonations();
                if (guestLedger?.History is { Length: > 0 })
                {
                    historyList.Children.Add(MutedLine(
                        $"Recorded guest donations for {guestLedger.GuestTag} ({AccountSessionStore.FormatUsd(guestLedger.TotalDonatedCents)} total):",
                        size: 12, bottom: 4, semiBold: true));
                    foreach (var entry in guestLedger.History.Reverse().Take(5))
                    {
                        historyList.Children.Add(MutedLine(
                            $"• {entry.CreatedUtc:yyyy-MM-dd} · {entry.AmountLabel} · {FormatLedgerStatus(entry.Status)}",
                            size: 12, bottom: 2));
                    }
                }
            }
            else
            {
                string modeLabel = session.IsLocalStaging ? "Preview" : "Synced";
                string googleLine = googleSession != null ? $" · Google ({googleSession.Email})" : "";
                accountSummaryText.Text =
                    $"Signed in: {session.Email} ({modeLabel}{googleLine})\nActive tier: {session.TierDisplayName} · Total recorded: {AccountSessionStore.FormatUsd(session.TotalDonatedCents)}";
                emailOtpExpander.Visibility = Visibility.Collapsed;
                refreshBtn.Visibility = signOutBtn.Visibility = Visibility.Visible;

                if (session.History is { Length: > 0 })
                {
                    historyList.Children.Add(MutedLine("Recent support history:", size: 12, bottom: 4, semiBold: true));
                    foreach (var entry in session.History.Reverse().Take(5))
                    {
                        historyList.Children.Add(MutedLine(
                            $"• {entry.CreatedUtc:yyyy-MM-dd} · {entry.OfferTitle} · {entry.AmountLabel} ({FormatLedgerStatus(entry.Status)})",
                            size: 12, bottom: 2));
                    }
                }
            }
        }

        _accountRefreshCallbacks.Add(RefreshView);
        RefreshView();

        googleBtn.Click += (_, _) =>
        {
            var dlg = new GoogleAccountWindow { Owner = this, ConnectOnOpen = true };
            dlg.ShowDialog();
            NotifyAccountChanged();
        };

        sendCodeBtn.Click += async (_, _) =>
        {
            sendCodeBtn.IsEnabled = verifyBtn.IsEnabled = false;
            try
            {
                var res = await client.SendLoginOtpAsync(emailBox.Text, _lifetime.Token);
                authStatus.Text = res.Message;
            }
            finally
            {
                if (!_lifetime.IsCancellationRequested) sendCodeBtn.IsEnabled = verifyBtn.IsEnabled = true;
            }
        };

        verifyBtn.Click += async (_, _) =>
        {
            sendCodeBtn.IsEnabled = verifyBtn.IsEnabled = false;
            try
            {
                var res = await client.VerifyLoginOtpAsync(emailBox.Text, codeBox.Text, _lifetime.Token);
                authStatus.Text = res.Message;
                if (res.Success)
                {
                    codeBox.Clear();
                    NotifyAccountChanged();
                }
            }
            finally
            {
                if (!_lifetime.IsCancellationRequested) sendCodeBtn.IsEnabled = verifyBtn.IsEnabled = true;
            }
        };

        refreshBtn.Click += async (_, _) =>
        {
            refreshBtn.IsEnabled = signOutBtn.IsEnabled = false;
            try
            {
                var res = await client.RefreshAccountStatusAsync(_lifetime.Token);
                authStatus.Text = res.Message;
                NotifyAccountChanged();
            }
            finally
            {
                if (!_lifetime.IsCancellationRequested) refreshBtn.IsEnabled = signOutBtn.IsEnabled = true;
            }
        };

        signOutBtn.Click += (_, _) =>
        {
            client.SignOut();
            authStatus.Text = "Signed out.";
            NotifyAccountChanged();
        };

        var card = Surface(new StackPanel
        {
            Children =
            {
                stepHeading,
                accountSummaryText,
                new WrapPanel { Children = { googleBtn, refreshBtn, signOutBtn } },
                historyList,
                emailOtpExpander
            }
        }, tinted: false);
        card.Margin = new Thickness(0, 0, 0, 12);
        void ExpandEmail()
        {
            emailOtpExpander.IsExpanded = true;
            emailBox.BringIntoView();
            emailBox.Focus();
        }
        return (card, ExpandEmail);
    }

    private UIElement SupportTierAndFormSection(CommunityClient client, Action expandEmailSignIn)
    {
        var radioPanel = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
        var radios = new Dictionary<string, RadioButton>(StringComparer.OrdinalIgnoreCase);
        var supporterOffer = SupportCatalog.Offers.First(o => o.Id == "supporter");
        var insiderOffer = SupportCatalog.Offers.First(o => o.Id == "insider");
        var donationOffer = SupportCatalog.Offers.First(o => o.Id == "donation");
        string selectedOfferId = "donation";

        foreach (var offer in new[] { donationOffer, supporterOffer, insiderOffer })
        {
            var radio = new RadioButton
            {
                Content = offer.Label,
                GroupName = "SupportOffers",
                Tag = offer,
                IsChecked = offer.Id == "donation",
                Foreground = PodiumBrush("#E5E5F0", SystemColors.WindowTextBrush),
                Margin = new Thickness(0, 0, 14, 6),
                VerticalAlignment = VerticalAlignment.Center
            };
            System.Windows.Automation.AutomationProperties.SetAutomationId(radio, $"SupportOffer_{offer.Id}");
            radios[offer.Id] = radio;
            radioPanel.Children.Add(radio);
        }

        void SelectOfferById(string offerId)
        {
            if (radios.TryGetValue(offerId, out var r))
                r.IsChecked = true;
        }

        var lifetimeGrid = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        lifetimeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        lifetimeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
        lifetimeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var supporterCard = LifetimeOfferCard(supporterOffer, () => SelectOfferById("supporter"));
        var insiderCard = LifetimeOfferCard(insiderOffer, () => SelectOfferById("insider"));
        Grid.SetColumn(supporterCard, 0);
        Grid.SetColumn(insiderCard, 2);
        lifetimeGrid.Children.Add(supporterCard);
        lifetimeGrid.Children.Add(insiderCard);

        var donationCard = DonationCard(donationOffer, () => SelectOfferById("donation"));

        var customAmountPanel = new StackPanel { Visibility = Visibility.Visible, Margin = new Thickness(0, 0, 0, 8) };
        var amountBox = new TextBox { Text = "5.00", MaxLength = 8, Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 4, 0, 6) };
        ApplyStyle(amountBox, "CommunityTextBox");
        var presetWrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
        foreach (var preset in new[] { 3, 5, 10, 25 })
        {
            var btn = ActionButton($"US${preset}", bottomMargin: 0, rightMargin: 6);
            btn.Click += (_, _) => amountBox.Text = preset.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            presetWrap.Children.Add(btn);
        }
        customAmountPanel.Children.Add(MutedLine("Choose a quick amount or type any USD figure:", size: 12, bottom: 2));
        customAmountPanel.Children.Add(presetWrap);
        customAmountPanel.Children.Add(amountBox);

        var noteBox = new TextBox { MaxLength = 200, Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 0, 0, 8) };
        ApplyStyle(noteBox, "CommunityTextBox");

        var submitChoiceBtn = ActionButton("Continue / Record Support", primary: true, bottomMargin: 6, rightMargin: 0);
        System.Windows.Automation.AutomationProperties.SetAutomationId(submitChoiceBtn, "SupportSubmit");
        var resultLine = MutedLine("", size: 12.5, bottom: 0);
        resultLine.Foreground = PodiumBrush("#B8F2D0", SystemColors.WindowTextBrush);

        void UpdateOfferSelectionUi()
        {
            bool isDonation = selectedOfferId == "donation";
            customAmountPanel.Visibility = isDonation ? Visibility.Visible : Visibility.Collapsed;
            bool signedIn = client.GetCachedSession() != null;
            submitChoiceBtn.Content = !isDonation && !signedIn
                ? "Sign in to continue"
                : "Continue / Record Support";
        }

        foreach (var kv in radios)
        {
            kv.Value.Checked += (_, _) =>
            {
                selectedOfferId = kv.Key;
                UpdateOfferSelectionUi();
            };
        }
        _accountRefreshCallbacks.Add(UpdateOfferSelectionUi);
        UpdateOfferSelectionUi();

        submitChoiceBtn.Click += async (_, _) =>
        {
            var chosen = SupportCatalog.Offers.FirstOrDefault(o => string.Equals(o.Id, selectedOfferId, StringComparison.OrdinalIgnoreCase));
            if (chosen == null) return;
            if (chosen.Id != "donation" && client.GetCachedSession() == null)
            {
                expandEmailSignIn();
                return;
            }
            long customCents = 0;
            if (chosen.Id == "donation")
            {
                if (!decimal.TryParse(amountBox.Text.Trim(), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out decimal dollars) || dollars <= 0)
                {
                    resultLine.Text = "Enter a positive USD amount such as 3.00, 5.00, or 20.00.";
                    return;
                }
                customCents = (long)Math.Round(dollars * 100m);
            }

            submitChoiceBtn.IsEnabled = false;
            try
            {
                var res = await client.SubmitSupportChoiceAsync(chosen.Id, customCents, noteBox.Text, _lifetime.Token);
                resultLine.Text = res.Message;
                if (res.Success) NotifyAccountChanged();
            }
            finally
            {
                if (!_lifetime.IsCancellationRequested) submitChoiceBtn.IsEnabled = true;
            }
        };

        var previewNotice = MutedLine(
            "Preview mode — online checkout is not live yet, so no real payment is charged.",
            size: 12, bottom: 0);
        previewNotice.Margin = new Thickness(0, 6, 0, 0);

        var bodyStack = new StackPanel
        {
            Children =
            {
                Heading("Support & Donations", 15.5, bottom: 4),
                MutedLine("Each tier grants a unique badge on Community Rankings. Supporter and Insider are independent lifetime tiers.", size: 12.5, bottom: 10),
                lifetimeGrid,
                donationCard,
                MutedLine("Selected support option", size: 12, bottom: 4, semiBold: true),
                radioPanel,
                customAmountPanel,
                MutedLine("Optional note or requested language (max 200 chars)", size: 12, bottom: 4),
                noteBox,
                new WrapPanel { Children = { submitChoiceBtn } },
                resultLine,
                previewNotice
            }
        };

        if (client.ManualRequestPreview)
        {
            var expander = new Expander
            {
                Header = "Developer-assisted request (staging preview)",
                Margin = new Thickness(0, 10, 0, 0),
                Content = ManualRequestForm(client)
            };
            ApplyStyle(expander, "CommunityExpander");
            bodyStack.Children.Add(expander);
        }

        var box = Surface(bodyStack, tinted: false);
        box.Margin = new Thickness(0, 0, 0, 12);
        return box;
    }

    private UIElement UpdateChannelCard(CommunityClient client)
    {
        var settings = AppSettings.Load();
        var channelOptions = new List<(string Key, string Label)>
        {
            ("stable", "Stable (Recommended — public releases)"),
            ("beta", "Beta (Early builds — Lifetime Insider US$100)")
        };

        var channelCombo = new ComboBox
        {
            ItemsSource = channelOptions.Select(o => o.Label).ToArray(),
            Margin = new Thickness(0, 0, 0, 6)
        };
        ApplyStyle(channelCombo, "CommunityComboBox");
        int initialIdx = channelOptions.FindIndex(o => string.Equals(o.Key, settings.UpdateChannel, StringComparison.OrdinalIgnoreCase));
        channelCombo.SelectedIndex = initialIdx >= 0 ? initialIdx : 0;
        var channelHint = MutedLine("", size: 12, bottom: 0);

        void RefreshChannelHint()
        {
            var session = client.GetCachedSession();
            string ch = channelOptions[Math.Max(0, channelCombo.SelectedIndex)].Key;
            channelHint.Text = ch switch
            {
                "beta" => session?.BetaAccessUnlocked == true
                    ? "Beta channel unlocked on your Insider account."
                    : "Locked until a US$100 Lifetime Insider tier is verified. Use Stable unless testing Beta.",
                _ => "Stable channel receives verified public releases."
            };
        }

        _accountRefreshCallbacks.Add(RefreshChannelHint);
        RefreshChannelHint();

        channelCombo.SelectionChanged += (_, _) =>
        {
            string selectedKey = channelOptions[Math.Max(0, channelCombo.SelectedIndex)].Key;
            var current = AppSettings.Load();
            if (selectedKey == "beta" && client.GetCachedSession()?.BetaAccessUnlocked != true)
            {
                if (!string.Equals(current.UpdateChannel, "stable", StringComparison.OrdinalIgnoreCase))
                {
                    current.UpdateChannel = "stable";
                    current.Save();
                }
            }
            else
            {
                current.UpdateChannel = selectedKey;
                current.Save();
            }
            RefreshChannelHint();
        };

        var card = Surface(new StackPanel
        {
            Children =
            {
                Heading("App Update Channel", 15, bottom: 4),
                channelCombo,
                channelHint
            }
        }, tinted: false);
        card.Margin = new Thickness(0);
        return card;
    }

    private Border LifetimeOfferCard(SupportOffer offer, Action onSelect)
    {
        var title = Heading(offer.Title, 15, bottom: 4);
        var price = Heading(offer.Price, 21, bottom: 2);
        price.Foreground = PodiumBrush(offer.Id == "insider" ? "#C084FC" : "#34D399", SystemColors.WindowTextBrush);
        var subtitle = MutedLine("Voluntary · One-time", size: 11.5, bottom: 6);
        var badgeRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        if (CommunityBadge.ForOffer(offer.Id) is { } badge)
            badgeRow.Children.Add(CommunityBadgeVisual.CreateCompactOfferBadge(badge));
        var description = Line(offer.Description, size: 12.5, bottom: 8);
        description.Foreground = PodiumBrush("#D4D4DE", SystemColors.WindowTextBrush);
        var selectBtn = ActionButton(offer.Id == "insider" ? "Select Insider" : "Select Supporter", primary: false, bottomMargin: 0, rightMargin: 0);
        selectBtn.Click += (_, _) => onSelect();

        var card = new Border
        {
            Background = PodiumBrush("#14151C", SystemColors.WindowBrush),
            BorderBrush = PodiumBrush("#2D2E3D", SystemColors.WindowTextBrush),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14),
            Margin = new Thickness(0),
            Child = new StackPanel { Children = { title, price, subtitle, badgeRow, description, selectBtn } }
        };
        return card;
    }

    private Border DonationCard(SupportOffer offer, Action onSelect)
    {
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        var selectBtn = ActionButton("Select Donation", primary: false, bottomMargin: 0, rightMargin: 0);
        selectBtn.Click += (_, _) => onSelect();
        DockPanel.SetDock(selectBtn, Dock.Right);
        header.Children.Add(selectBtn);

        var titleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        titleStack.Children.Add(Heading($"{offer.Title} · Any US$ Amount", 15, bottom: 2));
        header.Children.Add(titleStack);

        var badgeRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
        if (CommunityBadge.ForOffer(offer.Id) is { } badge)
            badgeRow.Children.Add(CommunityBadgeVisual.CreateCompactOfferBadge(badge));
        var description = Line(offer.Description, size: 12.5, bottom: 0);
        description.Foreground = PodiumBrush("#D4D4DE", SystemColors.WindowTextBrush);
        var card = new Border
        {
            Background = PodiumBrush("#14151C", SystemColors.WindowBrush),
            BorderBrush = PodiumBrush("#2D2E3D", SystemColors.WindowTextBrush),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14),
            Margin = new Thickness(0, 0, 0, 12),
            Child = new StackPanel { Children = { header, badgeRow, description } }
        };
        return card;
    }

    private static FrameworkElement BadgeGuideCard(CommunityClient client, TimeSpan localUsage)
    {
        var activeProfile = ProfileManager.Instance.GetActiveProfile();
        long activeSeconds = Math.Max((long)Math.Floor(localUsage.TotalSeconds), activeProfile?.TotalAudioSeconds ?? 0);
        var unlocked = CommunityBadgeVisual.ForLocalProfile(client, activeSeconds)
            .Select(b => b.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return CommunityBadgeVisual.Collection(activeSeconds, unlocked);
    }

    private UIElement ManualRequestForm(CommunityClient client)
    {
        var lifetimeOffers = SupportCatalog.Offers.Where(offer => offer.Cents.HasValue).ToArray();
        var offer = new ComboBox
        {
            ItemsSource = lifetimeOffers,
            DisplayMemberPath = nameof(SupportOffer.Label),
            SelectedIndex = 0,
            Margin = new Thickness(0, 0, 0, 10)
        };
        ApplyStyle(offer, "CommunityComboBox");
        var email = new TextBox { MaxLength = 254, Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 0, 0, 8) };
        ApplyStyle(email, "CommunityTextBox");
        var code = new TextBox { MaxLength = 6, Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 0, 0, 8) };
        ApplyStyle(code, "CommunityTextBox");

        System.Windows.Automation.AutomationProperties.SetName(offer, "Lifetime offer");
        System.Windows.Automation.AutomationProperties.SetName(email, "Staging account email");
        System.Windows.Automation.AutomationProperties.SetName(code, "Six-digit email code");

        var send = ActionButton("Send code", bottomMargin: 10, rightMargin: 0);
        var submit = ActionButton("Submit request", primary: true, bottomMargin: 8, rightMargin: 0);
        var status = MutedLine("", size: 13, bottom: 0);
        status.Foreground = PodiumBrush("#E5E5F0", SystemColors.WindowTextBrush);
        System.Windows.Automation.AutomationProperties.SetLiveSetting(status, System.Windows.Automation.AutomationLiveSetting.Polite);

        async Task Run(Func<CancellationToken, Task<string>> action)
        {
            var token = _lifetime.Token;
            offer.IsEnabled = email.IsEnabled = code.IsEnabled = send.IsEnabled = submit.IsEnabled = false;
            status.Text = "Working…";
            try { status.Text = await action(token); }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            finally
            {
                if (!token.IsCancellationRequested)
                    offer.IsEnabled = email.IsEnabled = code.IsEnabled = send.IsEnabled = submit.IsEnabled = true;
            }
        }
        send.Click += async (_, _) => await Run(token => client.SendPurchaseCodeAsync(email.Text.Trim(), token));
        submit.Click += async (_, _) =>
        {
            if (offer.SelectedItem is not SupportOffer selected) return;
            string digits = code.Text.Trim();
            code.Clear();
            await Run(token => client.RequestManualPurchaseAsync(email.Text.Trim(), digits, selected.Id, token));
        };

        var notice = MutedLine("Staging preview only — no payment is charged. Your email is sent to the sign-in service to verify your request.", size: 12.5, bottom: 10);
        notice.Foreground = PodiumBrush("#CEC2E6", SystemColors.WindowTextBrush);

        return new StackPanel
        {
            Margin = new Thickness(4, 10, 4, 2),
            Children =
            {
                notice,
                MutedLine("Lifetime offer", size: 12, bottom: 4, semiBold: true),
                offer,
                MutedLine("Staging account email", size: 12, bottom: 4, semiBold: true),
                email,
                new WrapPanel { Children = { send } },
                MutedLine("Six-digit email code", size: 12, bottom: 4, semiBold: true),
                code,
                new WrapPanel { Children = { submit } },
                status
            }
        };
    }

    private static DataGridTextColumn Column(string title, string path, double width, bool muted = false)
    {
        var text = new Style(typeof(TextBlock));
        text.Setters.Add(new Setter(VerticalAlignmentProperty, VerticalAlignment.Center));
        text.Setters.Add(new Setter(MarginProperty, new Thickness(12, 0, 12, 0)));
        text.Setters.Add(new Setter(FontSizeProperty, 13.5));
        if (muted)
            text.Setters.Add(new Setter(ForegroundProperty, PodiumBrush("#B4B4BE", SystemColors.WindowTextBrush)));
        return new DataGridTextColumn { Header = title, Binding = new Binding(path), Width = width, ElementStyle = text };
    }

    private static Border PodiumAvatar(Brush fill, Brush ink, double size = 44)
    {
        double scale = size / 44.0;
        var face = new Canvas
        {
            Width = 44,
            Height = 44,
            RenderTransformOrigin = new Point(0, 0),
            RenderTransform = new ScaleTransform(scale, scale)
        };
        face.Children.Add(new ShapePath
        {
            Data = Geometry.Parse(CommunityPodium.AvatarFace),
            Fill = fill,
            Stroke = ink,
            StrokeThickness = 2
        });
        face.Children.Add(new ShapePath
        {
            Data = Geometry.Parse(CommunityPodium.AvatarDetails),
            Stroke = ink,
            StrokeThickness = 2.6,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        });
        return new Border
        {
            Child = face,
            Width = size,
            Height = size,
            Background = PodiumBrush(CommunityPodium.AvatarFill, SystemColors.WindowBrush),
            CornerRadius = new CornerRadius(size / 2),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            IsHitTestVisible = false
        };
    }

    private static Brush PodiumBrush(string color, Brush highContrast) =>
        SystemParameters.HighContrast ? highContrast : (Brush)new BrushConverter().ConvertFromInvariantString(color)!;

    private static TextBlock PodiumText(string text, double size, Brush ink) => new()
    {
        Text = text,
        FontSize = size,
        Foreground = ink,
        FontWeight = FontWeights.SemiBold,
        TextAlignment = TextAlignment.Center,
        TextWrapping = TextWrapping.NoWrap,
        TextTrimming = TextTrimming.CharacterEllipsis
    };

    private static Border Surface(UIElement child, bool tinted) => new()
    {
        Child = child,
        Padding = new Thickness(16, 12, 16, 12),
        Margin = new Thickness(0, 0, 0, 8),
        CornerRadius = new CornerRadius(12),
        BorderThickness = new Thickness(1),
        Background = PodiumBrush(tinted ? "#161B26" : "#18181F", SystemColors.WindowBrush),
        BorderBrush = PodiumBrush(tinted ? "#2B3A55" : "#2D2D3A", SystemColors.WindowTextBrush)
    };

    private static TextBlock Heading(string text, double size, double bottom = 4)
    {
        var heading = Line(text, size, bottom);
        heading.FontWeight = FontWeights.SemiBold;
        return heading;
    }

    private static TextBlock MutedLine(string text, double size = 13, double bottom = 8, bool semiBold = false) => new()
    {
        Text = text,
        FontSize = size,
        FontWeight = semiBold ? FontWeights.SemiBold : FontWeights.Normal,
        Foreground = PodiumBrush("#B4B4BE", SystemColors.WindowTextBrush),
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 0, 0, bottom)
    };

    private static TextBlock Line(string text, double size = 14, double bottom = 8) => new()
    {
        Text = text,
        FontSize = size,
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 0, 0, bottom)
    };

    private Button ActionButton(string text, bool primary = false, double bottomMargin = 8, double rightMargin = 8)
    {
        var button = new Button
        {
            Content = text,
            Margin = new Thickness(0, 0, rightMargin, bottomMargin)
        };
        if (!SystemParameters.HighContrast)
            ApplyStyle(button, primary ? "CommunityPrimaryButton" : "CommunityButton");
        else
            button.Padding = new Thickness(12, 6, 12, 6);
        return button;
    }

    private void ApplyStyle(FrameworkElement element, string resourceKey)
    {
        if (SystemParameters.HighContrast) return;
        if (TryFindResource(resourceKey) is Style style) element.Style = style;
    }

    private static Style HighContrastLinkStyle()
    {
        var style = new Style(typeof(Button));
        style.Setters.Add(new Setter(BackgroundProperty, Brushes.Transparent));
        style.Setters.Add(new Setter(ForegroundProperty, SystemColors.HotTrackBrush));
        style.Setters.Add(new Setter(BorderThicknessProperty, new Thickness(0)));
        style.Setters.Add(new Setter(PaddingProperty, new Thickness(4, 2, 4, 2)));
        return style;
    }

    private static ResourceDictionary? _communityStyles;
    private static ResourceDictionary CommunityStyles => _communityStyles ??= (ResourceDictionary)XamlReader.Parse("""
        <ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                            xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
          <Style x:Key="CommunityButton" TargetType="Button">
            <Setter Property="Background" Value="#2C2C33"/>
            <Setter Property="Foreground" Value="#F2F2F7"/>
            <Setter Property="BorderBrush" Value="#42424E"/>
            <Setter Property="BorderThickness" Value="1"/>
            <Setter Property="Padding" Value="14,7"/>
            <Setter Property="FontSize" Value="13"/>
            <Setter Property="Cursor" Value="Hand"/>
            <Setter Property="FocusVisualStyle" Value="{x:Null}"/>
            <Setter Property="Template">
              <Setter.Value>
                <ControlTemplate TargetType="Button">
                  <Border x:Name="Bd" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}"
                          BorderThickness="{TemplateBinding BorderThickness}" CornerRadius="8">
                    <ContentPresenter Margin="{TemplateBinding Padding}" HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}" VerticalAlignment="Center"/>
                  </Border>
                  <ControlTemplate.Triggers>
                    <Trigger Property="IsMouseOver" Value="True">
                      <Setter TargetName="Bd" Property="Background" Value="#383842"/>
                      <Setter TargetName="Bd" Property="BorderBrush" Value="#5C5C6C"/>
                    </Trigger>
                    <Trigger Property="IsPressed" Value="True">
                      <Setter TargetName="Bd" Property="Background" Value="#23232A"/>
                    </Trigger>
                    <Trigger Property="IsKeyboardFocused" Value="True">
                      <Setter TargetName="Bd" Property="BorderBrush" Value="#8FC4FF"/>
                    </Trigger>
                    <Trigger Property="IsEnabled" Value="False">
                      <Setter Property="Opacity" Value="0.45"/>
                    </Trigger>
                  </ControlTemplate.Triggers>
                </ControlTemplate>
              </Setter.Value>
            </Setter>
          </Style>

          <Style x:Key="CommunityPrimaryButton" TargetType="Button" BasedOn="{StaticResource CommunityButton}">
            <Setter Property="Background" Value="#0A84FF"/>
            <Setter Property="Foreground" Value="White"/>
            <Setter Property="BorderBrush" Value="#2D97FF"/>
            <Setter Property="FontWeight" Value="SemiBold"/>
            <Style.Triggers>
              <Trigger Property="IsMouseOver" Value="True">
                <Setter Property="Background" Value="#2492FF"/>
                <Setter Property="BorderBrush" Value="#60B2FF"/>
              </Trigger>
              <Trigger Property="IsPressed" Value="True">
                <Setter Property="Background" Value="#006EE6"/>
              </Trigger>
              <Trigger Property="IsEnabled" Value="False">
                <Setter Property="Opacity" Value="0.45"/>
              </Trigger>
            </Style.Triggers>
          </Style>

          <Style x:Key="CommunityIconButton" TargetType="Button">
            <Setter Property="Background" Value="Transparent"/>
            <Setter Property="Foreground" Value="#B4B4BE"/>
            <Setter Property="BorderBrush" Value="Transparent"/>
            <Setter Property="BorderThickness" Value="1"/>
            <Setter Property="Cursor" Value="Hand"/>
            <Setter Property="FocusVisualStyle" Value="{x:Null}"/>
            <Setter Property="Template">
              <Setter.Value>
                <ControlTemplate TargetType="Button">
                  <Border x:Name="Bd" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}"
                          BorderThickness="{TemplateBinding BorderThickness}" CornerRadius="6">
                    <ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center"/>
                  </Border>
                  <ControlTemplate.Triggers>
                    <Trigger Property="IsMouseOver" Value="True">
                      <Setter TargetName="Bd" Property="Background" Value="#383844"/>
                      <Setter Property="Foreground" Value="#F2F2F7"/>
                    </Trigger>
                    <Trigger Property="IsKeyboardFocused" Value="True">
                      <Setter TargetName="Bd" Property="BorderBrush" Value="#8FC4FF"/>
                    </Trigger>
                  </ControlTemplate.Triggers>
                </ControlTemplate>
              </Setter.Value>
            </Setter>
          </Style>

          <Style x:Key="CommunityLinkButton" TargetType="Button">
            <Setter Property="Background" Value="Transparent"/>
            <Setter Property="Foreground" Value="#E9DAFF"/>
            <Setter Property="BorderBrush" Value="Transparent"/>
            <Setter Property="BorderThickness" Value="1"/>
            <Setter Property="Padding" Value="6,4"/>
            <Setter Property="FontSize" Value="13.5"/>
            <Setter Property="Cursor" Value="Hand"/>
            <Setter Property="FocusVisualStyle" Value="{x:Null}"/>
            <Setter Property="Template">
              <Setter.Value>
                <ControlTemplate TargetType="Button">
                  <Border x:Name="Bd" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}"
                          BorderThickness="{TemplateBinding BorderThickness}" CornerRadius="6">
                    <ContentPresenter Margin="{TemplateBinding Padding}" HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}" VerticalAlignment="Center"/>
                  </Border>
                  <ControlTemplate.Triggers>
                    <Trigger Property="IsMouseOver" Value="True">
                      <Setter TargetName="Bd" Property="Background" Value="#352B4B"/>
                      <Setter Property="Foreground" Value="#F7F0FF"/>
                    </Trigger>
                    <Trigger Property="IsPressed" Value="True">
                      <Setter TargetName="Bd" Property="Background" Value="#2A213C"/>
                    </Trigger>
                    <Trigger Property="IsKeyboardFocused" Value="True">
                      <Setter TargetName="Bd" Property="BorderBrush" Value="#8FC4FF"/>
                    </Trigger>
                  </ControlTemplate.Triggers>
                </ControlTemplate>
              </Setter.Value>
            </Setter>
          </Style>

          <Style x:Key="CommunityTextBox" TargetType="TextBox">
            <Setter Property="Background" Value="#23232A"/>
            <Setter Property="Foreground" Value="#F2F2F7"/>
            <Setter Property="CaretBrush" Value="#0A84FF"/>
            <Setter Property="BorderBrush" Value="#3A3A46"/>
            <Setter Property="BorderThickness" Value="1"/>
            <Setter Property="FontSize" Value="13.5"/>
            <Setter Property="MinHeight" Value="34"/>
            <Setter Property="VerticalContentAlignment" Value="Center"/>
            <Setter Property="Template">
              <Setter.Value>
                <ControlTemplate TargetType="TextBox">
                  <Border x:Name="Bd" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}"
                          BorderThickness="{TemplateBinding BorderThickness}" CornerRadius="8">
                    <ScrollViewer x:Name="PART_ContentHost" Margin="0"/>
                  </Border>
                  <ControlTemplate.Triggers>
                    <Trigger Property="IsMouseOver" Value="True">
                      <Setter TargetName="Bd" Property="BorderBrush" Value="#545464"/>
                    </Trigger>
                    <Trigger Property="IsKeyboardFocused" Value="True">
                      <Setter TargetName="Bd" Property="BorderBrush" Value="#0A84FF"/>
                      <Setter TargetName="Bd" Property="Background" Value="#1C1C23"/>
                    </Trigger>
                    <Trigger Property="IsEnabled" Value="False">
                      <Setter Property="Opacity" Value="0.5"/>
                    </Trigger>
                  </ControlTemplate.Triggers>
                </ControlTemplate>
              </Setter.Value>
            </Setter>
          </Style>

          <Style x:Key="CommunityComboBoxItem" TargetType="ComboBoxItem">
            <Setter Property="SnapsToDevicePixels" Value="True"/>
            <Setter Property="Foreground" Value="#E5E5EA"/>
            <Setter Property="Background" Value="Transparent"/>
            <Setter Property="Padding" Value="10,7"/>
            <Setter Property="FontSize" Value="13"/>
            <Setter Property="Cursor" Value="Hand"/>
            <Setter Property="Template">
              <Setter.Value>
                <ControlTemplate TargetType="ComboBoxItem">
                  <Border x:Name="ItemBorder" Background="{TemplateBinding Background}" CornerRadius="6" Margin="4,1" Padding="{TemplateBinding Padding}">
                    <ContentPresenter VerticalAlignment="Center"/>
                  </Border>
                  <ControlTemplate.Triggers>
                    <Trigger Property="IsHighlighted" Value="True">
                      <Setter TargetName="ItemBorder" Property="Background" Value="#0A84FF"/>
                      <Setter Property="Foreground" Value="White"/>
                    </Trigger>
                    <Trigger Property="IsSelected" Value="True">
                      <Setter TargetName="ItemBorder" Property="Background" Value="#260A84FF"/>
                      <Setter Property="FontWeight" Value="SemiBold"/>
                    </Trigger>
                  </ControlTemplate.Triggers>
                </ControlTemplate>
              </Setter.Value>
            </Setter>
          </Style>

          <ControlTemplate x:Key="CommunityComboToggle" TargetType="ToggleButton">
            <Grid>
              <Grid.ColumnDefinitions>
                <ColumnDefinition/>
                <ColumnDefinition Width="28"/>
              </Grid.ColumnDefinitions>
              <Border x:Name="Border" Grid.ColumnSpan="2" CornerRadius="8" Background="#23232A" BorderBrush="#3A3A46" BorderThickness="1"/>
              <Path x:Name="Arrow" Grid.Column="1" Fill="#B4B4BE" HorizontalAlignment="Center" VerticalAlignment="Center"
                    Data="M 0 0 L 4.5 4.5 L 9 0 L 7.8 -1.1 L 4.5 2.2 L 1.2 -1.1 Z"/>
            </Grid>
            <ControlTemplate.Triggers>
              <Trigger Property="IsMouseOver" Value="True">
                <Setter TargetName="Border" Property="Background" Value="#2B2B34"/>
                <Setter TargetName="Border" Property="BorderBrush" Value="#545464"/>
                <Setter TargetName="Arrow" Property="Fill" Value="#F2F2F7"/>
              </Trigger>
              <Trigger Property="IsChecked" Value="True">
                <Setter TargetName="Border" Property="Background" Value="#1E1E25"/>
                <Setter TargetName="Border" Property="BorderBrush" Value="#0A84FF"/>
                <Setter TargetName="Arrow" Property="Fill" Value="#0A84FF"/>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>

          <Style x:Key="CommunityComboBox" TargetType="ComboBox">
            <Setter Property="SnapsToDevicePixels" Value="True"/>
            <Setter Property="OverridesDefaultStyle" Value="True"/>
            <Setter Property="Foreground" Value="#F2F2F7"/>
            <Setter Property="FontSize" Value="13.5"/>
            <Setter Property="MinHeight" Value="34"/>
            <Setter Property="Cursor" Value="Hand"/>
            <Setter Property="FocusVisualStyle" Value="{x:Null}"/>
            <Setter Property="ItemContainerStyle" Value="{StaticResource CommunityComboBoxItem}"/>
            <Setter Property="Template">
              <Setter.Value>
                <ControlTemplate TargetType="ComboBox">
                  <Grid>
                    <ToggleButton Name="ToggleButton" Style="{x:Null}" OverridesDefaultStyle="True"
                                  Template="{StaticResource CommunityComboToggle}" Focusable="False"
                                  HorizontalAlignment="Stretch" VerticalAlignment="Stretch"
                                  IsChecked="{Binding Path=IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}"
                                  ClickMode="Press"/>
                    <ContentPresenter Name="ContentSite" IsHitTestVisible="False"
                                      Content="{TemplateBinding SelectionBoxItem}"
                                      ContentTemplate="{TemplateBinding SelectionBoxItemTemplate}"
                                      ContentTemplateSelector="{TemplateBinding ItemTemplateSelector}"
                                      Margin="11,6,30,6" VerticalAlignment="Center" HorizontalAlignment="Left"/>
                    <Popup Name="Popup" Placement="Bottom" IsOpen="{TemplateBinding IsDropDownOpen}"
                           AllowsTransparency="True" Focusable="False" PopupAnimation="Fade">
                      <Grid Name="DropDown" SnapsToDevicePixels="True" MinWidth="{TemplateBinding ActualWidth}" MaxHeight="240" Margin="0,4,0,8">
                        <Border Background="#F51C1C22" BorderThickness="1" BorderBrush="#3A3A46" CornerRadius="10" Padding="2,4">
                          <StackPanel IsItemsHost="True" KeyboardNavigation.DirectionalNavigation="Contained"/>
                        </Border>
                      </Grid>
                    </Popup>
                  </Grid>
                  <ControlTemplate.Triggers>
                    <Trigger Property="IsKeyboardFocused" Value="True">
                      <Setter Property="BorderBrush" Value="#8FC4FF"/>
                    </Trigger>
                    <Trigger Property="IsEnabled" Value="False">
                      <Setter Property="Opacity" Value="0.5"/>
                    </Trigger>
                  </ControlTemplate.Triggers>
                </ControlTemplate>
              </Setter.Value>
            </Setter>
          </Style>

          <Style x:Key="CommunityTabControl" TargetType="TabControl">
            <Setter Property="OverridesDefaultStyle" Value="True"/>
            <Setter Property="BorderThickness" Value="0"/>
            <Setter Property="Padding" Value="0"/>
            <Setter Property="Template">
              <Setter.Value>
                <ControlTemplate TargetType="TabControl">
                  <DockPanel>
                    <Border DockPanel.Dock="Top" Background="#18181E" BorderBrush="#2E2E38" BorderThickness="0,0,0,1" Padding="24,4,24,0">
                      <StackPanel Orientation="Horizontal" IsItemsHost="True"/>
                    </Border>
                    <ContentPresenter ContentSource="SelectedContent"/>
                  </DockPanel>
                </ControlTemplate>
              </Setter.Value>
            </Setter>
          </Style>

          <Style x:Key="CommunityTabItem" TargetType="TabItem">
            <Setter Property="OverridesDefaultStyle" Value="True"/>
            <Setter Property="Foreground" Value="#A8A8B3"/>
            <Setter Property="FontSize" Value="14"/>
            <Setter Property="FontWeight" Value="SemiBold"/>
            <Setter Property="Padding" Value="4,10"/>
            <Setter Property="Margin" Value="0,0,22,0"/>
            <Setter Property="Cursor" Value="Hand"/>
            <Setter Property="FocusVisualStyle" Value="{x:Null}"/>
            <Setter Property="Template">
              <Setter.Value>
                <ControlTemplate TargetType="TabItem">
                  <Border x:Name="Bd" Background="Transparent" BorderBrush="Transparent" BorderThickness="0,0,0,2" Padding="{TemplateBinding Padding}">
                    <ContentPresenter ContentSource="Header" RecognizesAccessKey="False" HorizontalAlignment="Center" VerticalAlignment="Center"/>
                  </Border>
                  <ControlTemplate.Triggers>
                    <Trigger Property="IsMouseOver" Value="True">
                      <Setter Property="Foreground" Value="#F2F2F7"/>
                    </Trigger>
                    <Trigger Property="IsKeyboardFocused" Value="True">
                      <Setter TargetName="Bd" Property="Background" Value="#18FFFFFF"/>
                    </Trigger>
                    <Trigger Property="IsSelected" Value="True">
                      <Setter Property="Foreground" Value="#FFFFFF"/>
                      <Setter TargetName="Bd" Property="BorderBrush" Value="#0A84FF"/>
                    </Trigger>
                  </ControlTemplate.Triggers>
                </ControlTemplate>
              </Setter.Value>
            </Setter>
          </Style>

          <Style x:Key="CommunityExpander" TargetType="Expander">
            <Setter Property="OverridesDefaultStyle" Value="True"/>
            <Setter Property="Foreground" Value="#F3E9FF"/>
            <Setter Property="Template">
              <Setter.Value>
                <ControlTemplate TargetType="Expander">
                  <Border Background="#231E30" BorderBrush="#4E4068" BorderThickness="1" CornerRadius="10" Padding="12,8">
                    <StackPanel>
                      <ToggleButton x:Name="HeaderSite" Style="{x:Null}" OverridesDefaultStyle="True" Cursor="Hand" FocusVisualStyle="{x:Null}"
                                    HorizontalAlignment="Stretch" HorizontalContentAlignment="Stretch"
                                    IsChecked="{Binding IsExpanded, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}">
                        <ToggleButton.Template>
                          <ControlTemplate TargetType="ToggleButton">
                            <Border x:Name="HBd" Background="Transparent" CornerRadius="6" Padding="2,4">
                              <DockPanel>
                                <Path x:Name="Arrow" DockPanel.Dock="Right" Fill="#CEC2E6" VerticalAlignment="Center" Margin="8,0,2,0"
                                      Data="M 0 0 L 4.5 4.5 L 9 0 L 7.8 -1.1 L 4.5 2.2 L 1.2 -1.1 Z"/>
                                <ContentPresenter Content="{Binding Header, RelativeSource={RelativeSource AncestorType=Expander}}"
                                                  VerticalAlignment="Center" TextElement.FontWeight="SemiBold" TextElement.FontSize="13.5"/>
                              </DockPanel>
                            </Border>
                            <ControlTemplate.Triggers>
                              <Trigger Property="IsMouseOver" Value="True">
                                <Setter TargetName="HBd" Property="Background" Value="#14FFFFFF"/>
                              </Trigger>
                              <Trigger Property="IsKeyboardFocused" Value="True">
                                <Setter TargetName="HBd" Property="Background" Value="#20FFFFFF"/>
                              </Trigger>
                              <Trigger Property="IsChecked" Value="True">
                                <Setter TargetName="Arrow" Property="Data" Value="M 0 4.5 L 4.5 0 L 9 4.5 L 7.8 5.6 L 4.5 2.3 L 1.2 5.6 Z"/>
                              </Trigger>
                            </ControlTemplate.Triggers>
                          </ControlTemplate>
                        </ToggleButton.Template>
                      </ToggleButton>
                      <ContentPresenter x:Name="ExpandSite" Visibility="Collapsed"/>
                    </StackPanel>
                  </Border>
                  <ControlTemplate.Triggers>
                    <Trigger Property="IsExpanded" Value="True">
                      <Setter TargetName="ExpandSite" Property="Visibility" Value="Visible"/>
                    </Trigger>
                  </ControlTemplate.Triggers>
                </ControlTemplate>
              </Setter.Value>
            </Setter>
          </Style>

          <Style x:Key="CommunityDataGridHeader" TargetType="DataGridColumnHeader">
            <Setter Property="OverridesDefaultStyle" Value="True"/>
            <Setter Property="Background" Value="#272731"/>
            <Setter Property="Foreground" Value="#B4B4BE"/>
            <Setter Property="FontSize" Value="12.5"/>
            <Setter Property="FontWeight" Value="SemiBold"/>
            <Setter Property="Padding" Value="12,7,12,7"/>
            <Setter Property="BorderBrush" Value="#383844"/>
            <Setter Property="BorderThickness" Value="0,0,0,1"/>
            <Setter Property="HorizontalContentAlignment" Value="Left"/>
            <Setter Property="Template">
              <Setter.Value>
                <ControlTemplate TargetType="DataGridColumnHeader">
                  <Border Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}"
                          BorderThickness="{TemplateBinding BorderThickness}" Padding="{TemplateBinding Padding}">
                    <ContentPresenter VerticalAlignment="Center" HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}"/>
                  </Border>
                </ControlTemplate>
              </Setter.Value>
            </Setter>
          </Style>

          <Style x:Key="CommunityDataGridRow" TargetType="DataGridRow">
            <Setter Property="Background" Value="Transparent"/>
            <Setter Property="BorderThickness" Value="0"/>
            <Style.Triggers>
              <Trigger Property="IsMouseOver" Value="True">
                <Setter Property="Background" Value="#292934"/>
              </Trigger>
              <Trigger Property="IsSelected" Value="True">
                <Setter Property="Background" Value="#2C253D"/>
              </Trigger>
            </Style.Triggers>
          </Style>

          <Style x:Key="CommunityDataGridCell" TargetType="DataGridCell">
            <Setter Property="IsTabStop" Value="False"/>
            <Setter Property="BorderThickness" Value="0"/>
            <Setter Property="Background" Value="Transparent"/>
            <Setter Property="Foreground" Value="#F2F2F7"/>
            <Setter Property="FocusVisualStyle" Value="{x:Null}"/>
            <Setter Property="Template">
              <Setter.Value>
                <ControlTemplate TargetType="DataGridCell">
                  <Border Background="{TemplateBinding Background}" Padding="0">
                    <ContentPresenter VerticalAlignment="Center"/>
                  </Border>
                </ControlTemplate>
              </Setter.Value>
            </Setter>
          </Style>

          <Style x:Key="CommunityDataGrid" TargetType="DataGrid">
            <Setter Property="KeyboardNavigation.TabNavigation" Value="Continue"/>
            <Setter Property="ColumnHeaderStyle" Value="{StaticResource CommunityDataGridHeader}"/>
            <Setter Property="RowStyle" Value="{StaticResource CommunityDataGridRow}"/>
            <Setter Property="CellStyle" Value="{StaticResource CommunityDataGridCell}"/>
          </Style>
        </ResourceDictionary>
        """);
}

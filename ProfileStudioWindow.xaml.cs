using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using LiveTranslatorOverlay.Core;
using LiveTranslatorOverlay.Core.Auth;
using LiveTranslatorOverlay.Core.Localization;
using LiveTranslatorOverlay.Core.Profiles;
using Microsoft.Win32;

namespace LiveTranslatorOverlay
{
    public partial class ProfileStudioWindow : Window
    {
        private readonly UserProfile _working;
        private readonly bool _isNewProfile;
        private bool _isInitializing = true;
        private string _activePartTab = "character";

        public UserProfile? SavedProfile { get; private set; }

        public ProfileStudioWindow()
            : this(ProfileManager.Instance.GetActiveProfile(), isNewProfile: false)
        {
        }

        public ProfileStudioWindow(
            UserProfile sourceProfile,
            bool isNewProfile = false,
            Action<UserProfile>? unusedPreviewCallback = null,
            Action? unusedCancelCallback = null)
        {
            _ = unusedPreviewCallback;
            _ = unusedCancelCallback;
            InitializeComponent();
            Icon = UiAssets.AppIcon;

            _working = sourceProfile.Clone(sourceProfile.Id, sourceProfile.Name);
            _working.Normalize();
            if (_working.CoverImage.Length > 0 && !File.Exists(Path.Combine(ProfileManager.GetAvatarsDirectory(), _working.CoverImage)))
                _working.CoverImage = "";
            _isNewProfile = isNewProfile;
            InitializeQuickLooks();

            SourceInitialized += (_, _) => CaptureExclusion.ExcludeFromCapture(this);
            PreviewKeyDown += (_, e) =>
            {
                if (e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control &&
                    Keyboard.FocusedElement is not TextBox && BtnUndoLook.IsEnabled)
                {
                    UndoLook_Click(this, new RoutedEventArgs());
                    e.Handled = true;
                }
                else if (e.Key == Key.Escape)
                {
                    Close();
                    e.Handled = true;
                }
            };

            EventHandler onLangChanged = (_, _) => Dispatcher.Invoke(ApplyLocalization);
            LocalizationManager.Instance.LanguageChanged += onLangChanged;
            Closed += (_, _) => LocalizationManager.Instance.LanguageChanged -= onLangChanged;

            PopulateFromWorking();
            ApplyLocalization();
            if (_isNewProfile) PartTabInfo.IsChecked = true;
        }

        private void PopulateFromWorking(bool loadPreferences = true)
        {
            _isInitializing = true;
            try
            {
                TxtProfileName.Text = _working.Name;
                TxtProfileBio.Text = _working.Bio;
                TxtProfileLangTag.Text = _working.LanguageTag;

                var rankingPrefs = UserProfileStore.Load(AppSettings.DataDirectory);
                if (loadPreferences && rankingPrefs != null)
                {
                    if (_working.Name == "Translator" && !string.IsNullOrWhiteSpace(rankingPrefs.Nickname))
                        TxtProfileName.Text = rankingPrefs.Nickname;
                    ChkPublicUsage.IsChecked = rankingPrefs.PublicUsage;
                    ChkPublicSupport.IsChecked = rankingPrefs.PublicSupport;
                    ChkShowBadges.IsChecked = rankingPrefs.ShowMedals;
                }
                else if (loadPreferences)
                {
                    ChkPublicUsage.IsChecked = false;
                    ChkPublicSupport.IsChecked = false;
                    ChkShowBadges.IsChecked = true;
                }

                var google = GoogleAuthService.Instance.CurrentSession ?? GoogleAccountSession.Load(AppSettings.DataDirectory);
                bool hasGooglePhoto = google != null && !string.IsNullOrWhiteSpace(google.CachedAvatarFile) &&
                                      File.Exists(Path.Combine(ProfileManager.GetAvatarsDirectory(), google.CachedAvatarFile));
                RbSourceGoogle.Visibility = hasGooglePhoto ? Visibility.Visible : Visibility.Collapsed;

                bool hasCustomPhoto = _working.AvatarKind == "custom" && !string.IsNullOrWhiteSpace(_working.AvatarValue) &&
                                      ProfileManager.ResolveAvatarFilePath(_working) != null;
                RbSourceCustom.Visibility = hasCustomPhoto ? Visibility.Visible : Visibility.Collapsed;
                if (hasCustomPhoto) _customPhoto = _working.AvatarValue;
                if ((_working.AvatarKind == "google" && !hasGooglePhoto) || (_working.AvatarKind == "custom" && !hasCustomPhoto))
                    _working.AvatarKind = "illustrated";
                RefreshStudioAccount();

                if (_working.AvatarKind == "google" && hasGooglePhoto)
                    RbSourceGoogle.IsChecked = true;
                else if (_working.AvatarKind == "custom" && hasCustomPhoto)
                    RbSourceCustom.IsChecked = true;
                else
                    RbSourceBuilder.IsChecked = true;

                if (!loadPreferences) RenderActivePartControls();
                RefreshPreview();
                RefreshActivity();
            }
            finally
            {
                _isInitializing = false;
            }
        }

        private void ApplyLocalization()
        {
            var loc = LocalizationManager.Instance;
            Title = loc.Get(_isNewProfile ? "PublicProfileNewTitle" : "PublicProfileTitle");
            TxtStudioTitle.Text = Title;
            LblProfileName.Text = loc.Get("PublicProfileDisplayName");
            LblProfileLangTag.Text = loc.Get("PublicProfileLangTag");
            LblProfileBio.Text = loc.Get("PublicProfileBio");
            TxtBtnRandomize.Text = loc.Get("PublicProfileRandomize");
            TxtBtnSaveProfile.Text = loc.Get("PublicProfileSave");
            BtnImportJson.Header = loc.Get("ProfileImport");
            BtnExportJson.Header = loc.Get("ProfileExport");
            TxtBtnReset.Text = loc.Get("ProfileReset");
            BtnCancel.Content = loc.Get("BtnCancel");
            LblQuickLooks.Text = loc.Get("ProfileQuickStyles");
            BtnUndoLook.Content = loc.Get("ProfileUndo");
            LblStudioGoogle.Text = loc.Get("GoogleContinueBtn");
            PartTabInfo.Content = loc.Get("StudioInfo");
            PartTabCharacter.Content = loc.Get("StudioAvatar");
            PartTabBanner.Content = loc.Get("StudioCover");
            PartTabFrame.Content = loc.Get("StudioFrame");
            PartTabFlair.Content = loc.Get("StudioFlair");
            EditDetails.Content = loc.Get("StudioEditInfo");
            PhotoHeading.Text = loc.Get("StudioPhoto");
            BtnUploadAvatar.Content = loc.Get("StudioUpload");
            BtnUploadCover.Content = loc.Get("StudioUploadCover");
            BtnRemoveCover.Content = loc.Get("StudioRemoveCover");
            CoverHint.Text = loc.Get("StudioCoverHint");
            LblVisibility.Text = loc.Get("StudioVisibility");
            UsageLabel.Text = loc.Get("StudioUsage");
            SupportLabel.Text = loc.Get("StudioSupport");
            BadgeLabel.Text = loc.Get("StudioMedals");
            LblLivePreview.Text = loc.Get("StudioActive");
            LblLevel.Text = loc.Get("StudioLevel");
            RbSourceBuilder.Content = loc.Get("StudioArt");
            RbSourceCustom.Content = loc.Get("StudioFile");
            if (!_saveAsAccountCopy) TxtStatusHint.Text = loc.Get("StudioHint");
            RefreshStudioAccount();
            RenderActivePartControls();
        }

        private void MoreActions_Click(object sender, RoutedEventArgs e)
        {
            MoreActions.ContextMenu.PlacementTarget = MoreActions;
            MoreActions.ContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            MoreActions.ContextMenu.IsOpen = true;
        }

        private void EditDetails_Click(object sender, RoutedEventArgs e)
        {
            PartTabInfo.IsChecked = true;
            TxtProfileName.Focus();
        }

        private void EditCover_Click(object sender, RoutedEventArgs e) => PartTabBanner.IsChecked = true;
        private void EditPortrait_Click(object sender, RoutedEventArgs e) => PartTabCharacter.IsChecked = true;

        private void PartTab_Checked(object sender, RoutedEventArgs e)
        {
            if (_isInitializing) return;
            _activePartTab = sender == PartTabInfo ? "info" : sender == PartTabBanner ? "banner" :
                sender == PartTabFrame ? "frame" : sender == PartTabFlair ? "flair" : "character";
            OptionsScroll.ScrollToTop();
            RenderActivePartControls();
        }

        private bool HasCover => _pendingCover != null || _working.CoverImage.Length > 0;

        private void RenderActivePartControls()
        {
            var loc = LocalizationManager.Instance;
            bool info = _activePartTab == "info";
            bool avatar = _activePartTab == "character";
            bool banner = _activePartTab == "banner";
            InfoPanel.Visibility = info ? Visibility.Visible : Visibility.Collapsed;
            CardAvatarBuilder.Visibility = info ? Visibility.Collapsed : Visibility.Visible;
            PanelPrimaryOptions.Children.Clear();
            PanelPrimaryColors.Children.Clear();
            ShowPortraitEditor(avatar);
            if (info) return;
            PhotoPanel.Visibility = BtnRandomizeAvatar.Visibility = avatar ? Visibility.Visible : Visibility.Collapsed;
            BtnRandomizeAvatar.IsEnabled = _working.AvatarKind == "illustrated";
            CoverPanel.Visibility = banner ? Visibility.Visible : Visibility.Collapsed;
            BtnRemoveCover.Visibility = HasCover ? Visibility.Visible : Visibility.Collapsed;
            SectionPrimaryColors.Visibility = (banner && !HasCover) || _activePartTab == "frame"
                ? Visibility.Visible : Visibility.Collapsed;
            if (avatar)
            {
                RenderPortraitOptions();
                return;
            }
            LblPrimaryColor.Text = loc.Get(banner ? "StudioTint" : "StudioAccent");
            var parts = _working.Avatar;
            var (heading, options, selected) = _activePartTab switch
            {
                "banner" => ("StudioScenes", AvatarCatalog.Banners, HasCover ? "" : parts.BannerStyle),
                "frame" => ("StudioFrames", AvatarCatalog.Frames, parts.FrameStyle),
                _ => ("StudioFlairs", AvatarCatalog.Flairs, parts.FlairStyle)
            };
            LblPrimaryOptions.Text = loc.Get(heading);
            // A large user photo should only be decoded once for a tray of eight frame previews.
            var photo = !avatar && !banner && _working.AvatarKind is "custom" or "google"
                ? UiAssets.LoadProfileAvatar(_working) : null;
            foreach (var option in options)
            {
                var sample = _working.Clone(_working.Id);
                sample.CoverImage = "";
                switch (_activePartTab)
                {
                    case "banner": sample.Avatar.BannerStyle = option.Id; break;
                    case "frame": sample.Avatar.FrameStyle = option.Id; break;
                    case "flair": sample.Avatar.FlairStyle = option.Id; break;
                }
                var preview = banner
                    ? PublicAvatarRenderer.BuildProfileBanner(sample, 51, new CornerRadius(8))
                    : PublicAvatarRenderer.BuildAvatar(sample, 80, photo);
                var tile = OptionTile(preview, option.Label, option.Id == selected);
                tile.Tag = option.Id;
                tile.Click += (_, _) =>
                {
                    switch (_activePartTab)
                    {
                        case "banner":
                            _working.Avatar.BannerStyle = option.Id;
                            ClearCover();
                            break;
                        case "frame": _working.Avatar.FrameStyle = option.Id; break;
                        case "flair": _working.Avatar.FlairStyle = option.Id; break;
                    }
                    RefreshPreview();
                    RenderActivePartControls();
                    PanelPrimaryOptions.Children.OfType<Button>().First(b => Equals(b.Tag, option.Id)).Focus();
                };
                PanelPrimaryOptions.Children.Add(tile);
            }

            if (SectionPrimaryColors.Visibility == Visibility.Visible)
                RenderColorSwatches(banner ? AvatarCatalog.BannerSwatches : AvatarCatalog.AccentSwatches,
                    banner ? parts.BannerColorHex : parts.AccentColorHex, hex =>
                    {
                        if (banner) _working.Avatar.BannerColorHex = hex;
                        else _working.AccentColorHex = _working.Avatar.AccentColorHex = hex;
                        RenderActivePartControls();
                        RefreshPreview();
                    });
        }

        private Button OptionTile(FrameworkElement preview, string label, bool selected)
        {
            var content = new StackPanel();
            content.Children.Add(_activePartTab == "banner" ? preview :
                new Viewbox { Child = preview, StretchDirection = StretchDirection.DownOnly, MaxHeight = preview.Height });
            content.Children.Add(new TextBlock
            {
                Text = label, FontSize = 12.5, TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 5, 0, 0)
            });
            var option = new Grid();
            option.Children.Add(content);
            if (selected)
            {
                option.Children.Add(new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(126, 194, 255)),
                    CornerRadius = new CornerRadius(8), Width = 16, Height = 16,
                    HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
                    Child = new System.Windows.Shapes.Path
                    {
                        Data = Geometry.Parse("M0 4L3 7 9 0"), StrokeThickness = 1.8,
                        Stroke = new SolidColorBrush(Color.FromRgb(16, 26, 39)),
                        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                    }
                });
            }
            var tile = new Button
            {
                Style = (Style)FindResource("StudioButton"), Padding = new Thickness(6, 7, 6, 10),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Margin = new Thickness(5), Content = option,
                Foreground = selected ? Brushes.White : new SolidColorBrush(Color.FromRgb(197, 201, 214)),
                Background = new SolidColorBrush(selected ? Color.FromRgb(32, 51, 73) : Color.FromRgb(27, 29, 35)),
                BorderBrush = new SolidColorBrush(selected ? Color.FromRgb(126, 194, 255) : Color.FromRgb(45, 48, 57)),
                BorderThickness = new Thickness(selected ? 2 : 1)
            };
            System.Windows.Automation.AutomationProperties.SetName(tile, label);
            if (selected) System.Windows.Automation.AutomationProperties.SetItemStatus(tile, "Selected");
            return tile;
        }

        private void RenderColorSwatches(IReadOnlyList<string> colors, string current, Action<string> select)
        {
            foreach (string hex in colors.Append(current).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                bool active = hex == current;
                Color color = UiAssets.ParseHexColor(hex, Colors.DodgerBlue);
                var inner = new Border
                {
                    Width = 28, Height = 28, CornerRadius = new CornerRadius(14),
                    Background = new SolidColorBrush(color), BorderBrush = new SolidColorBrush(Color.FromArgb(70,255,255,255)),
                    BorderThickness = new Thickness(1)
                };
                if (active)
                    inner.Child = new System.Windows.Shapes.Path
                    {
                        Data = Geometry.Parse("M1 7L5 11 14 2"), StrokeThickness = 2,
                        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                        Stroke = color.G * 2 + color.R > 480 ? Brushes.Black : Brushes.White
                    };
                var button = new Button
                {
                    Style = (Style)FindResource("StudioButton"), Content = inner, ToolTip = hex, Tag = hex,
                    Background = Brushes.Transparent, BorderBrush = active ? Brushes.White : Brushes.Transparent,
                    Padding = new Thickness(3), Margin = new Thickness(0, 0, 6, 6)
                };
                System.Windows.Automation.AutomationProperties.SetName(button, hex);
                button.Click += (_, _) =>
                {
                    select(hex);
                    PanelPrimaryColors.Children.OfType<Button>().First(b => Equals(b.Tag, hex)).Focus();
                };
                PanelPrimaryColors.Children.Add(button);
            }
        }

        private void RefreshPreview()
        {
            _working.Normalize();
            TrackAppearance();
            BannerPreviewHost.Content = PublicAvatarRenderer.BuildProfileBanner(_working, 132, draft: _pendingCover);
            AvatarPreviewHost.Content = PublicAvatarRenderer.BuildAvatar(_working, AvatarPreviewHost.Width);
            PreviewLangText.Foreground = new SolidColorBrush(UiAssets.ParseHexColor(_working.AccentColorHex, Colors.LightBlue));
            RefreshIdentity();
        }

        private void RefreshIdentity()
        {
            PreviewNameText.Text = string.IsNullOrWhiteSpace(TxtProfileName.Text) ? "Translator" : TxtProfileName.Text.Trim();
            PreviewLangText.Text = TxtProfileLangTag.Text.Trim();
            PreviewLangText.Visibility = PreviewLangText.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            PreviewBioText.Text = TxtProfileBio.Text.Trim();
            PreviewBioText.Visibility = PreviewBioText.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            BioCounter.Text = $"{TxtProfileBio.Text.Length} / {TxtProfileBio.MaxLength}";
        }

        private void RefreshActivity()
        {
            var client = new CommunityClient(AppSettings.DataDirectory);
            var usage = new GuestAudioUsage(AppSettings.DataDirectory).Checkpoint();
            long activeSeconds = Math.Max((long)Math.Floor(usage.TotalSeconds), _working.TotalAudioSeconds);
            PreviewHoursText.Text = GuestAudioUsage.Format(TimeSpan.FromSeconds(activeSeconds));

            PreviewLevel.Text = $"{TranslationLevels.At(activeSeconds).Level} / {TranslationLevels.Goals.Count}";
            bool showBadges = ChkShowBadges.IsChecked == true;
            if (showBadges)
            {
                var badges = CommunityBadgeVisual.ForLocalProfile(client, activeSeconds);
                PreviewBadgeShelfHost.Content = CommunityBadgeVisual.CreateBadgeShelf(badges, iconSize: 22, activeSeconds: activeSeconds);
                PreviewBadgeShelfHost.Visibility = badges.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            else
            {
                PreviewBadgeShelfHost.Content = null;
                PreviewBadgeShelfHost.Visibility = Visibility.Collapsed;
            }
        }

        private void IdentityField_Changed(object sender, TextChangedEventArgs e)
        {
            if (_isInitializing) return;
            _working.Name = TxtProfileName.Text;
            _working.Bio = TxtProfileBio.Text;
            _working.LanguageTag = TxtProfileLangTag.Text;
            RefreshIdentity();
        }

        private void VisibilityToggle_Changed(object sender, RoutedEventArgs e)
        {
            if (_isInitializing) return;
            RefreshActivity();
        }

        private void AvatarSource_Checked(object sender, RoutedEventArgs e)
        {
            if (_isInitializing) return;
            if (sender == RbSourceBuilder)
            {
                _working.AvatarKind = "illustrated";
            }
            else if (sender == RbSourceGoogle)
            {
                var google = GoogleAuthService.Instance.CurrentSession ?? GoogleAccountSession.Load(AppSettings.DataDirectory);
                if (google != null && !string.IsNullOrWhiteSpace(google.CachedAvatarFile))
                {
                    _working.AvatarKind = "google";
                    _working.AvatarValue = google.CachedAvatarFile;
                }
            }
            else if (sender == RbSourceCustom && _customPhoto != null)
            {
                _working.AvatarKind = "custom";
                _working.AvatarValue = _customPhoto;
            }
            else if (sender == RbSourceCustom && !string.IsNullOrWhiteSpace(_working.AvatarValue))
            {
                _working.AvatarKind = "custom";
            }
            RenderActivePartControls();
            RefreshPreview();
        }

        private void BtnRandomizeAvatar_Click(object sender, RoutedEventArgs e)
        {
            if (_portraitTab == "Classic")
            {
                var choices = AvatarCatalog.Characters.Where(c => c.Id != _working.Avatar.CharacterId).ToArray();
                ApplyPortrait(_working.Avatar.Parts, choices[Random.Shared.Next(choices.Length)].Id);
                return;
            }
            Portrait next;
            do next = Portrait.Shuffle(Random.Shared); while (next == _working.Avatar.Parts);
            ApplyPortrait(next);
        }

        private void BtnUploadAvatar_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                Title = "Select Avatar Image",
                Filter = "Image Files (*.png;*.jpg;*.jpeg;*.webp)|*.png;*.jpg;*.jpeg;*.webp"
            };
            if (dlg.ShowDialog() != true) return;
            try
            {
                string fileName = ProfileManager.ImportCustomAvatar(dlg.FileName);
                _customPhoto = fileName;
                RbSourceBuilder.Visibility = Visibility.Visible;
                _working.AvatarKind = "custom";
                _working.AvatarValue = fileName;
                RbSourceCustom.Visibility = Visibility.Visible;
                RbSourceCustom.IsChecked = true;
                RenderActivePartControls();
                RefreshPreview();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void BtnResetTemplate_Click(object sender, RoutedEventArgs e)
        {
            _working.AvatarKind = "illustrated";
            ClearCover();
            _working.Avatar = new AvatarComposition();
            _working.AccentColorHex = _working.Avatar.AccentColorHex;
            RbSourceBuilder.IsChecked = true;
            RenderActivePartControls();
            RefreshPreview();
        }

        private void BtnExportJson_Click(object sender, RoutedEventArgs e)
        {
            SyncFieldsToWorking();
            var dlg = new SaveFileDialog
            {
                Title = "Export Public Profile JSON",
                Filter = "JSON Files (*.json)|*.json",
                FileName = $"{SanitizeFileName(_working.Name)}.profile.json"
            };
            if (dlg.ShowDialog() != true) return;
            var exportCopy = _working.Clone(_working.Id, _working.Name);
            exportCopy.OwnerAccountId = "";
            exportCopy.CoverImage = "";
            File.WriteAllText(dlg.FileName, JsonSerializer.Serialize(exportCopy, new JsonSerializerOptions { WriteIndented = true }));
            TxtStatusHint.Text = $"Exported to {Path.GetFileName(dlg.FileName)}.";
        }

        private void BtnImportJson_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                Title = "Import Public Profile JSON",
                Filter = "JSON Files (*.json)|*.json"
            };
            if (dlg.ShowDialog() != true) return;
            try
            {
                string raw = File.ReadAllText(dlg.FileName);
                var parsed = JsonSerializer.Deserialize<UserProfile>(raw);
                if (parsed == null) throw new InvalidDataException("Invalid profile JSON.");
                _working.Name = parsed.Name;
                _working.Bio = parsed.Bio;
                _working.LanguageTag = parsed.LanguageTag;
                _working.AvatarKind = parsed.AvatarKind;
                _working.AvatarValue = parsed.AvatarValue;
                _working.Avatar = (parsed.Avatar ?? new AvatarComposition()).Clone();
                _working.AccentColorHex = parsed.AccentColorHex;
                _working.Normalize();
                ClearCover();
                PopulateFromWorking(loadPreferences: false);
                TxtStatusHint.Text = $"Imported look \"{parsed.Name}\".";
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private async void BtnSaveProfile_Click(object sender, RoutedEventArgs e)
        {
            string name = (TxtProfileName.Text ?? "").Trim();
            if (name.Length is < 3 or > 24)
            {
                PartTabInfo.IsChecked = true;
                TxtStatusHint.Text = LocalizationManager.Instance.Get("StudioNameError");
                TxtProfileName.Focus();
                return;
            }

            SyncFieldsToWorking();
            _working.Normalize();

            if (_pendingCover != null)
            {
                try { _working.CoverImage = ProfileCoverArt.SavePhoto(_pendingCover); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException or NotSupportedException)
                {
                    TxtStatusHint.Text = LocalizationManager.Instance.Get("StudioSaveError");
                    return;
                }
                _pendingCover = null;
            }
            var pm = ProfileManager.Instance;
            SavedProfile = _isNewProfile || _saveAsAccountCopy
                ? pm.SaveProfile(_working.Clone(null, _working.Name), activate: true)
                : pm.SaveProfile(_working, activate: true);

            var client = new CommunityClient(AppSettings.DataDirectory);
            bool pubUsage = ChkPublicUsage.IsChecked == true;
            bool pubSupp = ChkPublicSupport.IsChecked == true;
            bool showBadges = ChkShowBadges.IsChecked == true;

            if (client.GetCachedSession() != null || GoogleAccountSession.Load(AppSettings.DataDirectory) != null)
            {
                IsEnabled = false;
                var result = await client.SaveProfileAsync(SavedProfile.Name, pubUsage, pubUsage, pubSupp, showBadges, System.Threading.CancellationToken.None);
                if (!IsVisible) return;
                IsEnabled = true;
                if (!result.Success)
                    MessageBox.Show(this, LocalizationManager.Instance.Get("StudioSyncError"), Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            else
            {
                UserProfileStore.Save(AppSettings.DataDirectory,
                    new UserProfileState(SavedProfile.Name, pubUsage, pubUsage, pubSupp, showBadges, DateTimeOffset.UtcNow));
            }

            DialogResult = true;
            Close();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void SyncFieldsToWorking()
        {
            _working.Name = string.IsNullOrWhiteSpace(TxtProfileName.Text) ? "Translator" : TxtProfileName.Text.Trim();
            _working.Bio = (TxtProfileBio.Text ?? "").Trim();
            _working.LanguageTag = (TxtProfileLangTag.Text ?? "").Trim();
        }

        private static string SanitizeFileName(string value)
        {
            char[] invalid = Path.GetInvalidFileNameChars();
            string clean = new string(value.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim();
            return string.IsNullOrWhiteSpace(clean) ? "profile" : clean;
        }
    }
}

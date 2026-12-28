using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LiveTranslatorOverlay.Core;
using LiveTranslatorOverlay.Core.Auth;
using LiveTranslatorOverlay.Core.Localization;
using LiveTranslatorOverlay.Core.Profiles;

namespace LiveTranslatorOverlay;

public partial class ProfileStudioWindow
{
    private sealed record Look(string Kind, string File, AvatarComposition Parts, string Cover, BitmapSource? Draft);
    private BitmapSource? _pendingCover;
    private readonly List<Look> _lookHistory = new();
    private string? _customPhoto;
    private bool _saveAsAccountCopy;

    private void InitializeQuickLooks()
    {
        Height = Math.Min(Height, SystemParameters.WorkArea.Height - 32);
        Width = Math.Min(Width, SystemParameters.WorkArea.Width - 32);
        foreach (var (label, scene, tint, frame, accent, flair) in new[]
        {
            ("Tide", "ocean", "#164E63", "ring", "#67E8F9", "wave"),
            ("Bloom", "sakura", "#592738", "laurel", "#FDA4AF", "sparkles"),
            ("Orbit", "nebula", "#312E60", "double", "#C4B5FD", "moon"),
            ("Grove", "emerald", "#064E3B", "crest", "#6EE7B7", "star")
        })
        {
            var preset = new AvatarComposition { BannerStyle = scene, BannerColorHex = tint,
                FrameStyle = frame, AccentColorHex = accent, FlairStyle = flair };
            var card = new UserProfile { Avatar = preset, AccentColorHex = accent };
            var stack = new StackPanel();
            stack.Children.Add(PublicAvatarRenderer.BuildProfileBanner(card, 42, new CornerRadius(6)));
            stack.Children.Add(new TextBlock { Text = label, FontSize = 12, FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0),
                Foreground = new SolidColorBrush(UiAssets.ParseHexColor(accent, Colors.White)) });
            var button = new Button { Style = (Style)FindResource("StudioButton"), Content = stack,
                Padding = new Thickness(4, 4, 4, 6), Margin = new Thickness(3, 0, 3, 0),
                HorizontalContentAlignment = HorizontalAlignment.Stretch, ToolTip = label, Tag = preset };
            System.Windows.Automation.AutomationProperties.SetName(button, label);
            button.Click += (_, _) =>
            {
                ClearCover();
                var avatar = _working.Avatar;
                avatar.BannerStyle = preset.BannerStyle;
                avatar.BannerColorHex = preset.BannerColorHex;
                avatar.FrameStyle = preset.FrameStyle;
                avatar.FlairStyle = preset.FlairStyle;
                avatar.AccentColorHex = accent;
                _working.AccentColorHex = accent;
                RenderActivePartControls();
                RefreshPreview();
            };
            QuickLooks.Children.Add(button);
        }
    }

    private void TrackAppearance()
    {
        var current = new Look(_working.AvatarKind, _working.AvatarValue, _working.Avatar.Clone(), _working.CoverImage, _pendingCover);
        var previous = _lookHistory.LastOrDefault();
        if (previous == null || previous.Kind != current.Kind || previous.File != current.File ||
            previous.Cover != current.Cover || previous.Draft != current.Draft ||
            previous.Parts.ToCompactSpec() != current.Parts.ToCompactSpec())
        {
            _lookHistory.Add(current);
            if (_lookHistory.Count > 25) _lookHistory.RemoveAt(0);
        }
        BtnUndoLook.IsEnabled = _lookHistory.Count > 1;
        foreach (Button button in QuickLooks.Children)
        {
            var preset = (AvatarComposition)button.Tag;
            var parts = current.Parts;
            bool active = !HasCover && preset.BannerStyle == parts.BannerStyle && preset.BannerColorHex == parts.BannerColorHex &&
                preset.AccentColorHex == parts.AccentColorHex && preset.FrameStyle == parts.FrameStyle && preset.FlairStyle == parts.FlairStyle;
            button.BorderBrush = new SolidColorBrush(active ? UiAssets.ParseHexColor(parts.AccentColorHex, Colors.White) : Color.FromRgb(53, 54, 64));
            button.BorderThickness = new Thickness(active ? 2 : 1);
        }
    }

    private void UndoLook_Click(object sender, RoutedEventArgs e)
    {
        if (_lookHistory.Count < 2) return;
        _lookHistory.RemoveAt(_lookHistory.Count - 1);
        var previous = _lookHistory[^1];
        _working.CoverImage = previous.Cover;
        _pendingCover = previous.Draft;
        _working.AvatarKind = previous.Kind;
        _working.AvatarValue = previous.File;
        _working.Avatar = previous.Parts.Clone();
        _working.AccentColorHex = _working.Avatar.AccentColorHex;
        _isInitializing = true;
        try
        {
            if (previous.Kind == "custom") _customPhoto = previous.File;
            (previous.Kind switch { "custom" => RbSourceCustom, "google" => RbSourceGoogle, _ => RbSourceBuilder }).IsChecked = true;
            RefreshStudioAccount();
            RenderActivePartControls();
            RefreshPreview();
        }
        finally { _isInitializing = false; }
    }

    private void ClearCover()
    {
        _working.CoverImage = "";
        _pendingCover = null;
    }

    private void UploadCover_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = LocalizationManager.Instance.Get("StudioUploadCover"),
            Filter = "PNG, JPEG|*.png;*.jpg;*.jpeg"
        };
        if (dialog.ShowDialog(this) != true) return;
        try { PreviewCover(dialog.FileName); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or
            NotSupportedException or FormatException or InvalidDataException or ArgumentException)
        {
            TxtStatusHint.Text = LocalizationManager.Instance.Get("StudioPhotoError");
        }
    }

    internal void PreviewCover(string path)
    {
        _pendingCover = ProfileCoverArt.ReadPhoto(path);
        _working.CoverImage = "";
        RenderActivePartControls();
        RefreshPreview();
    }

    private void RemoveCover_Click(object sender, RoutedEventArgs e)
    {
        ClearCover();
        RenderActivePartControls();
        RefreshPreview();
    }

    private void RefreshStudioAccount()
    {
        var session = GoogleAuthService.Instance.CurrentSession;
        bool connected = session != null && !string.IsNullOrWhiteSpace(session.UserId);
        bool photo = connected && !string.IsNullOrWhiteSpace(session!.CachedAvatarFile) &&
            File.Exists(Path.Combine(ProfileManager.GetAvatarsDirectory(), session.CachedAvatarFile));
        RbSourceGoogle.Visibility = photo ? Visibility.Visible : Visibility.Collapsed;
        RbSourceCustom.Visibility = _customPhoto != null ? Visibility.Visible : Visibility.Collapsed;
        RbSourceBuilder.Visibility = photo || _customPhoto != null ? Visibility.Visible : Visibility.Collapsed;
        BtnStudioGoogle.Visibility = connected ? Visibility.Collapsed : Visibility.Visible;
        StudioAccountStatus.Text = connected
            ? LocalizationManager.Instance.Get("ProfileGoogleConnected", session!.DisplayName)
            : LocalizationManager.Instance.Get("ProfileGoogleOptional");
    }

    private void ConnectGoogle_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new GoogleAccountWindow { Owner = this, ConnectOnOpen = true };
        dialog.ShowDialog();
        RefreshStudioAccount();
        if (GoogleAuthService.Instance.CurrentSession is not { UserId.Length: > 0 } session) return;
        if (_working.OwnerAccountId != session.UserId)
        {
            // Preserve the guest's existing profile. A draft must never reassign another profile.
            _working.OwnerAccountId = session.UserId;
            _working.TotalAudioSeconds = _working.MonthlyAudioSeconds = 0;
            _working.UsageMonthUtc = "";
            _saveAsAccountCopy = true;
            RefreshActivity();
            TxtStatusHint.Text = "Saving creates a new look for this account. Your original profile stays unchanged.";
        }
    }
}

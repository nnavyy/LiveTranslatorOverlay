using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using LiveTranslatorOverlay.Core;
using LiveTranslatorOverlay.Core.Auth;
using LiveTranslatorOverlay.Core.Localization;
using LiveTranslatorOverlay.Core.Profiles;

namespace LiveTranslatorOverlay
{
    public partial class GoogleAccountWindow : Window
    {
        private CancellationTokenSource? _signInCts;
        public bool ConnectOnOpen { get; init; }

        private readonly Func<CancellationToken, bool, Task<GoogleAccountSession>> _signIn;

        public GoogleAccountWindow() : this(GoogleAuthService.Instance.SignInAsync) { }

        private readonly TimeSpan _timeout;

        internal GoogleAccountWindow(Func<CancellationToken, bool, Task<GoogleAccountSession>> signIn, TimeSpan? timeout = null)
        {
            _signIn = signIn;
            _timeout = timeout ?? TimeSpan.FromMinutes(10);
            InitializeComponent();
            Icon = UiAssets.AppIcon;
            ImgBrandLogo.Source = UiAssets.LogoMark;

            SourceInitialized += (_, _) => CaptureExclusion.ExcludeFromCapture(this);
            PreviewKeyDown += (_, e) =>
            {
                if (e.Key == Key.Escape)
                {
                    Close();
                    e.Handled = true;
                }
            };

            EventHandler onLangChanged = (_, _) => Dispatcher.Invoke(ApplyLocalization);
            EventHandler<GoogleAccountSession?> onSessionChanged = (_, _) => Dispatcher.Invoke(RefreshUiState);
            LocalizationManager.Instance.LanguageChanged += onLangChanged;
            GoogleAuthService.Instance.SessionChanged += onSessionChanged;
            Closed += (_, _) =>
            {
                _signInCts?.Cancel();
                LocalizationManager.Instance.LanguageChanged -= onLangChanged;
                GoogleAuthService.Instance.SessionChanged -= onSessionChanged;
            };

            ApplyLocalization();
            Loaded += OpenPickerOnce;
        }

        private async void OpenPickerOnce(object sender, RoutedEventArgs args)
        {
            Loaded -= OpenPickerOnce;
            if (ConnectOnOpen && !GoogleAuthService.Instance.IsSignedIn && GoogleOAuthConfig.Load().IsConfigured)
                await StartGoogleSignInAsync(forceAccountPicker: true);
        }

        private void RefreshUiState()
        {
            var session = GoogleAuthService.Instance.CurrentSession;
            bool available = GoogleOAuthConfig.Load().IsConfigured;
            BtnGoogleSignIn.Visibility = available && _signInCts == null ? Visibility.Visible : Visibility.Collapsed;
            BtnSwitchGoogleAccount.IsEnabled = available && _signInCts == null;
            TxtSignInExplain.Text = LocalizationManager.Instance.Get(available ? "GoogleSignInExplain" : "GoogleUnavailable");

            if (session != null && !string.IsNullOrWhiteSpace(session.UserId))
            {
                PanelSignedOut.Visibility = Visibility.Collapsed;
                PanelSignedIn.Visibility = Visibility.Visible;
                TxtAccountName.Text = string.IsNullOrWhiteSpace(session.DisplayName) ? session.Email : session.DisplayName;
                TxtAccountEmail.Text = session.Email;

                int ownedCount = ProfileManager.Instance.GetAllProfiles()
                    .Count(p => string.Equals(p.OwnerAccountId, session.UserId, StringComparison.OrdinalIgnoreCase));
                TxtAccountMeta.Text = LocalizationManager.Instance.Get("GoogleAccountProfileCount", ownedCount);

                ImgGoogleAvatar.ImageSource = UiAssets.LoadAvatarFileFromAvatarsDir(session.CachedAvatarFile)
                    ?? UiAssets.LoadBuiltInAvatar("avatar-balanced.png");
            }
            else
            {
                PanelSignedOut.Visibility = Visibility.Visible;
                PanelSignedIn.Visibility = Visibility.Collapsed;
            }
        }

        private async void BtnGoogleSignIn_Click(object sender, RoutedEventArgs e)
        {
            await StartGoogleSignInAsync(forceAccountPicker: true);
        }

        private async void BtnSwitchGoogleAccount_Click(object sender, RoutedEventArgs e)
        {
            await StartGoogleSignInAsync(forceAccountPicker: true);
        }

        private async Task StartGoogleSignInAsync(bool forceAccountPicker)
        {
            if (_signInCts != null) return;
            var loc = LocalizationManager.Instance;
            if (!GoogleOAuthConfig.Load().IsConfigured)
            {
                TxtStatus.Foreground = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B));
                TxtStatus.Text = loc.Get("GoogleUnavailable");
                return;
            }

            _signInCts = new CancellationTokenSource();
            using var deadline = new CancellationTokenSource(_timeout);
            using var attempt = CancellationTokenSource.CreateLinkedTokenSource(_signInCts.Token, deadline.Token);
            BtnSignOut.IsEnabled = false;
            BtnGoogleSignIn.Visibility = Visibility.Collapsed;
            BtnSwitchGoogleAccount.IsEnabled = false;
            BtnCancelSignIn.Visibility = Visibility.Visible;
            TxtStatus.Foreground = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8));
            TxtStatus.Text = loc.Get("GoogleSignInPending");

            try
            {
                var session = await _signIn(attempt.Token, forceAccountPicker);
                ProfileManager.Instance.EnsureGoogleAccountProfile(session);
                TxtStatus.Foreground = new SolidColorBrush(Color.FromRgb(0x30, 0xD1, 0x58));
                TxtStatus.Text = loc.Get("GoogleSignInSuccess", string.IsNullOrWhiteSpace(session.DisplayName) ? session.Email : session.DisplayName);
                RefreshUiState();
                if (ConnectOnOpen && IsLoaded) Close();
            }
            catch (OperationCanceledException)
            {
                TxtStatus.Foreground = new SolidColorBrush(Color.FromRgb(0x9A, 0x9A, 0xA6));
                TxtStatus.Text = loc.Get(_signInCts.IsCancellationRequested ? "GoogleSignInCanceled" :
                    deadline.IsCancellationRequested ? "GoogleSignInExpired" : "GoogleRetry");
            }
            catch (GoogleClientConfigurationException)
            {
                TxtStatus.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x45, 0x3A));
                TxtStatus.Text = loc.Get("GoogleClientRejected");
            }
            catch (Exception)
            {
                TxtStatus.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x45, 0x3A));
                TxtStatus.Text = loc.Get("GoogleRetry");
            }
            finally
            {
                _signInCts.Dispose();
                _signInCts = null;
                BtnSignOut.IsEnabled = true;
                if (IsLoaded) RefreshUiState();
                BtnCancelSignIn.Visibility = Visibility.Collapsed;
            }
        }

        private void BtnCancelSignIn_Click(object sender, RoutedEventArgs e)
        {
            _signInCts?.Cancel();
        }

        private void BtnApplyGooglePhoto_Click(object sender, RoutedEventArgs e)
        {
            var session = GoogleAuthService.Instance.CurrentSession;
            if (session == null || string.IsNullOrWhiteSpace(session.CachedAvatarFile))
            {
                TxtStatus.Foreground = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B));
                TxtStatus.Text = "No Google profile photo is cached for this account.";
                return;
            }

            var active = ProfileManager.Instance.GetActiveProfile();
            active.AvatarKind = "google";
            active.AvatarValue = session.CachedAvatarFile;
            ProfileManager.Instance.SaveProfile(active, activate: true);
            TxtStatus.Foreground = new SolidColorBrush(Color.FromRgb(0x30, 0xD1, 0x58));
            TxtStatus.Text = $"Updated '{active.Name}' avatar to your Google profile photo.";
        }

        private async void BtnSignOut_Click(object sender, RoutedEventArgs e)
        {
            BtnSignOut.IsEnabled = false;
            try
            {
                await GoogleAuthService.Instance.SignOutAsync();
                ProfileManager.Instance.ActivateLocalGuestFallback();
                TxtStatus.Foreground = new SolidColorBrush(Color.FromRgb(0x9A, 0x9A, 0xA6));
                TxtStatus.Text = LocalizationManager.Instance.Get("GoogleSignedOutMsg");
                RefreshUiState();
            }
            finally
            {
                BtnSignOut.IsEnabled = true;
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();

        public void ApplyLocalization()
        {
            var loc = LocalizationManager.Instance;
            Title = loc.Get("GoogleAccountTitle");
            TxtTitle.Text = loc.Get("GoogleAccountTitle");
            TxtSubtitle.Text = loc.Get("GoogleAccountSubtitle");
            TxtSignInExplain.Text = loc.Get("GoogleSignInExplain");
            TxtGoogleSignInBtn.Text = loc.Get("GoogleContinueBtn");
            BtnCancelSignIn.Content = loc.Get("GoogleCancelSignIn");
            TxtBtnApplyGooglePhoto.Text = loc.Get("ProfileUseGoogleAvatar");
            TxtBtnSwitchGoogle.Text = loc.Get("GoogleSwitchAccount");
            TxtBtnSignOut.Text = loc.Get("GoogleSignOut");
            BtnClose.Content = loc.Get("FeedbackClose");
            RefreshUiState();
        }
    }
}

using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using LiveTranslatorOverlay.Core;
using LiveTranslatorOverlay.Core.Localization;
using LiveTranslatorOverlay.Core.Profiles;

namespace LiveTranslatorOverlay
{
    public partial class HistoryWindow : Window
    {
        private System.Threading.CancellationTokenSource? _summaryCts;
        private bool _following = true;
        private long _lastVersion;

        public HistoryWindow()
        {
            InitializeComponent();
            Icon = UiAssets.AppIcon;
            UiAssets.ApplyAccentColor(Resources, ProfileManager.Instance.GetActiveProfile().AccentColorHex);

            PreviewKeyDown += (_, e) =>
            {
                if (e.Key == Key.Escape)
                {
                    Close();
                    e.Handled = true;
                }
            };

            ApplyLocalization();
            TxtHistory.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(OnHistoryScrollChanged));
            EventHandler onLanguageChanged = (_, _) => Dispatcher.Invoke(ApplyLocalization);
            LocalizationManager.Instance.LanguageChanged += onLanguageChanged;
            Closed += (_, _) => LocalizationManager.Instance.LanguageChanged -= onLanguageChanged;
            Closing += (_, _) => _summaryCts?.Cancel();
        }

        public HistoryWindow(string initialHistory, long version = 0) : this()
        {
            if (!string.IsNullOrEmpty(initialHistory))
            {
                TxtHistory.Text = initialHistory;
            }
            _lastVersion = version;
        }

        public void ApplyLocalization()
        {
            var loc = LocalizationManager.Instance;
            this.Title = loc.Get("HistoryTitle");
            if (TxtHistoryHeader != null) TxtHistoryHeader.Text = loc.Get("HistoryTitle");
            if (TxtBtnSummarize != null) TxtBtnSummarize.Text = loc.Get("BtnSummarize");
            if (TxtBtnCopy != null) TxtBtnCopy.Text = loc.Get("BtnCopy");
            if (BtnClear != null) BtnClear.Content = loc.Get("BtnClear");
            if (BtnSave != null) BtnSave.Content = loc.Get("BtnSave");
        }

        public void SetHistory(string text)
        {
            TxtHistory.Text = text;
            TxtHistory.ScrollToEnd();
        }

        public void AppendEntry(string entry, long version)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.Invoke(() => AppendEntry(entry, version));
                return;
            }
            if (version <= _lastVersion || string.IsNullOrEmpty(entry)) return;
            _lastVersion = version;
            TxtHistory.AppendText(entry);
        }

        public void AppendText(string sourceText, string translatedText)
        {
            Dispatcher.Invoke(() =>
            {
                string entry = $"[{DateTime.Now:HH:mm:ss}]\r\nOriginal: {sourceText}\r\nTranslated: {translatedText}\r\n----------------------------------------\r\n\r\n";
                TxtHistory.AppendText(entry);
            });
        }

        private void OnHistoryScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            if (e.ExtentHeightChange == 0 && e.ViewportHeightChange == 0)
            {
                SetFollowing(HistoryScrollPolicy.ShouldFollowTail(e.VerticalOffset, e.ViewportHeight, e.ExtentHeight));
            }
            else if (_following)
            {
                TxtHistory.ScrollToEnd();
            }
        }

        private void SetFollowing(bool following)
        {
            _following = following;
            if (BtnJumpLatest != null)
                BtnJumpLatest.Visibility = following ? Visibility.Collapsed : Visibility.Visible;
        }

        private void BtnJumpLatest_Click(object sender, RoutedEventArgs e)
        {
            SetFollowing(true);
            TxtHistory.ScrollToEnd();
        }

        private void BtnCopyAll_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtHistory.Text)) return;
            try
            {
                Clipboard.SetText(TxtHistory.Text);
            }
            catch { }
        }

        private void BtnClear_Click(object sender, RoutedEventArgs e)
        {
            TxtHistory.Clear();
            SetFollowing(true);
            if (Application.Current?.MainWindow is MainWindow mainWin)
            {
                _lastVersion = Math.Max(_lastVersion, mainWin.ClearHistoryBuffer());
            }
        }

        private async void BtnSummarize_Click(object sender, RoutedEventArgs e)
        {
            var loc = LocalizationManager.Instance;
            if (string.IsNullOrWhiteSpace(TxtHistory.Text))
            {
                MessageBox.Show(loc.Get("MsgEmptyHistory"), loc.Get("TitleEmpty"), MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            Window? loadingWindow = null;
            BtnSummarize.IsEnabled = false;
            using var summaryCts = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(35));
            _summaryCts = summaryCts;
            try
            {
                string apiKey = "";
                if (Application.Current?.MainWindow is MainWindow mainWin)
                {
                    apiKey = mainWin.GetGroqTranslationKey();
                }

                if (string.IsNullOrWhiteSpace(apiKey))
                {
                    MessageBox.Show("Select Groq translation and enter a key to summarize history. This sends the history text to Groq.", loc.Get("TitleError"), MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                string conversation = TxtHistory.Text;
                if (conversation.Length > 15000)
                    conversation = conversation.Substring(conversation.Length - 15000);

                loadingWindow = new Window
                {
                    Title = loc.Get("WindowSummarizingTitle"),
                    Icon = UiAssets.AppIcon,
                    Width = 320,
                    Height = 120,
                    Background = new SolidColorBrush(Color.FromRgb(0x14, 0x15, 0x1B)),
                    Foreground = new SolidColorBrush(Color.FromRgb(0xF4, 0xF4, 0xF8)),
                    WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    Owner = this,
                    ResizeMode = ResizeMode.NoResize,
                    Content = new TextBlock
                    {
                        Text = loc.Get("TxtSummarizing"),
                        TextAlignment = TextAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        Foreground = new SolidColorBrush(Color.FromRgb(0xE5, 0xE5, 0xEA)),
                        Margin = new Thickness(16),
                        TextWrapping = TextWrapping.Wrap
                    }
                };
                loadingWindow.SourceInitialized += (_, _) => CaptureExclusion.ExcludeFromCapture(loadingWindow);
                loadingWindow.Show();

                using var client = new System.Net.Http.HttpClient();
                client.Timeout = TimeSpan.FromSeconds(30);
                using var request = new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Post, "https://api.groq.com/openai/v1/chat/completions");
                request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", apiKey);

                string systemPrompt = loc.Get("AiSummaryPrompt");

                var tempProvider = new Core.Translation.GroqTranslateProvider(apiKey);
                string bestModel = await tempProvider.GetBestAvailableModelAsync().WaitAsync(summaryCts.Token);

                var payload = new
                {
                    model = bestModel,
                    messages = new[]
                    {
                        new { role = "system", content = systemPrompt },
                        new { role = "user", content = conversation }
                    },
                    temperature = 0.3,
                    max_tokens = 1024
                };

                request.Content = new System.Net.Http.StringContent(System.Text.Json.JsonSerializer.Serialize(payload), System.Text.Encoding.UTF8, "application/json");

                using var response = await client.SendAsync(request, summaryCts.Token);
                if (!IsLoaded) return;

                if (response.IsSuccessStatusCode)
                {
                    var json = await response.Content.ReadAsStringAsync();
                    using var doc = System.Text.Json.JsonDocument.Parse(json);
                    var choices = doc.RootElement.GetProperty("choices");
                    if (choices.GetArrayLength() > 0)
                    {
                        var content = choices[0].GetProperty("message").GetProperty("content").GetString() ?? "";

                        if (content.Contains("<think>"))
                        {
                            int endIdx = content.IndexOf("</think>");
                            if (endIdx != -1) content = content.Substring(endIdx + 8).Trim();
                        }

                        var summaryWindow = new Window
                        {
                            Title = loc.Get("WindowSummaryTitle"),
                            Icon = UiAssets.AppIcon,
                            Width = 700,
                            Height = 600,
                            Background = new SolidColorBrush(Color.FromRgb(0x11, 0x12, 0x16)),
                            Foreground = new SolidColorBrush(Color.FromRgb(0xF4, 0xF4, 0xF8)),
                            WindowStartupLocation = WindowStartupLocation.CenterOwner,
                            Owner = this
                        };

                        var txtOut = new TextBox
                        {
                            Text = content,
                            TextWrapping = TextWrapping.Wrap,
                            AcceptsReturn = true,
                            Margin = new Thickness(16),
                            Padding = new Thickness(14),
                            Background = new SolidColorBrush(Color.FromRgb(0x18, 0x19, 0x20)),
                            Foreground = new SolidColorBrush(Color.FromRgb(0xF4, 0xF4, 0xF8)),
                            BorderBrush = new SolidColorBrush(Color.FromArgb(0x24, 0xFF, 0xFF, 0xFF)),
                            BorderThickness = new Thickness(1),
                            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"),
                            FontSize = 14,
                            IsReadOnly = true,
                            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
                        };

                        summaryWindow.SourceInitialized += (_, _) => CaptureExclusion.ExcludeFromCapture(summaryWindow);
                        summaryWindow.Content = txtOut;
                        summaryWindow.Show();
                    }
                }
                else
                {
                    string err = await response.Content.ReadAsStringAsync();
                    MessageBox.Show($"API Error: {response.StatusCode}\n{err}", loc.Get("TitleError"), MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                if (IsLoaded) MessageBox.Show($"{loc.Get("TitleError")}: {ex.Message}", loc.Get("TitleError"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                if (loadingWindow?.IsLoaded == true) loadingWindow.Close();
                _summaryCts = null;
                BtnSummarize.IsEnabled = true;
            }
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            var loc = LocalizationManager.Instance;
            try
            {
                var picker = new Microsoft.Win32.SaveFileDialog
                {
                    FileName = $"LiveTranslator_History_{DateTime.Now:yyyyMMdd_HHmmss}.txt",
                    Filter = "Text files (*.txt)|*.txt",
                    DefaultExt = ".txt",
                    OverwritePrompt = true
                };
                if (picker.ShowDialog(this) != true) return;
                string fullPath = picker.FileName;

                File.WriteAllText(fullPath, TxtHistory.Text);
                MessageBox.Show(loc.Get("MsgSavedSuccess", fullPath), loc.Get("TitleSuccess"), MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(loc.Get("MsgSaveFailed", ex.Message), loc.Get("TitleError"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}

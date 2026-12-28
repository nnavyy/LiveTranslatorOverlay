using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using LiveTranslatorOverlay.Core.Update;

namespace LiveTranslatorOverlay.Core;

/// <summary>
/// Dedicated Developer Dashboard window accessible from the top navigation bar (--developer).
/// Unifies Diagnostics & Tools, Payments & Beta Grants, and interactive Supabase setup + examples.
/// </summary>
public sealed class DeveloperWindow : Window
{
    private readonly CancellationTokenSource _lifetime = new();
    private readonly OwnerGrantsPanel _grantsPanel;
    private readonly TabControl _tabs;
    private readonly TextBlock _connPillText;
    private readonly Border _connPill;

    public DeveloperWindow(Window? owner, int initialTab = 0)
    {
        Owner = owner;
        Title = "Developer Console — Live Translator";
        Icon = UiAssets.AppIcon;
        Width = 940;
        Height = 700;
        MinWidth = 760;
        MinHeight = 560;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        FontSize = 13.5;

        Background = Solid("#111217");
        Foreground = Solid("#F4F4F8");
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
        }

        _grantsPanel = new OwnerGrantsPanel(showHeader: false);

        _connPillText = new TextBlock { FontSize = 11.5, FontWeight = FontWeights.SemiBold };
        _connPill = new Border
        {
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(12, 5, 12, 5),
            VerticalAlignment = VerticalAlignment.Center,
            Child = _connPillText
        };
        RefreshConnectionBadge();

        var header = new DockPanel { Margin = new Thickness(24, 18, 24, 12) };
        DockPanel.SetDock(_connPill, Dock.Right);
        header.Children.Add(_connPill);

        var titleStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        if (UiAssets.CreateLogoControl(28) is { } logo)
        {
            logo.Margin = new Thickness(0, 0, 12, 0);
            titleStack.Children.Add(logo);
        }
        titleStack.Children.Add(new StackPanel
        {
            Children =
            {
                new TextBlock { Text = "Developer Console", FontSize = 20, FontWeight = FontWeights.SemiBold, Foreground = Solid("#F8FAFC") },
                new TextBlock { Text = "Diagnostics, Owner Grants & Supabase Configuration", FontSize = 12, Foreground = Solid("#9A9AA6") }
            }
        });
        header.Children.Add(titleStack);

        _tabs = new TabControl
        {
            Background = Solid("#111217"),
            BorderThickness = new Thickness(0),
            Margin = new Thickness(20, 0, 20, 12),
            Items =
            {
                new TabItem { Header = "Overview & Tools", Content = BuildOverviewTab() },
                new TabItem { Header = "Payments & Beta Grants", Content = _grantsPanel },
                new TabItem { Header = "Supabase Setup & Examples", Content = BuildSupabaseTab() }
            }
        };
        if (initialTab >= 0 && initialTab < _tabs.Items.Count)
            _tabs.SelectedIndex = initialTab;

        var closeBtn = MakeButton("Close", primary: false);
        closeBtn.IsCancel = true;
        closeBtn.Click += (_, _) => Close();
        DockPanel.SetDock(closeBtn, Dock.Right);

        var footer = new Border
        {
            Background = Solid("#16161D"),
            BorderBrush = Solid("#282A36"),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(24, 12, 24, 12),
            Child = new DockPanel { LastChildFill = false, Children = { closeBtn } }
        };

        DockPanel.SetDock(header, Dock.Top);
        DockPanel.SetDock(footer, Dock.Bottom);
        Content = new DockPanel { LastChildFill = true, Children = { header, footer, _tabs } };

        SourceInitialized += (_, _) => CaptureExclusion.ExcludeFromCapture(this);
        Closed += (_, _) =>
        {
            _grantsPanel.Dispose();
            if (!_lifetime.IsCancellationRequested) _lifetime.Cancel();
            _lifetime.Dispose();
        };
    }

    public void SelectTab(int index)
    {
        if (index >= 0 && index < _tabs.Items.Count)
            _tabs.SelectedIndex = index;
    }

    private void RefreshConnectionBadge()
    {
        var client = new CommunityClient(AppSettings.DataDirectory);
        bool configured = client.HasOnlineAccountService || File.Exists(Path.Combine(AppSettings.DataDirectory, "community.json"));
        _connPillText.Text = configured ? "Supabase Configured" : "Local Preview Mode";
        _connPillText.Foreground = Solid(configured ? "#34D399" : "#FBBF24");
        _connPill.Background = Solid(configured ? "#123229" : "#2D2312");
        _connPill.BorderBrush = Solid(configured ? "#2E7D5E" : "#785319");
        _connPill.BorderThickness = new Thickness(1);
    }

    private UIElement BuildOverviewTab()
    {
        var panel = new StackPanel { Margin = new Thickness(4, 10, 4, 16) };
        var client = new CommunityClient(AppSettings.DataDirectory);
        var hw = client.GetDeviceIdentity();
        string deviceId = AppSettings.GetOrCreateDeviceId();

        var kpiGrid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        for (int i = 0; i < 7; i++)
            kpiGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = i % 2 == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(10) });

        var kpiItems = new[]
        {
            KpiTile("App Version", AppVersion.DisplayString),
            KpiTile("Device ID", deviceId),
            KpiTile("Guest Handle", hw.GuestDisplayTag),
            KpiTile("Rankings Backend", File.Exists(Path.Combine(AppSettings.DataDirectory, "community.json")) ? "community.json active" : "Local preview")
        };
        for (int i = 0; i < kpiItems.Length; i++)
        {
            Grid.SetColumn(kpiItems[i], i * 2);
            kpiGrid.Children.Add(kpiItems[i]);
        }
        panel.Children.Add(kpiGrid);

        // File Integrity & Data Directory
        var reportBox = new TextBox
        {
            IsReadOnly = true,
            TextWrapping = TextWrapping.Wrap,
            FontFamily = new FontFamily("Consolas"),
            FontSize = 11.5,
            Background = Solid("#0E0F14"),
            Foreground = Solid("#CBD5E1"),
            BorderBrush = Solid("#2A2C38"),
            Padding = new Thickness(12, 10, 12, 10),
            MinHeight = 110,
            MaxHeight = 200,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Text = "Click 'Check Application Files' to compute and verify SHA-256 build manifests."
        };
        var checkFilesBtn = MakeButton("Check Application Files", primary: true);
        checkFilesBtn.Click += async (_, _) =>
        {
            checkFilesBtn.IsEnabled = false;
            reportBox.Text = "Checking installed application files...";
            try
            {
                string result = await InstallationIntegrity.CheckAsync();
                if (!_lifetime.IsCancellationRequested)
                    reportBox.Text = $"App version: {AppVersion.DisplayString}\nDevice ID: {deviceId}\nData dir: {AppSettings.DataDirectory}\n\n{result}";
            }
            catch (Exception ex)
            {
                reportBox.Text = $"Integrity check error: {ex.Message}";
            }
            finally
            {
                if (!_lifetime.IsCancellationRequested) checkFilesBtn.IsEnabled = true;
            }
        };

        var openDataBtn = MakeButton("Open App Data Folder");
        openDataBtn.Click += (_, _) => OpenTarget(AppSettings.DataDirectory);

        var fileButtons = new WrapPanel { Margin = new Thickness(0, 0, 0, 10), Children = { WithMargin(checkFilesBtn), WithMargin(openDataBtn) } };
        string archive = Path.Combine(AppContext.BaseDirectory, "versions");
        if (Directory.Exists(archive))
        {
            var archBtn = MakeButton("Open Local Version Archive");
            archBtn.Click += (_, _) => OpenTarget(archive);
            fileButtons.Children.Add(WithMargin(archBtn));
        }

        panel.Children.Add(Card(new StackPanel
        {
            Children =
            {
                Heading("File Integrity & Local Data", 14.5, 4),
                Muted("Verify application binary checksums and open %LOCALAPPDATA% storage."),
                fileButtons,
                reportBox
            }
        }));

        // Quick Launchers & External Links
        var launchers = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        AddActionButton(launchers, "Community Rankings", () => new CommunityWindow(this, TimeSpan.Zero, showSupport: false).ShowDialog());
        AddActionButton(launchers, "Public Profile Studio", () => new ProfileStudioWindow().ShowDialog());
        AddActionButton(launchers, "Google Account", () => new GoogleAccountWindow { Owner = this }.ShowDialog());
        AddActionButton(launchers, "Translation History", () => new HistoryWindow("").Show());

        var extLinks = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        AddActionButton(extLinks, "Public Releases", () => OpenTarget("https://github.com/nnavyy/LiveTranslatorOverlay/releases"));
        AddActionButton(extLinks, "Private Releases", () => OpenTarget("https://github.com/nnavyy/LiveTranslatorOverlay-private/releases"));
        AddActionButton(extLinks, "Feedback Mailbox (Gmail)", () => OpenTarget("https://mail.google.com/mail/?authuser=nandazhafran%40gmail.com#search/in%3Aanywhere%20%22Live%20Translator%22"));
        AddActionButton(extLinks, "Report Status JSON", () => OpenTarget("https://github.com/nnavyy/LiveTranslatorOverlay/blob/main/reports_status.json"));

        panel.Children.Add(Card(new StackPanel
        {
            Children =
            {
                Heading("Window Launchers & Project Links", 14.5, 4),
                Muted("Open internal dialogs for testing or inspect release feeds."),
                launchers,
                extLinks
            }
        }));

        var scroll = new ScrollViewer
        {
            Content = panel,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        SmoothScrollBehavior.Attach(scroll);
        return scroll;
    }

    private UIElement BuildSupabaseTab()
    {
        var panel = new StackPanel { Margin = new Thickness(4, 10, 4, 16) };

        // Quick Local Config Writer (community.json)
        string cfgPath = Path.Combine(AppSettings.DataDirectory, "community.json");
        string initialUrl = "";
        string initialKey = "";
        bool initialPreview = true;
        try
        {
            if (File.Exists(cfgPath))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(cfgPath));
                if (doc.RootElement.TryGetProperty("url", out var u)) initialUrl = u.GetString() ?? "";
                if (doc.RootElement.TryGetProperty("publishableKey", out var k)) initialKey = k.GetString() ?? "";
                if (doc.RootElement.TryGetProperty("previewManualRequests", out var p) && p.ValueKind is JsonValueKind.True or JsonValueKind.False)
                    initialPreview = p.GetBoolean();
            }
        }
        catch { }

        var urlBox = DarkInput(initialUrl, "https://your-project-ref.supabase.co/");
        var keyBox = DarkInput(initialKey, "sb_publishable_...");
        var previewChk = new CheckBox
        {
            Content = "Enable previewManualRequests (staging OTP & request preview)",
            IsChecked = initialPreview,
            Foreground = Solid("#D4D4DE"),
            Margin = new Thickness(0, 4, 0, 10)
        };
        var cfgStatus = new TextBlock
        {
            Text = $"Config file: {cfgPath}",
            FontSize = 11.5,
            Foreground = Solid("#94A3B8"),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 8, 0, 0)
        };

        var saveCfgBtn = MakeButton("Save community.json", primary: true);
        var testCfgBtn = MakeButton("Test Connection");
        var openCfgDirBtn = MakeButton("Open Folder");

        saveCfgBtn.Click += (_, _) =>
        {
            string url = (urlBox.Text ?? "").Trim();
            if (!url.EndsWith('/')) url += "/";
            string key = (keyBox.Text ?? "").Trim();
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || !(uri.Scheme == Uri.UriSchemeHttps || uri.IsLoopback))
            {
                cfgStatus.Foreground = Solid("#FCA5A5");
                cfgStatus.Text = "Enter a valid HTTPS Supabase URL (for example https://abcd1234.supabase.co/).";
                return;
            }
            if (!key.StartsWith("sb_publishable_", StringComparison.Ordinal))
            {
                cfgStatus.Foreground = Solid("#FCA5A5");
                cfgStatus.Text = "Publishable Key must start with sb_publishable_. Never put service_role keys in community.json.";
                return;
            }
            Directory.CreateDirectory(AppSettings.DataDirectory);
            string json = JsonSerializer.Serialize(new
            {
                url,
                publishableKey = key,
                previewManualRequests = previewChk.IsChecked == true
            }, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(cfgPath, json);
            cfgStatus.Foreground = Solid("#86EFAC");
            cfgStatus.Text = $"Saved {cfgPath}. Live client calls will use this project.";
            RefreshConnectionBadge();
        };

        testCfgBtn.Click += async (_, _) =>
        {
            testCfgBtn.IsEnabled = false;
            cfgStatus.Foreground = Solid("#93C5FD");
            cfgStatus.Text = "Testing connection to Supabase lt_community_board RPC...";
            try
            {
                var client = new CommunityClient(AppSettings.DataDirectory);
                var page = await client.ReadAsync(CommunityBoard.AllTime, "", 0, _lifetime.Token);
                cfgStatus.Foreground = Solid(page.Available ? "#86EFAC" : "#FCD34D");
                cfgStatus.Text = page.Available
                    ? $"Connected. Returned {page.Entries.Length} entries from AllTime board."
                    : $"Reached server / offline fallback: {page.Message}";
            }
            catch (Exception ex)
            {
                cfgStatus.Foreground = Solid("#FCA5A5");
                cfgStatus.Text = $"Test error: {ex.Message}";
            }
            finally
            {
                if (!_lifetime.IsCancellationRequested) testCfgBtn.IsEnabled = true;
            }
        };
        openCfgDirBtn.Click += (_, _) => OpenTarget(AppSettings.DataDirectory);

        var inputGrid = new Grid { Margin = new Thickness(0, 6, 0, 8) };
        inputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        inputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
        inputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var leftStack = new StackPanel { Children = { Label("Supabase Project URL"), urlBox } };
        var rightStack = new StackPanel { Children = { Label("Publishable Key (sb_publishable_...)"), keyBox } };
        Grid.SetColumn(leftStack, 0);
        Grid.SetColumn(rightStack, 2);
        inputGrid.Children.Add(leftStack);
        inputGrid.Children.Add(rightStack);

        panel.Children.Add(Card(new StackPanel
        {
            Children =
            {
                Heading("Quick Client Config (community.json)", 14.5, 4),
                Muted("Writes %LOCALAPPDATA%\\LiveTranslatorOverlay\\community.json safely using a publishable client key."),
                inputGrid,
                previewChk,
                new WrapPanel { Children = { WithMargin(saveCfgBtn), WithMargin(testCfgBtn), openCfgDirBtn } },
                cfgStatus
            }
        }));

        // Step-by-Step Guide & Copyable Examples
        panel.Children.Add(ExampleCard(
            "Step 1 · Link Supabase Project & Apply Migrations (8 Files in Order)",
            "Run via Supabase CLI from LiveTranslatorOverlay\\ (or paste each SQL file under supabase\\migrations\\ in Supabase SQL Editor):",
            "supabase link --project-ref <YOUR_PROJECT_REF>\n" +
            "supabase db push\n\n" +
            "# Ordered SQL files in supabase/migrations/:\n" +
            "# 1. 20261110152000_community_rankings.sql\n" +
            "# 2. 20261111100000_manual_purchase_preview.sql\n" +
            "# 3. 20261111210000_public_profile_support.sql\n" +
            "# 4. 20261123120000_account_login_donations_and_tiers.sql\n" +
            "# 5. 20261123180000_guest_donations_hwid_and_antiabuse.sql\n" +
            "# 6. 20261123210000_owner_grants_and_private_beta.sql\n" +
            "# 7. 20261123220000_enable_authenticated_rankings.sql\n" +
            "# 8. 20261202180000_donor_and_veteran_badges.sql"));

        panel.Children.Add(ExampleCard(
            "Step 2 · Client Config Example (community.json)",
            "Save at %LOCALAPPDATA%\\LiveTranslatorOverlay\\community.json (never commit keys to Git):",
            "{\n" +
            "  \"url\": \"https://YOUR-PROJECT-REF.supabase.co/\",\n" +
            "  \"publishableKey\": \"sb_publishable_YOUR_PUBLISHABLE_KEY\",\n" +
            "  \"previewManualRequests\": true\n" +
            "}"));

        panel.Children.Add(ExampleCard(
            "Step 3 · Open Global Rankings & Inspect Test Data (SQL Editor)",
            "Rankings default to closed for safety until you flip rankings_open = true:",
            "UPDATE community_private.settings\n" +
            "SET rankings_open = true,\n" +
            "    manual_purchase_preview_open = true;\n\n" +
            "-- Check top global rankings projection\n" +
            "SELECT * FROM public.lt_community_board('all_time', '', 0);"));

        panel.Children.Add(ExampleCard(
            "Step 4 · Owner Grants & Private Beta Storage CLI (PowerShell)",
            "Manage user grants 1-by-1 in the Payments & Beta Grants tab or via CLI (set SUPABASE_URL + SUPABASE_SERVICE_ROLE_KEY):",
            "# List pending account & guest User#XXXXX requests\n" +
            "powershell -NoProfile -ExecutionPolicy Bypass -File .\\scripts\\owner-grants.ps1 -Action list -Status pending\n\n" +
            "# Approve a paid user request and unlock private Beta access\n" +
            "powershell -NoProfile -ExecutionPolicy Bypass -File .\\scripts\\owner-grants.ps1 -Action grant -RequestId \"<uuid>\" -GrantBeta -Note \"Verified\"\n\n" +
            "# Verify a guest donation (appears on Supporters board as User#XXXXX)\n" +
            "powershell -NoProfile -ExecutionPolicy Bypass -File .\\scripts\\owner-grants.ps1 -Action grant-guest -RequestId \"<uuid>\"\n\n" +
            "# Deploy Beta storage bucket ('beta-releases') + Edge Function\n" +
            "supabase functions deploy beta-release\n" +
            "powershell -NoProfile -ExecutionPolicy Bypass -File .\\scripts\\owner-grants.ps1 -Action publish-beta -Version 2.1.2 -Runtime win-x64 -ZipPath .\\publish-beta\\LiveTranslatorOverlay-Windows-x64.zip"));

        panel.Children.Add(ExampleCard(
            "Step 5 · Optional Branded OTP & Receipt Email Setup (Resend SMTP)",
            "Configure noreply@livetranslator.app OTP delivery with a dry-run preview first:",
            "powershell -NoProfile -ExecutionPolicy Bypass -File .\\supabase\\email\\configure-supabase-smtp.ps1 -DryRun\n\n" +
            "# Full reference doc: docs/SUPABASE_SETUP_GUIDE.md"));

        var openGuideBtn = MakeButton("Open Full Guide (docs/SUPABASE_SETUP_GUIDE.md)");
        openGuideBtn.Click += (_, _) =>
        {
            string docPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "docs", "SUPABASE_SETUP_GUIDE.md"));
            if (!File.Exists(docPath))
                docPath = Path.Combine(AppContext.BaseDirectory, "docs", "SUPABASE_SETUP_GUIDE.md");
            if (File.Exists(docPath)) OpenTarget(docPath);
            else MessageBox.Show(this, "Look up docs/SUPABASE_SETUP_GUIDE.md in the repository root.", Title);
        };
        panel.Children.Add(openGuideBtn);

        var scroll = new ScrollViewer
        {
            Content = panel,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        SmoothScrollBehavior.Attach(scroll);
        return scroll;
    }

    private static Border ExampleCard(string title, string caption, string snippet)
    {
        var box = new TextBox
        {
            Text = snippet,
            IsReadOnly = true,
            TextWrapping = TextWrapping.NoWrap,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            FontFamily = new FontFamily("Consolas"),
            FontSize = 11.5,
            Background = Solid("#0D0E13"),
            Foreground = Solid("#E2E8F0"),
            BorderBrush = Solid("#2A2C38"),
            Padding = new Thickness(12, 10, 12, 10)
        };
        var copyBtn = MakeButton("Copy", primary: false);
        copyBtn.Padding = new Thickness(10, 4, 10, 4);
        copyBtn.FontSize = 11;
        copyBtn.Click += (_, _) =>
        {
            try
            {
                Clipboard.SetText(snippet);
                copyBtn.Content = "Copied";
            }
            catch { }
        };
        DockPanel.SetDock(copyBtn, Dock.Right);
        var hdr = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        hdr.Children.Add(copyBtn);
        hdr.Children.Add(Heading(title, 13.5, 0));

        return Card(new StackPanel
        {
            Children = { hdr, Muted(caption), box }
        });
    }

    private static void AddActionButton(WrapPanel wrap, string text, Action action)
    {
        var btn = MakeButton(text, primary: false);
        btn.Margin = new Thickness(0, 0, 8, 8);
        btn.Click += (_, _) => action();
        wrap.Children.Add(btn);
    }

    private static void OpenTarget(string target)
    {
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Developer Console");
        }
    }

    private static TextBox DarkInput(string value, string tooltip) => new()
    {
        Text = value,
        ToolTip = tooltip,
        Padding = new Thickness(10, 6, 10, 6),
        Background = Solid("#1A1A22"),
        Foreground = Solid("#F2F2F7"),
        BorderBrush = Solid("#2E2E3A")
    };

    private static Border KpiTile(string title, string value) => Card(new StackPanel
    {
        Children =
        {
            new TextBlock { Text = title, FontSize = 11, Foreground = Solid("#9A9AA6"), Margin = new Thickness(0, 0, 0, 4) },
            new TextBlock { Text = value, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = Solid("#F8FAFC"), TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = value }
        }
    });

    private static TextBlock Heading(string text, double size, double bottom) => new()
    {
        Text = text,
        FontSize = size,
        FontWeight = FontWeights.SemiBold,
        Foreground = Solid("#F8FAFC"),
        Margin = new Thickness(0, 0, 0, bottom)
    };

    private static TextBlock Muted(string text) => new()
    {
        Text = text,
        FontSize = 11.5,
        Foreground = Solid("#9A9AA6"),
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 0, 0, 8)
    };

    private static TextBlock Label(string text) => new()
    {
        Text = text,
        FontSize = 11.5,
        Foreground = Solid("#A8A8B3"),
        Margin = new Thickness(0, 0, 0, 4)
    };

    private static Border Card(UIElement child) => new()
    {
        Background = Solid("#181920"),
        BorderBrush = Solid("#2A2B36"),
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(12),
        Padding = new Thickness(14),
        Margin = new Thickness(0, 0, 0, 12),
        Child = child
    };

    private static Button MakeButton(string text, bool primary = false) => new()
    {
        Content = text,
        Padding = new Thickness(13, 6, 13, 6),
        Background = Solid(primary ? "#0A84FF" : "#242530"),
        Foreground = Solid("#F8FAFC"),
        BorderBrush = Solid(primary ? "#3B9CFF" : "#363848"),
        BorderThickness = new Thickness(1),
        FontWeight = primary ? FontWeights.SemiBold : FontWeights.Normal,
        Cursor = Cursors.Hand
    };

    private static Button WithMargin(Button b) { b.Margin = new Thickness(0, 0, 8, 6); return b; }
    private static SolidColorBrush Solid(string hex) => new((Color)ColorConverter.ConvertFromString(hex));
}

using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LiveTranslatorOverlay.Core.Profiles;

namespace LiveTranslatorOverlay.Core
{
    public static class UiAssets
    {
        private static readonly Lazy<ImageSource?> _appIcon = new(() => LoadPackImage("Assets/Brand/app-icon.ico"));
        private static readonly Lazy<ImageSource?> _logoMark = new(() => LoadPackImage("Assets/Brand/logo-mark.png"));

        public static ImageSource? AppIcon => _appIcon.Value;
        public static ImageSource? LogoMark => _logoMark.Value;

        public static System.Windows.Controls.Image? CreateLogoControl(double size)
        {
            if (LogoMark is not { } source) return null;
            return new System.Windows.Controls.Image
            {
                Source = source,
                Width = size,
                Height = size,
                Stretch = Stretch.UniformToFill,
                SnapsToDevicePixels = true
            };
        }

        public static ImageSource? LoadBuiltInAvatar(string fileName)
        {
            string safe = string.IsNullOrWhiteSpace(fileName) ? "avatar-balanced.png" : Path.GetFileName(fileName);
            return LoadPackImage($"Assets/Avatars/{safe}") ?? LoadPackImage("Assets/Avatars/avatar-balanced.png");
        }

        public static ImageSource? LoadCharacterAvatar(string? fileName)
        {
            string safe = string.IsNullOrWhiteSpace(fileName) ? "char-kitsune.png" : Path.GetFileName(fileName);
            return LoadPackImage($"Assets/Characters/{safe}") ?? LoadPackImage("Assets/Characters/char-kitsune.png");
        }

        public static ImageSource? LoadBadgeEmblem(string? fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName)) return null;
            string safe = Path.GetFileName(fileName);
            return LoadPackImage($"Assets/Badges/{safe}");
        }

        public static ImageSource? LoadProfileAvatar(UserProfile? profile)
        {
            if (profile != null && profile.AvatarKind is "custom" or "google")
            {
                string? localPath = ProfileManager.ResolveAvatarFilePath(profile);
                if (!string.IsNullOrEmpty(localPath))
                {
                    var localImg = LoadDiskImage(localPath);
                    if (localImg != null) return localImg;
                }
            }
            if (profile?.Avatar is { CharacterId: "mix" } avatar)
                return PortraitArt.Draw(avatar.Parts);
            return LoadCharacterAvatar(AvatarCatalog.GetCharacterAssetFile(profile?.Avatar?.CharacterId));
        }

        public static ImageSource? LoadAvatarFileFromAvatarsDir(string? fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName)) return null;
            string candidate = Path.Combine(ProfileManager.GetAvatarsDirectory(), Path.GetFileName(fileName));
            return File.Exists(candidate) ? LoadDiskImage(candidate) : null;
        }

        public static Color ParseHexColor(string? hex, Color fallback)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(hex))
                {
                    object? parsed = ColorConverter.ConvertFromString(UserProfile.NormalizeHex(hex, ""));
                    if (parsed is Color c) return c;
                }
            }
            catch { }
            return fallback;
        }

        public static Color ParseHexWithOpacity(string? hex, double opacity, Color fallbackBase)
        {
            var baseColor = ParseHexColor(hex, fallbackBase);
            byte alpha = (byte)Math.Clamp(Math.Round(opacity * 255.0), 30, 255);
            return Color.FromArgb(alpha, baseColor.R, baseColor.G, baseColor.B);
        }

        public static void ApplyAccentColor(ResourceDictionary resources, string? hex)
        {
            Color c = ParseHexColor(hex, Color.FromRgb(0x0A, 0x84, 0xFF));
            // Keep accent readable on buttons by brightening ultra-light/white accents subtly only for hover/pressed
            Color hover = AdjustBrightness(c, 1.16);
            Color pressed = AdjustBrightness(c, 0.84);
            Color soft = Color.FromArgb(0x28, c.R, c.G, c.B);
            Color border = Color.FromArgb(0x66, c.R, c.G, c.B);

            resources["AccentColor"] = c;
            resources["AccentBrush"] = new SolidColorBrush(c);
            resources["AccentHoverBrush"] = new SolidColorBrush(hover);
            resources["AccentPressedBrush"] = new SolidColorBrush(pressed);
            resources["AccentSoftBrush"] = new SolidColorBrush(soft);
            resources["AccentBorderBrush"] = new SolidColorBrush(border);

            double luminance = (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255.0;
            resources["AccentButtonForegroundBrush"] = new SolidColorBrush(luminance > 0.65 ? Color.FromRgb(0x09, 0x09, 0x0B) : Colors.White);
        }

        public static void ApplyGlobalAccent(string? hex)
        {
            if (Application.Current?.Resources != null)
                ApplyAccentColor(Application.Current.Resources, hex);
            if (Application.Current?.Windows != null)
            {
                foreach (Window win in Application.Current.Windows)
                {
                    if (win?.Resources != null)
                        ApplyAccentColor(win.Resources, hex);
                }
            }
        }

        private static Color AdjustBrightness(Color c, double factor)
        {
            byte r = (byte)Math.Clamp(Math.Round(c.R * factor), 0, 255);
            byte g = (byte)Math.Clamp(Math.Round(c.G * factor), 0, 255);
            byte b = (byte)Math.Clamp(Math.Round(c.B * factor), 0, 255);
            return Color.FromRgb(r, g, b);
        }

        private static ImageSource? LoadPackImage(string relativePath)
        {
            try
            {
                var uri = new Uri($"pack://application:,,,/LiveTranslatorOverlay;component/{relativePath}", UriKind.Absolute);
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = uri;
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch
            {
                return null;
            }
        }

        private static ImageSource? LoadDiskImage(string path)
        {
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = new Uri(path, UriKind.Absolute);
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch
            {
                return null;
            }
        }
    }
}

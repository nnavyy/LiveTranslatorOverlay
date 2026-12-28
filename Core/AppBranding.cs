using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace LiveTranslatorOverlay.Core;

public static class AppBranding
{
    public static ImageSource? LoadWindowIcon() => UiAssets.AppIcon;

    public static ImageSource? LoadLogoImage() => UiAssets.LogoMark;

    public static Image? CreateLogoControl(double size) => UiAssets.CreateLogoControl(size);
}

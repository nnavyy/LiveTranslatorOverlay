using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using LiveTranslatorOverlay.Core;
using LiveTranslatorOverlay.Core.Localization;
using LiveTranslatorOverlay.Core.Profiles;

namespace LiveTranslatorOverlay;

public partial class ProfileStudioWindow
{
    private string _portraitTab = "Looks";

    private void ShowPortraitEditor(bool editing)
    {
        PortraitTabs.Visibility = editing ? Visibility.Visible : Visibility.Collapsed;
        PortraitRow.HorizontalAlignment = editing ? HorizontalAlignment.Center : HorizontalAlignment.Stretch;
        PortraitRow.Margin = new Thickness(17, editing ? -103 : -60, 17, 0);
        PortraitPencil.Visibility = editing ? Visibility.Collapsed : Visibility.Visible;
        double size = editing ? 182 : 112;
        if (AvatarPreviewHost.Width != size)
        {
            AvatarPreviewHost.Width = AvatarPreviewHost.Height = size;
            AvatarPreviewHost.Content = PublicAvatarRenderer.BuildAvatar(_working, size);
        }
    }

    private void RenderPortraitOptions()
    {
        var loc = LocalizationManager.Instance;
        LblPrimaryOptions.Text = loc.Get("PortraitBuilder");
        PortraitTabs.Children.Clear();
        foreach (var key in new[] { "Looks", "Head", "Mood", "Hats", "Glasses", "Outfit", "Classic" })
        {
            var tab = new Button
            {
                Style = (Style)FindResource("StudioButton"), Tag = key,
                Content = loc.Get("Portrait" + key), Padding = new Thickness(10, 6, 10, 6),
                Margin = new Thickness(2, 0, 2, 5), FontSize = 12.5
            };
            if (key == _portraitTab)
            {
                tab.Background = Brushes.White;
                tab.Foreground = new SolidColorBrush(Color.FromRgb(25, 28, 35));
                System.Windows.Automation.AutomationProperties.SetItemStatus(tab, "Selected");
            }
            tab.Click += (_, _) =>
            {
                _portraitTab = key;
                RenderActivePartControls();
                PortraitTabs.Children.OfType<Button>().First(b => Equals(b.Tag, key)).Focus();
            };
            PortraitTabs.Children.Add(tab);
        }

        var avatar = _working.Avatar;
        var parts = avatar.Parts;
        bool classic = _portraitTab == "Classic";
        bool illustrated = _working.AvatarKind == "illustrated";
        void Option(AvatarOption item, Portrait next)
        {
            var id = classic ? item.Id : "mix";
            // Expose the expression in the picker even when sunglasses hide the eyes on the card.
            var visible = _portraitTab == "Mood" && next.Glasses == "sun" ? next with { Glasses = "none" } : next;
            var art = classic ? UiAssets.LoadCharacterAvatar(AvatarCatalog.GetCharacterAssetFile(id)) : PortraitArt.Draw(visible);
            var preview = new Image { Source = art, Width = 100, Height = 100, Stretch = Stretch.Uniform };
            bool selected = illustrated && avatar.CharacterId == id && (classic || parts == next);
            var tile = OptionTile(preview, item.Label, selected);
            tile.Tag = item.Id;
            tile.Click += (_, _) =>
            {
                ApplyPortrait(next, id);
                PanelPrimaryOptions.Children.OfType<Button>().First(b => Equals(b.Tag, item.Id)).Focus();
            };
            PanelPrimaryOptions.Children.Add(tile);
        }

        switch (_portraitTab)
        {
            case "Looks":
                foreach (var look in Portrait.Looks) Option(look.Option, look.Value);
                break;
            case "Head":
                foreach (var item in Portrait.Heads) Option(item, parts with { Head = item.Id });
                break;
            case "Mood":
                foreach (var item in Portrait.Moods) Option(item, parts with { Mood = item.Id });
                break;
            case "Hats":
                foreach (var item in Portrait.Hats) Option(item, parts with { Hat = item.Id });
                break;
            case "Glasses":
                foreach (var item in Portrait.Eyewear) Option(item, parts with { Glasses = item.Id });
                break;
            case "Outfit":
                foreach (var item in Portrait.Outfits) Option(item, parts with { Outfit = item.Id });
                break;
            case "Classic":
                foreach (var item in AvatarCatalog.Characters) Option(item, parts);
                break;
        }

        if (_portraitTab is "Head" or "Outfit" || (_portraitTab == "Hats" && parts.Hat != "none"))
        {
            var (label, colors, value) = _portraitTab switch
            {
                "Head" => ("PortraitFur", Portrait.Furs, parts.Fur),
                "Hats" => ("PortraitHatColor", Portrait.Dyes, parts.HatColor),
                _ => ("PortraitDye", Portrait.Dyes, parts.Dye)
            };
            SectionPrimaryColors.Visibility = Visibility.Visible;
            LblPrimaryColor.Text = loc.Get(label);
            RenderColorSwatches(colors, value, hex => ApplyPortrait(_portraitTab switch
            {
                "Head" => parts with { Fur = hex },
                "Hats" => parts with { HatColor = hex },
                _ => parts with { Dye = hex }
            }));
        }
    }

    private void ApplyPortrait(Portrait parts, string id = "mix")
    {
        _working.Avatar.Parts = parts;
        _working.Avatar.CharacterId = id;
        if (RbSourceBuilder.IsChecked != true)
        {
            RbSourceBuilder.IsChecked = true; // AvatarSource_Checked refreshes the preview.
            return;
        }
        _working.AvatarKind = "illustrated";
        RefreshPreview();
        RenderActivePartControls();
    }
}

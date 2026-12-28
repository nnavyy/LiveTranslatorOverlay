using System;
using System.Collections.Generic;
using System.Linq;

namespace LiveTranslatorOverlay.Core.Profiles
{
    public sealed record AvatarOption(string Id, string Label);

    /// <summary>
    /// Modular Discord/Reddit-style public profile look configuration (pure .NET, no WPF types).
    /// Controls illustrated character choice, decorative profile card banner, frame decoration, and corner flair.
    /// </summary>
    public sealed class AvatarComposition
    {
        public string CharacterId { get; set; } = "mix";
        public Portrait Parts { get; set; } = new();
        public string BannerStyle { get; set; } = "aurora";
        public string BannerColorHex { get; set; } = "#1E293B";
        public string FrameStyle { get; set; } = "neon";
        public string AccentColorHex { get; set; } = "#38BDF8";
        public string FlairStyle { get; set; } = "sparkles";

        public AvatarComposition Clone() => new()
        {
            CharacterId = CharacterId,
            Parts = Parts,
            BannerStyle = BannerStyle,
            BannerColorHex = BannerColorHex,
            FrameStyle = FrameStyle,
            AccentColorHex = AccentColorHex,
            FlairStyle = FlairStyle
        };

        public void Normalize()
        {
            if (CharacterId != "mix") CharacterId = NormalizeChoice(CharacterId, AvatarCatalog.Characters, "kitsune");
            Parts = (Parts ?? new Portrait()).Normalized();
            BannerStyle = NormalizeChoice(BannerStyle, AvatarCatalog.Banners, "aurora");
            BannerColorHex = UserProfile.NormalizeHex(BannerColorHex, "#1E293B");
            FrameStyle = NormalizeChoice(FrameStyle, AvatarCatalog.Frames, "neon");
            AccentColorHex = UserProfile.NormalizeHex(AccentColorHex, "#38BDF8");
            FlairStyle = NormalizeChoice(FlairStyle, AvatarCatalog.Flairs, "none");
        }

        public static AvatarComposition Randomize(Random? rng = null)
        {
            rng ??= Random.Shared;
            static string PickOption(IReadOnlyList<AvatarOption> list, Random r) => list[r.Next(list.Count)].Id;
            static string PickHex(IReadOnlyList<string> list, Random r) => list[r.Next(list.Count)];

            var comp = new AvatarComposition
            {
                CharacterId = PickOption(AvatarCatalog.Characters, rng),
                BannerStyle = PickOption(AvatarCatalog.Banners, rng),
                BannerColorHex = PickHex(AvatarCatalog.BannerSwatches, rng),
                FrameStyle = PickOption(AvatarCatalog.Frames, rng),
                AccentColorHex = PickHex(AvatarCatalog.AccentSwatches, rng),
                FlairStyle = PickOption(AvatarCatalog.Flairs, rng)
            };
            comp.Normalize();
            return comp;
        }

        public string ToCompactSpec()
        {
            var c = Clone();
            c.Normalize();
            string spec = string.Join("|",
                c.CharacterId,
                c.BannerStyle,
                c.BannerColorHex,
                c.FrameStyle,
                c.AccentColorHex,
                c.FlairStyle);
            return c.CharacterId == "mix" || c.Parts != new Portrait() ? spec + "|" + c.Parts.Encode() : spec;
        }

        public static bool TryParseSpec(string? spec, out AvatarComposition result)
        {
            result = new AvatarComposition();
            if (string.IsNullOrWhiteSpace(spec))
                return false;

            string[] parts = spec.Trim().Split('|');
            if (parts.Length >= 11)
            {
                // Backward compatibility for legacy 11-token blob specs:
                // BackdropStyle|BackdropColorHex|FrameStyle|AccentColorHex|BaseShape|...|AccessoryStyle
                result = new AvatarComposition
                {
                    BannerStyle = MapLegacyBackdrop(parts[0]),
                    BannerColorHex = parts[1],
                    FrameStyle = parts[2],
                    AccentColorHex = parts[3],
                    CharacterId = MapLegacyBaseShape(parts[4]),
                    FlairStyle = MapLegacyAccessory(parts[10])
                };
                result.Normalize();
                return true;
            }

            if (parts.Length < 6)
                return false;

            result = new AvatarComposition
            {
                CharacterId = parts[0],
                Parts = parts.Length >= 7 ? Portrait.Decode(parts[6]) : new(),
                BannerStyle = parts[1],
                BannerColorHex = parts[2],
                FrameStyle = parts[3],
                AccentColorHex = parts[4],
                FlairStyle = parts[5]
            };
            result.Normalize();
            return true;
        }

        public static AvatarComposition ForLegacyTemplate(string? templateId) =>
            (templateId ?? "").Trim().ToLowerInvariant() switch
            {
                "gaming" => new AvatarComposition
                {
                    CharacterId = "pilot",
                    BannerStyle = "cybergrid",
                    BannerColorHex = "#0F172A",
                    FrameStyle = "hex",
                    AccentColorHex = "#38BDF8",
                    FlairStyle = "headphones"
                },
                "meeting" => new AvatarComposition
                {
                    CharacterId = "owl",
                    BannerStyle = "obsidian",
                    BannerColorHex = "#1C1917",
                    FrameStyle = "ring",
                    AccentColorHex = "#F59E0B",
                    FlairStyle = "sparkles"
                },
                "cinema" => new AvatarComposition
                {
                    CharacterId = "mage",
                    BannerStyle = "nebula",
                    BannerColorHex = "#27172F",
                    FrameStyle = "double",
                    AccentColorHex = "#FACC15",
                    FlairStyle = "moon"
                },
                "contrast" => new AvatarComposition
                {
                    CharacterId = "ronin",
                    BannerStyle = "aurora",
                    BannerColorHex = "#064E3B",
                    FrameStyle = "crest",
                    AccentColorHex = "#2DD4BF",
                    FlairStyle = "star"
                },
                _ => new AvatarComposition()
            };

        private static string MapLegacyBackdrop(string raw) => (raw ?? "").Trim().ToLowerInvariant() switch
        {
            "grid" => "cybergrid",
            "sunset" => "sakura",
            "radial" => "golden",
            "ocean" => "ocean",
            "solid" => "obsidian",
            "stars" => "emerald",
            "nebula" => "nebula",
            _ => "aurora"
        };

        private static string MapLegacyBaseShape(string raw) => (raw ?? "").Trim().ToLowerInvariant() switch
        {
            "cat" => "cat",
            "owl" => "owl",
            "visor" => "pilot",
            "hood" => "ronin",
            "minimal" => "mage",
            _ => "kitsune"
        };

        private static string MapLegacyAccessory(string raw) => (raw ?? "").Trim().ToLowerInvariant() switch
        {
            "bubble" => "bubble",
            "mic" => "headphones",
            "spark" => "sparkles",
            "coffee" => "moon",
            "controller" => "star",
            _ => "sparkles"
        };

        private static string NormalizeChoice(string? candidate, IReadOnlyList<AvatarOption> options, string fallback)
        {
            string clean = (candidate ?? "").Trim().ToLowerInvariant();
            var match = options.FirstOrDefault(o => string.Equals(o.Id, clean, StringComparison.OrdinalIgnoreCase));
            return match != null ? match.Id : fallback;
        }
    }

    public static class AvatarCatalog
    {
        public static readonly IReadOnlyList<AvatarOption> Characters = new[]
        {
            new AvatarOption("kitsune", "Kitsune"),
            new AvatarOption("cat", "Cat"),
            new AvatarOption("owl", "Owl"),
            new AvatarOption("shiba", "Shiba"),
            new AvatarOption("ronin", "Ronin"),
            new AvatarOption("panda", "Panda"),
            new AvatarOption("pilot", "Pilot"),
            new AvatarOption("mage", "Mage")
        };

        public static readonly IReadOnlyList<AvatarOption> Banners = new[]
        {
            new AvatarOption("aurora", "Aurora"),
            new AvatarOption("cybergrid", "Cyber Grid"),
            new AvatarOption("sakura", "Sakura"),
            new AvatarOption("golden", "Golden Hour"),
            new AvatarOption("ocean", "Deep Ocean"),
            new AvatarOption("obsidian", "Obsidian"),
            new AvatarOption("emerald", "Emerald"),
            new AvatarOption("nebula", "Nebula")
        };

        public static readonly IReadOnlyList<AvatarOption> Frames = new[]
        {
            new AvatarOption("neon", "Neon Glow"),
            new AvatarOption("ring", "Clean Ring"),
            new AvatarOption("hex", "Hexagonal"),
            new AvatarOption("laurel", "Laurel Wreath"),
            new AvatarOption("prismatic", "Prismatic"),
            new AvatarOption("crest", "Diamond Crest"),
            new AvatarOption("double", "Double Halo"),
            new AvatarOption("none", "Minimal")
        };

        public static readonly IReadOnlyList<AvatarOption> Flairs = new[]
        {
            new AvatarOption("sparkles", "Sparkles"),
            new AvatarOption("bubble", "Chat Tag"),
            new AvatarOption("crown", "Royal Crown"),
            new AvatarOption("headphones", "Audio Pulse"),
            new AvatarOption("star", "Star Crest"),
            new AvatarOption("wave", "Voice Wave"),
            new AvatarOption("moon", "Crescent"),
            new AvatarOption("none", "None")
        };

        public static readonly IReadOnlyList<string> BannerSwatches = new[]
        {
            "#1E293B", "#0F172A", "#1E1B4B", "#064E3B", "#4C1D95", "#3F1D2B", "#1C1917", "#18181B"
        };

        public static readonly IReadOnlyList<string> AccentSwatches = new[]
        {
            "#38BDF8", "#0A84FF", "#34D399", "#F59E0B", "#A855F7", "#FB7185", "#FACC15", "#E2E8F0"
        };

        public static string GetCharacterAssetFile(string? characterId)
        {
            string clean = (characterId ?? "").Trim().ToLowerInvariant();
            bool known = Characters.Any(c => string.Equals(c.Id, clean, StringComparison.OrdinalIgnoreCase));
            return $"char-{(known ? clean : "kitsune")}.png";
        }
    }
}

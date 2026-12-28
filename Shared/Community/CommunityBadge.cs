namespace LiveTranslatorOverlay.Core;

public enum BadgeCategory { Support, Usage }

public sealed record CommunityBadge(
    string Id,
    string Name,
    string TierTag,
    string Description,
    BadgeCategory Category,
    string Color,
    string AccentFill,
    string Body,
    string Detail)
{
    public static readonly CommunityBadge Insider = new(
        "Insider",
        "Lifetime Insider",
        "US$100 License",
        "Verified US$100 Lifetime Insider supporter with early Beta access.",
        BadgeCategory.Support,
        "#C084FC",
        "#2A1B47",
        "M14,1 L24,5 L27,14 L24,23 L14,27 L4,23 L1,14 L4,5 Z",
        "M14,5 L16.8,11.2 L23,14 L16.8,16.8 L14,23 L11.2,16.8 L5,14 L11.2,11.2 Z");

    public static readonly CommunityBadge Supporter = new(
        "Supporter",
        "Lifetime Supporter",
        "US$19.99 License",
        "Verified US$19.99 Lifetime Supporter backing ongoing development.",
        BadgeCategory.Support,
        "#34D399",
        "#0E2E26",
        "M14,2 L24,6 V13 C24,19.4 19.6,24.4 14,26 C8.4,24.4 4,19.4 4,13 V6 Z",
        "M14,21.2 L9.5,16.9 C7.2,14.5 10.9,11.5 14,14.5 C17.1,11.5 20.8,14.5 18.5,16.9 Z");

    public static readonly CommunityBadge Donor = new(
        "Donor",
        "Donor",
        "Any US$ Donation",
        "Voluntary supporter who contributed a custom donation of any amount.",
        BadgeCategory.Support,
        "#38BDF8",
        "#0E2638",
        "M14,2 L25,14 L14,26 L3,14 Z",
        "M14,19 L10.6,15.6 C8.9,13.8 11.7,11.4 14,13.6 C16.3,11.4 19.1,13.8 17.4,15.6 Z");

    public static readonly CommunityBadge TopTranslator = new(
        "Top Translator",
        "Top Translator",
        "#1 Longest Active",
        "Current #1 leader in active translation hours.",
        BadgeCategory.Usage,
        "#FACC15",
        "#33290B",
        "M8,5 H20 V11 C20,14.6 17.3,17.5 14,17.5 C10.7,17.5 8,14.6 8,11 Z M8,7 H5 V10 C5,12 6.3,13.4 8,13.7 M20,7 H23 V10 C23,12 21.7,13.4 20,13.7 M14,17.5 V22 M9.5,24 H18.5",
        "M10,3 L12,5.5 L14,2.5 L16,5.5 L18,3");

    public static readonly CommunityBadge Legend = new(
        "Legend",
        "Legend",
        "200h+ Active",
        "Accumulated 200+ hours of verified active translation.",
        BadgeCategory.Usage,
        "#FB7185",
        "#36121C",
        "M14,2 L17.6,9.2 L25.5,10.3 L19.8,15.9 L21.1,23.8 L14,20.1 L6.9,23.8 L8.2,15.9 L2.5,10.3 L10.4,9.2 Z",
        "M14,8 L16.2,12.8 L21,14 L16.2,15.2 L14,20 L11.8,15.2 L7,14 L11.8,12.8 Z");

    public static readonly CommunityBadge Veteran = new(
        "Veteran",
        "Veteran",
        "50h+ Active",
        "Accumulated 50+ hours of verified active translation.",
        BadgeCategory.Usage,
        "#F59E0B",
        "#33200B",
        "M14,2 L24.4,8 V20 L14,26 L3.6,20 V8 Z",
        "M8.5,11.5 L14,7.5 L19.5,11.5 M8.5,16 L14,12 L19.5,16 M8.5,20.5 L14,16.5 L19.5,20.5");

    public static readonly CommunityBadge Dedicated = new(
        "Dedicated",
        "Dedicated",
        "10h+ Active",
        "Accumulated 10+ hours of verified active translation.",
        BadgeCategory.Usage,
        "#2DD4BF",
        "#0D2D2B",
        "M14,2.5 L23.5,6.5 V13.5 C23.5,19.3 19.3,23.9 14,25.5 C8.7,23.9 4.5,19.3 4.5,13.5 V6.5 Z",
        "M9,12.5 L14,8.5 L19,12.5 M9,17.5 L14,13.5 L19,17.5");

    public static readonly CommunityBadge ActiveTranslator = new(
        "Active Translator",
        "Active Translator",
        "1h+ Active",
        "Accumulated 1+ hour of verified active translation.",
        BadgeCategory.Usage,
        "#60A5FA",
        "#11233B",
        "M14,2.5 A11.5,11.5 0 1,1 13.99,2.5 Z",
        "M8,16 V12 M12,19 V9 M16,18 V10 M20,15 V13");

    public static IReadOnlyList<CommunityBadge> SupportBadges { get; } =
        Array.AsReadOnly([Donor, Supporter, Insider]);

    public static IReadOnlyList<CommunityBadge> UsageBadges { get; } =
        Array.AsReadOnly([ActiveTranslator, Dedicated, Veteran, Legend, TopTranslator]);

    public static IReadOnlyList<CommunityBadge> All { get; } =
        Array.AsReadOnly([Insider, Supporter, Donor, TopTranslator, Legend, Veteran, Dedicated, ActiveTranslator]);

    public static string GetAssetFile(string? badgeId) => (badgeId ?? "").Trim().ToLowerInvariant() switch
    {
        "insider" or "lifetime insider" => "badge-insider.png",
        "supporter" or "lifetime supporter" => "badge-supporter.png",
        "donor" => "badge-donor.png",
        "top translator" => "badge-top-translator.png",
        "legend" => "badge-legend.png",
        "veteran" => "badge-veteran.png",
        "dedicated" => "badge-dedicated.png",
        "active translator" => "badge-active.png",
        _ => "badge-donor.png"
    };

    public string AssetFile => GetAssetFile(Id);

    public static CommunityBadge? ForOffer(string? offerId) => (offerId ?? "").Trim().ToLowerInvariant() switch
    {
        "insider" => Insider,
        "supporter" => Supporter,
        "donation" or "donor" => Donor,
        _ => null
    };

    public static IReadOnlyList<(CommunityBadge Badge, long Seconds)> Milestones { get; } =
        Array.AsReadOnly(new (CommunityBadge, long)[] {
            (ActiveTranslator, 3600), (Dedicated, 36000), (Veteran, 180000), (Legend, 720000)
        });

    public static CommunityBadge? ForActiveSeconds(long activeSeconds) =>
        Milestones.LastOrDefault(m => activeSeconds >= m.Seconds).Badge;

    public static (CommunityBadge? NextBadge, long TargetSeconds) NextUsageMilestone(long activeSeconds)
    {
        foreach (var m in Milestones)
            if (activeSeconds < m.Seconds) return m;
        return (null, Milestones[^1].Seconds);
    }

    public static string[] ResolveIds(
        string? activeTier,
        long totalDonatedCents,
        bool hasDonationEntry,
        long activeSeconds,
        bool isTopTranslator)
    {
        var ids = new List<string>(5);
        string tier = (activeTier ?? "").Trim().ToLowerInvariant();
        if (tier == "insider")
            ids.Add(Insider.Id);
        if (tier == "supporter")
            ids.Add(Supporter.Id);
        if (hasDonationEntry || (totalDonatedCents > 0 && tier is not ("insider" or "supporter")))
            ids.Add(Donor.Id);

        if (isTopTranslator && activeSeconds > 0)
            ids.Add(TopTranslator.Id);

        if (ForActiveSeconds(activeSeconds) is { } milestone)
            ids.Add(milestone.Id);

        return ids.ToArray();
    }

    public static IEnumerable<CommunityBadge> For(CommunityRank entry)
    {
        if (entry?.Medals is not { Length: > 0 })
            yield break;

        foreach (var badge in All)
        {
            if (entry.Medals.Any(m =>
                    string.Equals(m, badge.Id, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(m, badge.Name, StringComparison.OrdinalIgnoreCase)))
            {
                yield return badge;
            }
        }
    }
}

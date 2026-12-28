namespace LiveTranslatorOverlay.Core;

// Local presentation only. The server and older clients still recognize the
// original medal IDs. A first star always follows the existing unlock time.
internal static class TranslationLevels
{
    internal sealed record Goal(CommunityBadge Badge, int Stars, long Seconds)
    {
        public string Name => $"{Badge.Name} · {Stars} {(Stars == 1 ? "star" : "stars")}";
    }

    internal static readonly IReadOnlyList<Goal> Goals = CommunityBadge.Milestones
        .SelectMany(m =>
        {
            var (second, third) = m.Badge.Id switch
            {
                "Active Translator" => (3, 6),
                "Dedicated" => (20, 35),
                "Veteran" => (100, 150),
                "Legend" => (350, 500),
                _ => throw new ArgumentOutOfRangeException(nameof(m.Badge))
            };
            return new[] { new Goal(m.Badge, 1, m.Seconds),
                new Goal(m.Badge, 2, second * 3600L), new Goal(m.Badge, 3, third * 3600L) };
        }).ToArray();

    internal static (int Level, Goal? Next, double Progress) At(long seconds)
    {
        int level = 0;
        long start = 0;
        foreach (var goal in Goals)
        {
            if (seconds < goal.Seconds)
                return (level, goal, (double)(Math.Max(0, seconds) - start) / (goal.Seconds - start));
            start = goal.Seconds;
            level++;
        }
        return (level, null, 1);
    }

    internal static string Duration(long seconds)
    {
        if (seconds is > 0 and < 60) return "Under 1 min";
        long minutes = seconds / 60;
        if (minutes < 60) return $"{minutes} min";
        return minutes % 60 == 0 ? $"{minutes / 60} h" : $"{minutes / 60} h {minutes % 60} min";
    }
}

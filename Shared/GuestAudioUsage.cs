using System.Globalization;
using System.Text;

namespace LiveTranslatorOverlay.Core;

// Call on the UI thread. Supports both legacy capture-interval mode (MacApp/RegressionChecks)
// and bounded non-AFK translation activity leases opened by genuine non-empty translations.
public sealed class GuestAudioUsage
{
    public static readonly TimeSpan CheckpointInterval = TimeSpan.FromSeconds(15);
    public static readonly TimeSpan DefaultActiveWindow = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan MaximumGap = TimeSpan.FromSeconds(20);
    private const int MaxConsecutiveDuplicateTexts = 3;

    private readonly string _dataDirectory;
    private readonly TimeProvider _time;
    private readonly TimeSpan _activeWindow;
    private readonly string _path;

    private long _lastTimestamp;
    private DateTimeOffset _lastUtc;
    private long _lastActivityTimestamp;
    private bool _hasActivity;
    private bool _requireActiveLease;
    private string _lastNormalizedActivity = "";
    private int _consecutiveDuplicateCount;
    private TimeSpan? _total;

    public bool IsRunning { get; private set; }
    public bool IsActivelyCounting { get; private set; }
    public bool IsIdleAfk => IsRunning && !IsActivelyCounting;

    public TimeSpan CurrentTotal => _total ??= Read();

    public GuestAudioUsage(string dataDirectory, TimeProvider? timeProvider = null, TimeSpan? activeWindow = null)
    {
        _dataDirectory = dataDirectory;
        _time = timeProvider ?? TimeProvider.System;
        _requireActiveLease = activeWindow.HasValue;
        _activeWindow = activeWindow is { } window && window > TimeSpan.Zero ? window : DefaultActiveWindow;
        _path = Path.Combine(dataDirectory, "guest-audio-usage.txt");
    }

    public readonly record struct UsageCheckpointResult(
        TimeSpan Total,
        TimeSpan Added,
        DateTimeOffset SegmentStartUtc,
        DateTimeOffset SegmentEndUtc)
    {
        public bool HasValidSegment => Added > TimeSpan.Zero && SegmentEndUtc > SegmentStartUtc;
    }

    public void Start()
    {
        if (IsRunning) return;
        long now = _time.GetTimestamp();
        _lastTimestamp = now;
        _lastUtc = _time.GetUtcNow();
        _lastActivityTimestamp = now;
        _hasActivity = false;
        IsRunning = true;
        IsActivelyCounting = false;
    }

    /// <summary>
    /// Opens or renews the active non-AFK counting lease after genuine translation output.
    /// Rejects blank text, error placeholders, and repeated looping lines (>= 3 identical outputs in a row).
    /// </summary>
    public bool RecordTranslationActivity(string? sourceText, string? translatedText)
    {
        _requireActiveLease = true;
        if (!IsValidActivityText(sourceText, translatedText))
            return false;

        string normalized = NormalizeActivityKey(sourceText, translatedText);
        if (string.Equals(normalized, _lastNormalizedActivity, StringComparison.Ordinal))
        {
            _consecutiveDuplicateCount++;
            if (_consecutiveDuplicateCount >= MaxConsecutiveDuplicateTexts)
                return false;
        }
        else
        {
            _lastNormalizedActivity = normalized;
            _consecutiveDuplicateCount = 1;
        }

        long now = _time.GetTimestamp();
        _lastActivityTimestamp = now;
        _hasActivity = true;

        if (IsRunning && !IsActivelyCounting)
        {
            // Discard prior idle wait so waking up never credits idle wall-clock duration.
            _lastTimestamp = now;
            _lastUtc = _time.GetUtcNow();
            IsActivelyCounting = true;
        }
        return true;
    }

    public TimeSpan Checkpoint()
    {
        if (_requireActiveLease)
            return CheckpointWithInterval().Total;

        _total ??= Read();
        if (!IsRunning) return _total.Value;
        long now = _time.GetTimestamp();
        var elapsed = _time.GetElapsedTime(_lastTimestamp, now);
        _lastTimestamp = now;
        if (elapsed > TimeSpan.Zero && elapsed <= MaximumGap && _total.Value <= TimeSpan.MaxValue - elapsed)
        {
            _total += elapsed;
            Save(_total.Value);
        }
        return _total.Value;
    }

    public UsageCheckpointResult CheckpointWithInterval()
    {
        _requireActiveLease = true;
        _total ??= Read();
        DateTimeOffset nowUtc = _time.GetUtcNow();
        if (!IsRunning)
        {
            IsActivelyCounting = false;
            return new UsageCheckpointResult(_total.Value, TimeSpan.Zero, nowUtc, nowUtc);
        }

        long now = _time.GetTimestamp();
        var elapsed = _time.GetElapsedTime(_lastTimestamp, now);
        DateTimeOffset prevUtc = _lastUtc;
        _lastTimestamp = now;
        _lastUtc = nowUtc;

        if (!_hasActivity)
        {
            IsActivelyCounting = false;
            return new UsageCheckpointResult(_total.Value, TimeSpan.Zero, nowUtc, nowUtc);
        }

        var sinceActivity = _time.GetElapsedTime(_lastActivityTimestamp, now);
        TimeSpan credited = TimeSpan.Zero;

        if (sinceActivity <= _activeWindow)
        {
            IsActivelyCounting = true;
            if (elapsed > TimeSpan.Zero && elapsed <= MaximumGap)
                credited = elapsed;
        }
        else
        {
            IsActivelyCounting = false;
            var overIdle = sinceActivity - _activeWindow;
            var activePortion = elapsed - overIdle;
            if (elapsed > TimeSpan.Zero && elapsed <= MaximumGap && activePortion > TimeSpan.Zero && activePortion <= MaximumGap)
                credited = activePortion;
        }

        if (credited > TimeSpan.Zero && _total.Value <= TimeSpan.MaxValue - credited)
        {
            _total += credited;
            Save(_total.Value);
            DateTimeOffset segStart = prevUtc;
            DateTimeOffset segEnd = prevUtc + credited;
            if (segEnd > nowUtc)
            {
                segEnd = nowUtc;
                segStart = segEnd - credited;
            }
            if (segEnd - segStart > MaximumGap)
                segStart = segEnd - MaximumGap;
            return new UsageCheckpointResult(_total.Value, credited, segStart, segEnd);
        }

        return new UsageCheckpointResult(_total.Value, TimeSpan.Zero, nowUtc, nowUtc);
    }

    public TimeSpan Stop()
    {
        var total = Checkpoint();
        IsRunning = false;
        IsActivelyCounting = false;
        _hasActivity = false;
        return total;
    }

    public UsageCheckpointResult StopWithInterval()
    {
        var result = CheckpointWithInterval();
        IsRunning = false;
        IsActivelyCounting = false;
        _hasActivity = false;
        return result;
    }

    public static string Format(TimeSpan duration) => $"{(long)duration.TotalHours:N0} h {duration.Minutes:D2} m";

    internal static bool IsValidActivityText(string? sourceText, string? translatedText)
    {
        string src = (sourceText ?? "").Trim();
        string dst = (translatedText ?? "").Trim();
        if (src.Length == 0 || dst.Length == 0)
            return false;
        if (IsStatusOrErrorText(src) || IsStatusOrErrorText(dst))
            return false;
        return true;
    }

    private static bool IsStatusOrErrorText(string text) =>
        text.StartsWith("[Error:", StringComparison.OrdinalIgnoreCase) ||
        text.StartsWith("[Failed to translate]", StringComparison.OrdinalIgnoreCase) ||
        text.StartsWith("[OCR", StringComparison.OrdinalIgnoreCase) ||
        text.StartsWith("[No text", StringComparison.OrdinalIgnoreCase);

    private static string NormalizeActivityKey(string? sourceText, string? translatedText)
    {
        var sb = new StringBuilder();
        AppendCollapsed(sb, sourceText);
        sb.Append('|');
        AppendCollapsed(sb, translatedText);
        return sb.ToString();
    }

    private static void AppendCollapsed(StringBuilder sb, string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return;
        bool lastSpace = true;
        foreach (char ch in value.Trim())
        {
            if (char.IsWhiteSpace(ch))
            {
                if (!lastSpace)
                {
                    sb.Append(' ');
                    lastSpace = true;
                }
            }
            else
            {
                sb.Append(char.ToLowerInvariant(ch));
                lastSpace = false;
            }
        }
    }

    private TimeSpan Read()
    {
        try
        {
            string text = File.ReadAllText(_path);
            return long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out long ticks)
                ? TimeSpan.FromTicks(ticks) : TimeSpan.Zero;
        }
        catch (IOException) { return TimeSpan.Zero; }
        catch (UnauthorizedAccessException) { return TimeSpan.Zero; }
    }

    private void Save(TimeSpan total)
    {
        string temporary = _path + ".tmp";
        try
        {
            Directory.CreateDirectory(_dataDirectory);
            File.WriteAllText(temporary, total.Ticks.ToString(CultureInfo.InvariantCulture));
            File.Move(temporary, _path, overwrite: true);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

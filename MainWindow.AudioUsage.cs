using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using LiveTranslatorOverlay.Core;
using LiveTranslatorOverlay.Core.Auth;
using LiveTranslatorOverlay.Core.Localization;
using LiveTranslatorOverlay.Core.Profiles;
using Microsoft.Win32;

namespace LiveTranslatorOverlay;

public partial class MainWindow
{
    private readonly GuestAudioUsage _usageClock = new(AppSettings.DataDirectory, activeWindow: GuestAudioUsage.DefaultActiveWindow);
    private readonly CommunityClient _communityClient = new(AppSettings.DataDirectory);
    private DispatcherTimer? _usageCheckpoint;
    private double _pendingProfileUsageSeconds;
    private bool _usageInitialized;
    private bool _usageAudioActive;
    private bool _usageOcrActive;

    private void AudioUsage_Loaded(object sender, RoutedEventArgs e)
    {
        if (TxtAudioUsage != null) TxtAudioUsage.Loaded -= AudioUsage_Loaded;
        InitializeAudioUsage();
    }

    internal void InitializeAudioUsage()
    {
        if (!_usageInitialized)
        {
            _usageInitialized = true;
            SystemEvents.PowerModeChanged += UsagePowerModeChanged;
            Closed += (_, _) => SystemEvents.PowerModeChanged -= UsagePowerModeChanged;
        }
        ShowAudioUsage(_usageClock.CurrentTotal);
    }

    private void StartUsageClock(AudioCaptureService capture)
    {
        capture.CaptureEnded += (_, _) => StopWhenCaptureEnds(capture);
        if (!capture.IsCapturing) { StopWhenCaptureEnds(capture); return; }
        _usageAudioActive = true;
        EnsureUsageTimerRunning();
        ShowAudioUsage(_usageClock.CurrentTotal);
    }

    private void StartOcrUsageClock()
    {
        _usageOcrActive = true;
        EnsureUsageTimerRunning();
        ShowAudioUsage(_usageClock.CurrentTotal);
    }

    private void EnsureUsageTimerRunning()
    {
        _usageClock.Start();
        if (_usageCheckpoint == null)
        {
            _usageCheckpoint = new DispatcherTimer { Interval = GuestAudioUsage.CheckpointInterval };
            _usageCheckpoint.Tick += (_, _) => ProcessUsageCheckpoint(_usageClock.CheckpointWithInterval());
        }
        if (!_usageCheckpoint.IsEnabled)
            _usageCheckpoint.Start();
    }

    private void StopWhenCaptureEnds(AudioCaptureService capture) => Dispatcher.BeginInvoke(new Action(async () =>
    {
        if (_isAudioMode && ReferenceEquals(_audioCaptureService, capture)) await StopAudioModeAsync();
    }));

    private void UsagePowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode != PowerModes.Suspend) return;
        Dispatcher.BeginInvoke(new Action(async () =>
        {
            if (_isAudioMode) await StopAudioModeAsync();
            if (_isLiveMode) _liveOcrCts?.Cancel();
        }));
    }

    private void StopUsageClock()
    {
        _usageAudioActive = false;
        FlushOrStopClockIfIdle();
    }

    private void StopOcrUsageClock()
    {
        _usageOcrActive = false;
        FlushOrStopClockIfIdle();
    }

    private void FlushOrStopClockIfIdle()
    {
        if (_usageAudioActive || _usageOcrActive)
        {
            ProcessUsageCheckpoint(_usageClock.CheckpointWithInterval());
            return;
        }

        _usageCheckpoint?.Stop();
        ProcessUsageCheckpoint(_usageClock.StopWithInterval());
    }

    private void NotifyTranslationActivity(string? sourceText, string? translatedText)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(new Action(() => NotifyTranslationActivity(sourceText, translatedText)));
            return;
        }

        if (_usageClock.RecordTranslationActivity(sourceText, translatedText))
            ShowAudioUsage(_usageClock.CurrentTotal);
    }

    private void ProcessUsageCheckpoint(GuestAudioUsage.UsageCheckpointResult checkpoint)
    {
        if (checkpoint.Added > TimeSpan.Zero)
        {
            _pendingProfileUsageSeconds += checkpoint.Added.TotalSeconds;
            long wholeSeconds = (long)Math.Floor(_pendingProfileUsageSeconds);
            if (wholeSeconds > 0)
            {
                _pendingProfileUsageSeconds -= wholeSeconds;
                ProfileManager.Instance.RecordAudioUsage(_activeProfile?.Id, TimeSpan.FromSeconds(wholeSeconds), checkpoint.SegmentEndUtc);
            }
        }

        if (checkpoint.HasValidSegment)
        {
            _ = _communityClient.SubmitUsageSegmentAsync(
                Guid.NewGuid(),
                checkpoint.SegmentStartUtc,
                checkpoint.SegmentEndUtc);
        }

        ShowAudioUsage(checkpoint.Total);
    }

    private void ShowAudioUsage(TimeSpan duration)
    {
        var loc = LocalizationManager.Instance;
        TimeSpan effectiveDuration = TimeSpan.FromSeconds(Math.Max(duration.TotalSeconds, _activeProfile?.TotalAudioSeconds ?? 0));
        if (TxtAudioUsage != null)
            TxtAudioUsage.Text = loc.Get("RankingAudioTimeFormat", GuestAudioUsage.Format(effectiveDuration));

        if (TxtRankingActivityState != null)
        {
            if (_usageClock.IsActivelyCounting)
            {
                TxtRankingActivityState.Text = loc.Get("RankingStatusCounting");
                TxtRankingActivityState.Foreground = new SolidColorBrush(Color.FromRgb(0x34, 0xD3, 0x99));
            }
            else if (_usageClock.IsIdleAfk)
            {
                TxtRankingActivityState.Text = loc.Get("RankingStatusIdleAfk");
                TxtRankingActivityState.Foreground = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B));
            }
            else
            {
                TxtRankingActivityState.Text = loc.Get("RankingStatusStandby");
                TxtRankingActivityState.Foreground = new SolidColorBrush(Color.FromRgb(0x8C, 0x8C, 0x9A));
            }
        }

        if (TxtRankingDeviceHandle != null)
        {
            var cachedProfile = _communityClient.GetCachedProfile();
            var session = _communityClient.GetCachedSession();
            var google = GoogleAuthService.Instance.CurrentSession ?? GoogleAccountSession.Load(AppSettings.DataDirectory);
            var hw = _communityClient.GetDeviceIdentity();
            string handle = !string.IsNullOrWhiteSpace(cachedProfile?.Nickname)
                ? cachedProfile.Nickname
                : !string.IsNullOrWhiteSpace(session?.DisplayName)
                    ? session.DisplayName
                    : !string.IsNullOrWhiteSpace(google?.DisplayName)
                        ? google.DisplayName
                        : hw.GuestDisplayTag;
            string profileName = _activeProfile?.Name ?? "Translator";
            TxtRankingDeviceHandle.Text = string.Equals(profileName, handle, StringComparison.OrdinalIgnoreCase)
                ? handle
                : $"{profileName} · {handle}";
        }
    }
}

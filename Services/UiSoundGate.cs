using System.Collections.Generic;

namespace CarScanner.Services;

/// <summary>The few moments that get a small sound. Success only; never taps, navigation, errors or live data.</summary>
public enum UiSoundKind
{
    ScanFinished,
    Connected,
    CodesCleared,
    ProActivated,
    RecordingStarted,
    RecordingSaved
}

/// <summary>
/// Decides whether a sound may start. Pure (no MAUI): time comes from a delegate so it can be tested.
///
/// Why: a button that can be tapped quickly many times (Graph Studio recording, for example) must never turn into a
/// burst of overlapping sounds. At most one sound per <see cref="MinimumGap"/>, the same sound not again inside
/// <see cref="SameKindGap"/>, and the "adapter connected" sound not again inside <see cref="ConnectedGap"/> so an
/// adapter that drops and reconnects by itself stays quiet.
/// </summary>
public sealed class UiSoundGate
{
    private readonly Func<DateTime> _now;
    private readonly object _lock = new();
    private readonly Dictionary<UiSoundKind, DateTime> _lastByKind = new();
    private readonly Queue<DateTime> _recent = new();
    private DateTime _lastAnyAt = DateTime.MinValue;

    public TimeSpan MinimumGap { get; init; } = TimeSpan.FromMilliseconds(400);

    public TimeSpan SameKindGap { get; init; } = TimeSpan.FromMilliseconds(1500);

    public TimeSpan ConnectedGap { get; init; } = TimeSpan.FromMinutes(2);

    /// <summary>No more than <see cref="BurstLimit"/> sounds inside this window, however the buttons are tapped.</summary>
    public TimeSpan BurstWindow { get; init; } = TimeSpan.FromSeconds(6);

    public int BurstLimit { get; init; } = 4;

    public UiSoundGate(Func<DateTime>? now = null) => _now = now ?? (() => DateTime.UtcNow);

    /// <summary>True when the sound may start now (and it is recorded as started).</summary>
    public bool TryPlay(UiSoundKind kind)
    {
        lock (_lock)
        {
            var now = _now();

            // The clock moved backwards (manual change, time zone sync): start over instead of staying silent.
            if (now < _lastAnyAt)
            {
                _lastByKind.Clear();
                _recent.Clear();
                _lastAnyAt = DateTime.MinValue;
            }

            if (now - _lastAnyAt < MinimumGap)
                return false;

            var gap = kind == UiSoundKind.Connected ? ConnectedGap : SameKindGap;
            if (_lastByKind.TryGetValue(kind, out var last) && now - last < gap)
                return false;

            while (_recent.Count > 0 && now - _recent.Peek() >= BurstWindow)
                _recent.Dequeue();

            if (_recent.Count >= BurstLimit)
                return false;

            _lastAnyAt = now;
            _lastByKind[kind] = now;
            _recent.Enqueue(now);
            return true;
        }
    }
}

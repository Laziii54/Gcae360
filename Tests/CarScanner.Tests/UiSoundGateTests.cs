using System.Collections.Generic;
using CarScanner.Services;
using Xunit;

namespace CarScanner.Tests;

/// <summary>
/// The sound rules that keep a button that can be tapped many times from turning into a burst of sounds. Plain .NET: the
/// platform players are not under test, only the decision whether a sound may start.
/// </summary>
public class UiSoundGateTests
{
    private sealed class Clock
    {
        public DateTime Now = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        public DateTime Read() => Now;

        public void Advance(int milliseconds) => Now = Now.AddMilliseconds(milliseconds);
    }

    private static (UiSoundGate Gate, Clock Clock) Create()
    {
        var clock = new Clock();
        return (new UiSoundGate(clock.Read), clock);
    }

    [Fact]
    public void TheFirstSound_Plays()
    {
        var (gate, _) = Create();
        Assert.True(gate.TryPlay(UiSoundKind.ScanFinished));
    }

    [Fact]
    public void AnotherSoundRightAfter_IsDropped_AndPlaysOnceTheGapHasPassed()
    {
        var (gate, clock) = Create();
        Assert.True(gate.TryPlay(UiSoundKind.ScanFinished));

        clock.Advance(100);
        Assert.False(gate.TryPlay(UiSoundKind.CodesCleared));

        clock.Advance(400);
        Assert.True(gate.TryPlay(UiSoundKind.CodesCleared));
    }

    [Fact]
    public void TheSameSound_IsNotRepeatedInsideItsWindow()
    {
        var (gate, clock) = Create();
        Assert.True(gate.TryPlay(UiSoundKind.RecordingStarted));

        clock.Advance(1000);
        Assert.False(gate.TryPlay(UiSoundKind.RecordingStarted));

        clock.Advance(600);
        Assert.True(gate.TryPlay(UiSoundKind.RecordingStarted));
    }

    [Fact]
    public void AnAdapterThatReconnectsByItself_StaysQuiet()
    {
        var (gate, clock) = Create();
        Assert.True(gate.TryPlay(UiSoundKind.Connected));

        clock.Advance(30_000);
        Assert.False(gate.TryPlay(UiSoundKind.Connected));

        clock.Advance(100_000);
        Assert.True(gate.TryPlay(UiSoundKind.Connected));
    }

    [Fact]
    public void ManyQuickTaps_NeverMakeMoreThanOneSoundPerGap_AndNeverTwoWithinFourHundredMilliseconds()
    {
        var (gate, clock) = Create();
        var kinds = new[] { UiSoundKind.RecordingStarted, UiSoundKind.RecordingSaved };
        var started = new List<DateTime>();

        // A thumb hammering the record button for ten seconds: a tap every 40 ms.
        for (var i = 0; i < 250; i++)
        {
            if (gate.TryPlay(kinds[i % 2]))
                started.Add(clock.Now);
            clock.Advance(40);
        }

        Assert.NotEmpty(started);
        for (var i = 1; i < started.Count; i++)
            Assert.True(started[i] - started[i - 1] >= TimeSpan.FromMilliseconds(400), $"sounds {i - 1} and {i} are too close");

        // At most four sounds in any six seconds, so ten seconds of hammering is at most eight.
        Assert.True(started.Count <= 8, $"{started.Count} sounds in ten seconds is a burst");
    }

    [Fact]
    public void AClockThatMovesBackwards_DoesNotKeepTheSoundsSilent()
    {
        var (gate, clock) = Create();
        Assert.True(gate.TryPlay(UiSoundKind.ScanFinished));

        clock.Now = clock.Now.AddHours(-5);
        Assert.True(gate.TryPlay(UiSoundKind.ScanFinished));
    }
}

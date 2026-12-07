using BadWolfKeyGuard.Core;
using Xunit;
using static BadWolfKeyGuard.Core.FilterDecision;
using static BadWolfKeyGuard.Core.KeyEventKind;

namespace BadWolfKeyGuard.Core.Tests;

public sealed class KeyboardDebouncerTests
{
    private static readonly KeyIdentity A = KeyIdentity.FromKeyboardEvent(0x41, 0x1E, false);
    private static readonly KeyIdentity B = KeyIdentity.FromKeyboardEvent(0x42, 0x30, false);

    [Fact]
    public void FirstPressAndReleasePassImmediately()
    {
        var filter = new KeyboardDebouncer();
        Assert.Equal(Pass, filter.Process(A, Down, 0));
        Assert.Equal(Pass, filter.Process(A, Up, 1));
    }

    [Fact]
    public void ChatterDownAndCorrespondingUpAreBothSuppressed()
    {
        var filter = new KeyboardDebouncer();
        Press(filter, A, 0, 10);
        Assert.Equal(Suppress, filter.Process(A, Down, 12));
        Assert.Equal(Suppress, filter.Process(A, Up, 13));
        Assert.Equal(new KeyStatistics(A, 1, 1), Assert.Single(filter.GetStatistics()));
    }

    [Theory]
    [InlineData(0, Suppress)]
    [InlineData(49, Suppress)]
    [InlineData(50, Pass)]
    [InlineData(51, Pass)]
    public void WindowStartsAtAcceptedReleaseAndIsExclusiveAtBoundary(int elapsed, FilterDecision expected)
    {
        var filter = new KeyboardDebouncer();
        Press(filter, A, 0, 100);
        Assert.Equal(expected, filter.Process(A, Down, 100 + elapsed));
        Assert.Equal(expected, filter.Process(A, Up, 101 + elapsed));
    }

    [Fact]
    public void TypematicRepeatsOfAcceptedPressAlwaysPass()
    {
        var filter = new KeyboardDebouncer();
        Assert.Equal(Pass, filter.Process(A, Down, 0));
        foreach (var time in new long[] { 1, 250, 500, 530, 560 })
            Assert.Equal(Pass, filter.Process(A, Down, time));
        Assert.Equal(Pass, filter.Process(A, Up, 600));
        Assert.Equal(new KeyStatistics(A, 1, 0), Assert.Single(filter.GetStatistics()));
    }

    [Fact]
    public void SuppressedPressRemainsSuppressedUntilRelease()
    {
        var filter = new KeyboardDebouncer();
        Press(filter, A, 0, 10);
        Assert.Equal(Suppress, filter.Process(A, Down, 11));
        Assert.Equal(Suppress, filter.Process(A, Down, 1000));
        Assert.Equal(Suppress, filter.Process(A, Up, 1001));
        Press(filter, A, 1002, 1010);
        Assert.Equal(new KeyStatistics(A, 2, 1), Assert.Single(filter.GetStatistics()));
    }

    [Fact]
    public void RepeatedChatterDoesNotExtendWindow()
    {
        var filter = new KeyboardDebouncer();
        Press(filter, A, 0, 10);
        for (var time = 11; time < 59; time += 2)
        {
            Assert.Equal(Suppress, filter.Process(A, Down, time));
            Assert.Equal(Suppress, filter.Process(A, Up, time + 1));
        }
        Press(filter, A, 60, 61);
    }

    [Fact]
    public void DifferentKeysHaveIndependentState()
    {
        var filter = new KeyboardDebouncer();
        Press(filter, A, 0, 10);
        Assert.Equal(Pass, filter.Process(B, Down, 11));
        Assert.Equal(Suppress, filter.Process(A, Down, 12));
        Assert.Equal(Pass, filter.Process(B, Up, 13));
        Assert.Equal(Suppress, filter.Process(A, Up, 14));
    }

    [Fact]
    public void ModifiersAndOrdinaryKeysCanOverlap()
    {
        var shift = KeyIdentity.FromKeyboardEvent(0xA0, 0x2A, false);
        var filter = new KeyboardDebouncer();
        Assert.Equal(Pass, filter.Process(shift, Down, 0));
        Press(filter, A, 1, 2);
        Assert.Equal(Pass, filter.Process(shift, Up, 3));
        Assert.Equal(Suppress, filter.Process(shift, Down, 4));
        Assert.Equal(Pass, filter.Process(B, Down, 5));
        Assert.Equal(Suppress, filter.Process(shift, Up, 6));
        Assert.Equal(Pass, filter.Process(B, Up, 7));
    }

    [Fact]
    public void PerKeyIntervalsOverrideDefaultIncludingZero()
    {
        var filter = new KeyboardDebouncer(new DebounceSettings(
            intervalMilliseconds: 50,
            perKeyIntervals: new Dictionary<KeyIdentity, int> { [A] = 0, [B] = 100 }));

        Press(filter, A, 0, 1);
        Press(filter, B, 2, 3);
        Press(filter, A, 4, 5);
        Assert.Equal(Suppress, filter.Process(B, Down, 70));
        Assert.Equal(Suppress, filter.Process(B, Up, 71));
        Press(filter, B, 103, 104);
    }

    [Fact]
    public void DisablingFilterDoesNotLeakReleaseOfSuppressedCycle()
    {
        var filter = new KeyboardDebouncer();
        Press(filter, A, 0, 1);
        Assert.Equal(Suppress, filter.Process(A, Down, 2));
        filter.UpdateSettings(new DebounceSettings(enabled: false));
        Assert.Equal(Suppress, filter.Process(A, Down, 3));
        Assert.Equal(Suppress, filter.Process(A, Up, 4));
        Press(filter, A, 5, 6);
        Press(filter, A, 7, 8);
    }

    [Fact]
    public void EnablingFilterDoesNotInterruptAlreadyAcceptedCycle()
    {
        var filter = new KeyboardDebouncer(new DebounceSettings(enabled: false));
        Press(filter, A, 0, 1);
        Assert.Equal(Pass, filter.Process(A, Down, 2));
        filter.UpdateSettings(new DebounceSettings());
        Assert.Equal(Pass, filter.Process(A, Down, 3));
        Assert.Equal(Pass, filter.Process(A, Up, 4));
        Assert.Equal(Suppress, filter.Process(A, Down, 5));
        Assert.Equal(Suppress, filter.Process(A, Up, 6));
    }

    [Fact]
    public void UnmatchedReleasePassesWithoutCreatingDebounceWindow()
    {
        var filter = new KeyboardDebouncer();
        Assert.Equal(Pass, filter.Process(A, Up, 0));
        Assert.Empty(filter.GetStatistics());
        Press(filter, A, 1, 2);
    }

    [Fact]
    public void ResetStatisticsDoesNotResetInputState()
    {
        var filter = new KeyboardDebouncer();
        Press(filter, A, 0, 1);
        Assert.Equal(Suppress, filter.Process(A, Down, 2));
        filter.ResetStatistics();
        Assert.Empty(filter.GetStatistics());
        Assert.Equal(Suppress, filter.Process(A, Up, 3));
        Assert.Equal(Suppress, filter.Process(A, Down, 4));
        Assert.Equal(Suppress, filter.Process(A, Up, 5));
        Assert.Equal(new KeyStatistics(A, 0, 1), Assert.Single(filter.GetStatistics()));
    }

    [Fact]
    public void StatisticsSnapshotIsDetachedFromLiveState()
    {
        var filter = new KeyboardDebouncer();
        Press(filter, A, 0, 1);
        var snapshot = filter.GetStatistics();
        Press(filter, A, 100, 101);
        Assert.Equal(new KeyStatistics(A, 1, 0), Assert.Single(snapshot));
        Assert.Equal(new KeyStatistics(A, 2, 0), Assert.Single(filter.GetStatistics()));
    }

    [Fact]
    public void BackwardsTimestampFailsOpenInsteadOfSuppressing()
    {
        var filter = new KeyboardDebouncer();
        Press(filter, A, 100, 110);
        Press(filter, A, 1, 2);
    }

    [Fact]
    public void ExtendedKeysAndVirtualKeyFallbackDoNotCollide()
    {
        var normal = KeyIdentity.FromKeyboardEvent(0x0D, 0x1C, false);
        var extended = KeyIdentity.FromKeyboardEvent(0x0D, 0x1C, true);
        var fallback = KeyIdentity.FromKeyboardEvent(0x1C, 0, false);
        Assert.NotEqual(normal, extended);
        Assert.NotEqual(normal, fallback);
        Assert.Equal(normal, KeyIdentity.FromKeyboardEvent(0x99, 0x1C, false));

        var filter = new KeyboardDebouncer();
        Press(filter, normal, 0, 1);
        Press(filter, extended, 2, 3);
        Press(filter, fallback, 4, 5);
    }

    [Fact]
    public void SettingsDefensivelyCopyPerKeyOverrides()
    {
        var overrides = new Dictionary<KeyIdentity, int> { [A] = 0 };
        var settings = new DebounceSettings(perKeyIntervals: overrides);
        overrides[A] = 100;
        Assert.Equal(0, settings.GetIntervalMilliseconds(A));
        Assert.Equal(50, settings.GetIntervalMilliseconds(B));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1001)]
    public void InvalidIntervalsAreRejected(int interval)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new DebounceSettings(intervalMilliseconds: interval));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new DebounceSettings(perKeyIntervals: new Dictionary<KeyIdentity, int>
            {
                [A] = interval
            }));
    }

    private static void Press(KeyboardDebouncer filter, KeyIdentity key, long down, long up)
    {
        Assert.Equal(Pass, filter.Process(key, Down, down));
        Assert.Equal(Pass, filter.Process(key, Up, up));
    }
}

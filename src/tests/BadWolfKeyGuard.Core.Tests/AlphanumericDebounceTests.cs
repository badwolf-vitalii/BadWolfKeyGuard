using BadWolfKeyGuard.Core;
using Xunit;
using static BadWolfKeyGuard.Core.FilterDecision;
using static BadWolfKeyGuard.Core.KeyEventKind;

namespace BadWolfKeyGuard.Core.Tests;

public sealed class AlphanumericDebounceTests
{
    private static readonly KeyIdentity Letter = KeyIdentity.FromKeyboardEvent(0x41, 0x1E, false);
    private static readonly KeyIdentity Digit = KeyIdentity.FromKeyboardEvent(0x31, 0x02, false);
    private static readonly KeyIdentity NumPadDigit = KeyIdentity.FromKeyboardEvent(0x61, 0x4F, false);
    private static readonly KeyIdentity Control = KeyIdentity.FromKeyboardEvent(0xA2, 0x1D, false);

    [Theory]
    [InlineData(0x41u, true)]
    [InlineData(0x5Au, true)]
    [InlineData(0x30u, true)]
    [InlineData(0x39u, true)]
    [InlineData(0x60u, true)]
    [InlineData(0x69u, true)]
    [InlineData(0x20u, true)]
    [InlineData(0x2Eu, true)]
    [InlineData(0x08u, true)]
    [InlineData(0x0Du, false)]
    [InlineData(0x21u, false)]
    [InlineData(0x2Du, false)]
    [InlineData(0x40u, false)]
    [InlineData(0x5Bu, false)]
    [InlineData(0x2Fu, false)]
    [InlineData(0x3Au, false)]
    [InlineData(0x6Au, false)]
    [InlineData(0xA2u, false)]
    [InlineData(0x23u, false)]
    [InlineData(0x70u, false)]
    [InlineData(0xBAu, false)]
    public void VirtualKeyClassification(uint virtualKey, bool expected)
        => Assert.Equal(expected, VirtualKeyClassifier.IsAlphanumeric(virtualKey));

    [Theory]
    [InlineData(19, Suppress)]
    [InlineData(20, Pass)]
    [InlineData(35, Pass)]
    public void LettersAndBothDigitGroupsUseShorterInterval(int elapsed, FilterDecision expected)
    {
        var filter = new KeyboardDebouncer();
        foreach (var key in new[] { Letter, Digit, NumPadDigit })
        {
            Assert.Equal(Pass, filter.Process(key, Down, 0, true));
            Assert.Equal(Pass, filter.Process(key, Up, 10, true));
            Assert.Equal(expected, filter.Process(key, Down, 10 + elapsed, true));
            Assert.Equal(expected, filter.Process(key, Up, 11 + elapsed, true));
        }
    }

    [Theory]
    [InlineData(0x20u, 0x39u, false, 19, Suppress)]
    [InlineData(0x20u, 0x39u, false, 20, Pass)]
    [InlineData(0x2Eu, 0x53u, true, 19, Suppress)]
    [InlineData(0x2Eu, 0x53u, true, 20, Pass)]
    [InlineData(0x2Eu, 0x53u, false, 20, Pass)]
    [InlineData(0x08u, 0x0Eu, false, 19, Suppress)]
    [InlineData(0x08u, 0x0Eu, false, 20, Pass)]
    [InlineData(0x08u, 0x0Eu, false, 35, Pass)]
    public void EditingKeysUseTheirConfiguredGroup(uint virtualKey, uint scanCode,
        bool extended, int elapsed, FilterDecision expected)
    {
        var filter = new KeyboardDebouncer(new DebounceSettings(
            intervalMilliseconds: 50, alphanumericIntervalMilliseconds: 20));
        var key = KeyIdentity.FromKeyboardEvent(virtualKey, scanCode, extended);
        bool alphanumeric = VirtualKeyClassifier.IsAlphanumeric(virtualKey);
        Assert.Equal(Pass, filter.Process(key, Down, 0, alphanumeric));
        Assert.Equal(Pass, filter.Process(key, Up, 10, alphanumeric));
        Assert.Equal(expected, filter.Process(key, Down, 10 + elapsed, alphanumeric));
        Assert.Equal(expected, filter.Process(key, Up, 11 + elapsed, alphanumeric));
    }

    [Theory]
    [InlineData(0x20u, 0x39u, false)]
    [InlineData(0x2Eu, 0x53u, true)]
    [InlineData(0x08u, 0x0Eu, false)]
    public void ZeroAlphanumericIntervalAlsoDisablesEditingKeySuppression(
        uint virtualKey, uint scanCode, bool extended)
    {
        var filter = new KeyboardDebouncer(new DebounceSettings(
            intervalMilliseconds: 50, alphanumericIntervalMilliseconds: 0));
        var key = KeyIdentity.FromKeyboardEvent(virtualKey, scanCode, extended);
        bool alphanumeric = VirtualKeyClassifier.IsAlphanumeric(virtualKey);
        Assert.Equal(Pass, filter.Process(key, Down, 0, alphanumeric));
        Assert.Equal(Pass, filter.Process(key, Up, 1, alphanumeric));
        Assert.Equal(Pass, filter.Process(key, Down, 2, alphanumeric));
        Assert.Equal(Pass, filter.Process(key, Up, 3, alphanumeric));
    }

    [Theory]
    [InlineData(20, Suppress)]
    [InlineData(49, Suppress)]
    [InlineData(50, Pass)]
    public void OtherKeysRetainGeneralInterval(int elapsed, FilterDecision expected)
    {
        var filter = new KeyboardDebouncer();
        Assert.Equal(Pass, filter.Process(Control, Down, 0));
        Assert.Equal(Pass, filter.Process(Control, Up, 10));
        Assert.Equal(expected, filter.Process(Control, Down, 10 + elapsed));
        Assert.Equal(expected, filter.Process(Control, Up, 11 + elapsed));
    }

    [Fact]
    public void GroupIntervalsAreIndependentAndZeroBypassesOnlyItsGroup()
    {
        var filter = new KeyboardDebouncer(new DebounceSettings(
            intervalMilliseconds: 60, alphanumericIntervalMilliseconds: 0));
        Assert.Equal(Pass, filter.Process(Letter, Down, 0, true));
        Assert.Equal(Pass, filter.Process(Letter, Up, 1, true));
        Assert.Equal(Pass, filter.Process(Letter, Down, 2, true));
        Assert.Equal(Pass, filter.Process(Letter, Up, 3, true));
        Assert.Equal(Pass, filter.Process(Control, Down, 4));
        Assert.Equal(Pass, filter.Process(Control, Up, 5));
        Assert.Equal(Suppress, filter.Process(Control, Down, 6));
        Assert.Equal(Suppress, filter.Process(Control, Up, 7));
    }

    [Fact]
    public void GeneralZeroStillAllowsAlphanumericProtection()
    {
        var filter = new KeyboardDebouncer(new DebounceSettings(
            intervalMilliseconds: 0, alphanumericIntervalMilliseconds: 25));
        Assert.Equal(Pass, filter.Process(Letter, Down, 0, true));
        Assert.Equal(Pass, filter.Process(Letter, Up, 1, true));
        Assert.Equal(Suppress, filter.Process(Letter, Down, 2, true));
        Assert.Equal(Suppress, filter.Process(Letter, Up, 3, true));
        Assert.Equal(Pass, filter.Process(Control, Down, 4));
        Assert.Equal(Pass, filter.Process(Control, Up, 5));
        Assert.Equal(Pass, filter.Process(Control, Down, 6));
        Assert.Equal(Pass, filter.Process(Control, Up, 7));
    }

    [Fact]
    public void PerKeyOverrideHasPriorityAndGlobalBypassWins()
    {
        var settings = new DebounceSettings(intervalMilliseconds: 50,
            perKeyIntervals: new Dictionary<KeyIdentity, int> { [Letter] = 100 },
            alphanumericIntervalMilliseconds: 20);
        Assert.Equal(100, settings.GetIntervalMilliseconds(Letter, true));
        Assert.Equal(20, settings.GetIntervalMilliseconds(Digit, true));
        Assert.Equal(50, settings.GetIntervalMilliseconds(Control));
        var disabled = new DebounceSettings(enabled: false,
            perKeyIntervals: settings.PerKeyIntervals, alphanumericIntervalMilliseconds: 20);
        Assert.Equal(0, disabled.GetIntervalMilliseconds(Letter, true));
        Assert.Equal(0, disabled.GetIntervalMilliseconds(Control));
    }

    [Fact]
    public void ChangingIntervalDuringPressKeepsDownUpPairAndTypematicDecision()
    {
        var filter = new KeyboardDebouncer();
        Assert.Equal(Pass, filter.Process(Letter, Down, 0, true));
        Assert.Equal(Pass, filter.Process(Letter, Down, 100, true));
        Assert.Equal(Pass, filter.Process(Letter, Up, 110, true));
        Assert.Equal(Suppress, filter.Process(Letter, Down, 115, true));
        filter.UpdateSettings(new DebounceSettings(alphanumericIntervalMilliseconds: 0));
        Assert.Equal(Suppress, filter.Process(Letter, Down, 120, true));
        Assert.Equal(Suppress, filter.Process(Letter, Up, 125, false));
        Assert.Equal(Pass, filter.Process(Letter, Down, 126, true));
        Assert.Equal(Pass, filter.Process(Letter, Up, 127, true));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1001)]
    public void InvalidAlphanumericIntervalIsRejected(int interval)
        => Assert.Throws<ArgumentOutOfRangeException>(
            () => new DebounceSettings(alphanumericIntervalMilliseconds: interval));
}

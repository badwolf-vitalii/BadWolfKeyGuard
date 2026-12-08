using Xunit;
using static BadWolfKeyGuard.Core.KeyEventKind;

namespace BadWolfKeyGuard.Core.Tests;

public sealed class LayoutShortcutRouterTests
{
    private static KeyIdentity Digit(int n) => KeyIdentity.FromKeyboardEvent((uint)(0x30 + n), (uint)(n + 1), false);

    [Theory]
    [InlineData(0, 1, false)]
    [InlineData(4, 1, true)]
    [InlineData(4, 4, true)]
    [InlineData(4, 5, false)]
    [InlineData(9, 9, true)]
    public void CapturesOnlyConfiguredNumbers(int count, int number, bool expected)
    {
        var router = new LayoutShortcutRouter { Count = count };
        int calls = 0;
        bool Switch(int n) { Assert.Equal(number, n); calls++; return true; }
        uint vk = (uint)(0x30 + number);
        var key = Digit(number);
        Assert.Equal(expected, router.ShouldSuppress(key, vk, Down, true, Switch));
        Assert.Equal(expected, router.ShouldSuppress(key, vk, Up, false, Switch));
        Assert.Equal(expected ? 1 : 0, calls);
    }

    [Theory]
    [InlineData(0x30u)]
    [InlineData(0x61u)]
    [InlineData(0x41u)]
    [InlineData(0x5Bu)]
    [InlineData(0xA0u)]
    public void OtherKeysAreNotCaptured(uint vk)
    {
        var router = new LayoutShortcutRouter { Count = 9 };
        var key = KeyIdentity.FromKeyboardEvent(vk, vk, false);
        Assert.False(router.ShouldSuppress(key, vk, Down, true, _ => throw new Exception()));
        Assert.False(router.ShouldSuppress(key, vk, Up, true, _ => throw new Exception()));
    }

    [Fact]
    public void SuccessfulShortcutKeepsItsWholeCycleAndDoesNotRepeatSwitch()
    {
        var router = new LayoutShortcutRouter { Count = 4 };
        int calls = 0;
        bool Switch(int n) { calls++; return true; }
        var key = Digit(2);
        Assert.True(router.ShouldSuppress(key, 0x32, Down, true, Switch));
        router.Count = 0;
        Assert.True(router.ShouldSuppress(key, 0x32, Down, false, Switch));
        Assert.True(router.ShouldSuppress(key, 0x32, Up, false, Switch));
        Assert.False(router.ShouldSuppress(key, 0x32, Down, true, Switch));
        Assert.False(router.ShouldSuppress(key, 0x32, Up, true, Switch));
        Assert.Equal(1, calls);
    }

    [Fact]
    public void MissingLayoutOrFailedSwitchPassesThroughEntireCycle()
    {
        var router = new LayoutShortcutRouter { Count = 4 };
        var key = Digit(4);
        Assert.False(router.ShouldSuppress(key, 0x34, Down, true, _ => false));
        Assert.False(router.ShouldSuppress(key, 0x34, Down, true, _ => throw new Exception()));
        Assert.False(router.ShouldSuppress(key, 0x34, Up, false, _ => throw new Exception()));
    }

    [Fact]
    public void ModifiersPressedAfterDigitCannotCaptureItsRepeatOrRelease()
    {
        var router = new LayoutShortcutRouter { Count = 4 };
        var key = Digit(1);
        Assert.False(router.ShouldSuppress(key, 0x31, Down, false, _ => throw new Exception()));
        Assert.False(router.ShouldSuppress(key, 0x31, Down, true, _ => throw new Exception()));
        Assert.False(router.ShouldSuppress(key, 0x31, Up, true, _ => throw new Exception()));
        Assert.True(router.ShouldSuppress(key, 0x31, Down, true, _ => true));
        Assert.True(router.ShouldSuppress(key, 0x31, Up, false, _ => throw new Exception()));
    }

    [Fact]
    public void AKeyAlreadyHeldAtStartupPassesUntilReleased()
    {
        var router = new LayoutShortcutRouter { Count = 4 };
        router.MarkInitiallyHeld(0x31);
        var key = Digit(1);
        Assert.False(router.ShouldSuppress(key, 0x31, Down, true, _ => throw new Exception()));
        Assert.False(router.ShouldSuppress(key, 0x31, Up, true, _ => throw new Exception()));
        Assert.True(router.ShouldSuppress(key, 0x31, Down, true, _ => true));
        Assert.True(router.ShouldSuppress(key, 0x31, Up, false, _ => throw new Exception()));
    }

    [Fact]
    public void CapturedDigitsDoNotEnterChatterStatistics()
    {
        var router = new LayoutShortcutRouter { Count = 4 };
        var filter = new KeyboardDebouncer(new DebounceSettings(enabled: false));
        var key = Digit(1);
        FilterDecision Route(KeyEventKind kind, bool modifiers, long time)
            => router.ShouldSuppress(key, 0x31, kind, modifiers, _ => true)
                ? FilterDecision.Suppress : filter.Process(key, kind, time, true);

        Assert.Equal(FilterDecision.Suppress, Route(Down, true, 0));
        Assert.Equal(FilterDecision.Suppress, Route(Up, false, 1));
        Assert.Empty(filter.GetStatistics());
        Assert.Equal(FilterDecision.Pass, Route(Down, false, 2));
        Assert.Equal(FilterDecision.Pass, Route(Up, false, 3));
        Assert.Equal(new KeyStatistics(key, 1, 0), Assert.Single(filter.GetStatistics()));
    }

    [Fact]
    public void MultipleDigitsCanBeCapturedWhileModifiersRemainHeld()
    {
        var router = new LayoutShortcutRouter { Count = 4 };
        var selected = new List<int>();
        bool Switch(int n) { selected.Add(n); return true; }
        Assert.True(router.ShouldSuppress(Digit(1), 0x31, Down, true, Switch));
        Assert.True(router.ShouldSuppress(Digit(2), 0x32, Down, true, Switch));
        Assert.True(router.ShouldSuppress(Digit(1), 0x31, Up, true, Switch));
        Assert.True(router.ShouldSuppress(Digit(2), 0x32, Up, false, Switch));
        Assert.Equal(new[] { 1, 2 }, selected);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(10, 9)]
    public void CountIsClamped(int value, int expected)
        => Assert.Equal(expected, new LayoutShortcutRouter { Count = value }.Count);
}

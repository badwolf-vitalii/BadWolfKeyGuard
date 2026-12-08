using Xunit;
using static BadWolfKeyGuard.Core.KeyEventKind;

namespace BadWolfKeyGuard.Core.Tests;

public sealed class LayoutDigitSourceTests
{
    private static KeyIdentity Top(int digit) => KeyIdentity.FromKeyboardEvent((uint)(0x30 + digit), (uint)(digit + 1), false);
    private static KeyIdentity Pad(uint vk, uint scan, bool extended = false)
        => KeyIdentity.FromKeyboardEvent(vk, scan, extended);

    [Theory]
    [InlineData(LayoutDigitSource.TopRow, true, false)]
    [InlineData(LayoutDigitSource.NumPad, false, true)]
    [InlineData(LayoutDigitSource.Both, true, true)]
    public void OnlySelectedBlocksCapture(LayoutDigitSource source, bool top, bool pad)
    {
        var router = new LayoutShortcutRouter { Count = 4, Source = source };
        int calls = 0;
        bool Switch(int n) { Assert.Equal(1, n); calls++; return true; }
        Assert.Equal(top, router.ShouldSuppress(Top(1), 0x31, Down, true, Switch));
        Assert.Equal(pad, router.ShouldSuppress(Pad(0x61, 0x4F), 0x61, Down, true, Switch));
        Assert.Equal(top, router.ShouldSuppress(Top(1), 0x31, Up, false, Switch));
        Assert.Equal(pad, router.ShouldSuppress(Pad(0x23, 0x4F), 0x23, Up, false, Switch));
        Assert.Equal((top ? 1 : 0) + (pad ? 1 : 0), calls);
    }

    [Theory]
    [InlineData(0x4Fu, 0x23u, 1)]
    [InlineData(0x50u, 0x28u, 2)]
    [InlineData(0x51u, 0x22u, 3)]
    [InlineData(0x4Bu, 0x25u, 4)]
    [InlineData(0x4Cu, 0x0Cu, 5)]
    [InlineData(0x4Du, 0x27u, 6)]
    [InlineData(0x47u, 0x24u, 7)]
    [InlineData(0x48u, 0x26u, 8)]
    [InlineData(0x49u, 0x21u, 9)]
    public void PhysicalPadDigitsRecognizedEvenAsNavigation(uint scan, uint navigationVk, int digit)
    {
        var router = new LayoutShortcutRouter { Count = 9, Source = LayoutDigitSource.NumPad };
        bool Switch(int n) { Assert.Equal(digit, n); return true; }
        var physical = Pad(navigationVk, scan);
        Assert.True(router.ShouldSuppress(physical, navigationVk, Down, true, Switch));
        Assert.True(router.ShouldSuppress(physical, (uint)(0x60 + digit), Down, true, _ => throw new Exception()));
        Assert.True(router.ShouldSuppress(physical, (uint)(0x60 + digit), Up, false, _ => throw new Exception()));

        var navigation = Pad(navigationVk, scan, true);
        Assert.False(router.ShouldSuppress(navigation, navigationVk, Down, true, _ => throw new Exception()));
        Assert.False(router.ShouldSuppress(navigation, navigationVk, Up, true, _ => throw new Exception()));

        Assert.True(router.ShouldSuppress(physical, (uint)(0x60 + digit), Down, true, Switch));
        Assert.True(router.ShouldSuppress(physical, navigationVk, Up, false, Switch));
    }

    [Theory]
    [InlineData(0x52u, 0x60u)]
    [InlineData(0x53u, 0x6Eu)]
    [InlineData(0x4Au, 0x6Du)]
    [InlineData(0x4Eu, 0x6Bu)]
    [InlineData(0x37u, 0x6Au)]
    [InlineData(0x0Bu, 0x30u)]
    public void ZeroAndOperatorsNeverCapture(uint scan, uint vk)
    {
        var router = new LayoutShortcutRouter { Count = 9, Source = LayoutDigitSource.Both };
        var key = Pad(vk, scan);
        Assert.False(router.ShouldSuppress(key, vk, Down, true, _ => throw new Exception()));
        Assert.False(router.ShouldSuppress(key, vk, Up, true, _ => throw new Exception()));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(3, false)]
    [InlineData(4, true)]
    [InlineData(9, true)]
    public void SameCountAppliesToBothBlocks(int count, bool expected)
    {
        var router = new LayoutShortcutRouter { Count = count, Source = LayoutDigitSource.Both };
        Assert.Equal(expected, router.ShouldSuppress(Top(4), 0x34, Down, true, n => n == 4));
        Assert.Equal(expected, router.ShouldSuppress(Pad(0x64, 0x4B), 0x64, Down, true, n => n == 4));
    }

    [Fact]
    public void ChangingSourceDuringPressPreservesBothCapturedAndPassedCycles()
    {
        var router = new LayoutShortcutRouter { Count = 4, Source = LayoutDigitSource.NumPad };
        var pad = Pad(0x61, 0x4F);
        var top = Top(1);
        Assert.True(router.ShouldSuppress(pad, 0x61, Down, true, _ => true));
        Assert.False(router.ShouldSuppress(top, 0x31, Down, true, _ => throw new Exception()));
        router.Source = LayoutDigitSource.TopRow;
        Assert.True(router.ShouldSuppress(pad, 0x23, Down, false, _ => throw new Exception()));
        Assert.False(router.ShouldSuppress(top, 0x31, Down, true, _ => throw new Exception()));
        Assert.True(router.ShouldSuppress(pad, 0x23, Up, false, _ => throw new Exception()));
        Assert.False(router.ShouldSuppress(top, 0x31, Up, true, _ => throw new Exception()));
        Assert.True(router.ShouldSuppress(top, 0x31, Down, true, _ => true));
        Assert.False(router.ShouldSuppress(pad, 0x61, Down, true, _ => throw new Exception()));
    }

    [Fact]
    public void AlreadyHeldNumPadDigitPassesUntilReleasedEvenIfVirtualKeyChanges()
    {
        var router = new LayoutShortcutRouter { Count = 4, Source = LayoutDigitSource.Both };
        router.MarkInitiallyHeld(0x61);
        var pad = Pad(0x61, 0x4F);
        Assert.False(router.ShouldSuppress(pad, 0x23, Down, true, _ => throw new Exception()));
        Assert.False(router.ShouldSuppress(pad, 0x61, Up, true, _ => throw new Exception()));
        Assert.True(router.ShouldSuppress(pad, 0x23, Down, true, _ => true));
        Assert.True(router.ShouldSuppress(pad, 0x61, Up, false, _ => throw new Exception()));
    }

    [Fact]
    public void VirtualKeyFallbackDoesNotTreatNavigationAsNumPad()
    {
        var router = new LayoutShortcutRouter { Count = 9, Source = LayoutDigitSource.NumPad };
        var digit = Pad(0x61, 0);
        var nav = Pad(0x23, 0);
        Assert.True(router.ShouldSuppress(digit, 0x61, Down, true, n => n == 1));
        Assert.True(router.ShouldSuppress(digit, 0x61, Up, false, _ => throw new Exception()));
        Assert.False(router.ShouldSuppress(nav, 0x23, Down, true, _ => throw new Exception()));
    }

    [Fact]
    public void InvalidOrMissingSourceDefaultsToTopRow()
    {
        var router = new LayoutShortcutRouter();
        Assert.Equal(LayoutDigitSource.TopRow, router.Source);
        router.Source = (LayoutDigitSource)99;
        Assert.Equal(LayoutDigitSource.TopRow, router.Source);
    }
}

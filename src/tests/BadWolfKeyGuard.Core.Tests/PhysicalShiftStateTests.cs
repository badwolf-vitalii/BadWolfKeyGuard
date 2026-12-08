using Xunit;
using static BadWolfKeyGuard.Core.KeyEventKind;

namespace BadWolfKeyGuard.Core.Tests;

public sealed class PhysicalShiftStateTests
{
    [Theory]
    [InlineData(0xA0u, 0x2Au, 0x22Au)]
    [InlineData(0xA1u, 0x36u, 0x236u)]
    public void CompatibilityShiftEventsDoNotClearPhysicalShift(uint vk, uint realScan, uint fakeScan)
    {
        var shift = new PhysicalShiftState();
        shift.Observe(vk, realScan, false, Down);
        Assert.True(shift.IsDown);
        shift.Observe(vk, fakeScan, false, Up);
        shift.Observe(vk, realScan, true, Up);
        Assert.True(shift.IsDown);

        var router = new LayoutShortcutRouter { Count = 4, Source = LayoutDigitSource.NumPad };
        var key = KeyIdentity.FromKeyboardEvent(0x23, 0x4F, false);
        Assert.True(router.ShouldSuppress(key, 0x23, Down, shift.IsDown, n => n == 1));
        Assert.True(router.ShouldSuppress(key, 0x61, Up, shift.IsDown, _ => throw new Exception()));

        shift.Observe(vk, fakeScan, false, Down);
        shift.Observe(vk, realScan, false, Up);
        Assert.False(shift.IsDown);
    }

    [Fact]
    public void LeftAndRightShiftRemainIndependent()
    {
        var shift = new PhysicalShiftState();
        shift.Initialize(true, false);
        shift.Observe(0xA1, 0x36, false, Down);
        shift.Observe(0xA0, 0x2A, false, Up);
        Assert.True(shift.IsDown);
        shift.Observe(0xA1, 0x36, false, Up);
        Assert.False(shift.IsDown);
    }

    [Fact]
    public void FakeShiftCannotCreateShortcutWhenNoPhysicalShiftIsHeld()
    {
        var shift = new PhysicalShiftState();
        shift.Observe(0xA0, 0x22A, false, Down);
        shift.Observe(0xA1, 0x36, true, Down);
        Assert.False(shift.IsDown);
    }
}

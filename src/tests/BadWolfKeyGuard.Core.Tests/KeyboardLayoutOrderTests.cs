using Xunit;

namespace BadWolfKeyGuard.Core.Tests;

public sealed class KeyboardLayoutOrderTests
{
    [Fact]
    public void FollowsWindowsPreloadOrderInsteadOfNativeEnumerationOrder()
    {
        uint[] loaded = [0x04090409, 0x04220422, 0x04100410];
        LayoutPreference[] preferences = [new(0x0410, 0x0410), new(0x0409, 0x0409), new(0x0422, 0x0422)];
        Assert.Equal(new uint[] { 0x04100410, 0x04090409, 0x04220422 },
            KeyboardLayoutOrder.Arrange(loaded, preferences));
    }

    [Fact]
    public void DistinguishesVariantsWithSameLanguage()
    {
        uint[] loaded = [0x04090409, 0xF0020409, 0x04100410];
        LayoutPreference[] preferences = [new(0x0409, 0xF002), new(0x0410, 0x0410), new(0x0409, 0x0409)];
        Assert.Equal(new uint[] { 0xF0020409, 0x04100410, 0x04090409 },
            KeyboardLayoutOrder.Arrange(loaded, preferences));
    }

    [Fact]
    public void MissingPreferencesPreserveStableOrderAndAppendNewLayouts()
    {
        uint[] loaded = [0x04220422, 0x04100410, 0x04090409, 0x04090409];
        uint[] previous = [0x04090409, 0x04100410, 0x04070407];
        Assert.Equal(new uint[] { 0x04090409, 0x04100410, 0x04220422 },
            KeyboardLayoutOrder.Arrange(loaded, [], previous));
    }

    [Fact]
    public void AmbiguousDeviceDoesNotArbitrarilySelectVariant()
    {
        uint[] loaded = [0x04090409, 0xF0020409, 0x04100410];
        LayoutPreference[] preferences = [new(0x0409, 0xF003), new(0x0410, 0x0410)];
        Assert.Equal(new uint[] { 0x04100410, 0x04090409, 0xF0020409 },
            KeyboardLayoutOrder.Arrange(loaded, preferences));
    }
}

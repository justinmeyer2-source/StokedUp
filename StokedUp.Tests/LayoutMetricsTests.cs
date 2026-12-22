using StokedUp.Services;

namespace StokedUp.Tests;

public class LayoutMetricsTests
{
    [Theory]
    [InlineData(320, 560)]
    [InlineData(360, 640)]
    [InlineData(411, 914)]
    [InlineData(600, 960)]
    [InlineData(800, 1280)]
    [InlineData(640, 320)]
    public void HeaderLeavesRoomForTitleAndTabsRemainTappable(int width, int height)
    {
        var m = LayoutMetrics.For(width, height);
        var actions = height < 400 && width >= 480 ? 56 : 0;
        var titleSpace = width - m.Gutter * 2 - m.Logo - m.Search - actions - 12;
        Assert.True(titleSpace >= 6 * m.Title);
        Assert.InRange(m.Logo, 40, 84);
        Assert.InRange(m.TabFont, 12, 17);
        Assert.True(m.TabHeight >= 48);
    }

    [Fact]
    public void CompactTabsKeepFullLabelsUntilTextNeedsMoreSpace()
    {
        Assert.False(LayoutMetrics.For(320, 560).ShortTabLabels);
        Assert.True(LayoutMetrics.For(320, 560, 1.3).ShortTabLabels);
        Assert.False(LayoutMetrics.For(600, 960, 1.3).ShortTabLabels);
    }

    [Fact]
    public void LargerWindowsScaleUpButShortLandscapeLimitsHeaderHeight()
    {
        var phone = LayoutMetrics.For(320, 560);
        var tablet = LayoutMetrics.For(800, 1280);
        var landscape = LayoutMetrics.For(800, 360);
        Assert.True(phone.Logo < tablet.Logo);
        Assert.True(phone.Search < tablet.Search);
        Assert.True(phone.TabFont < tablet.TabFont);
        Assert.True(landscape.Title < tablet.Title);
        Assert.True(landscape.Logo < tablet.Logo);
    }
}

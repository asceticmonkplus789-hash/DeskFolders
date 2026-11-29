using DeskFolders.Core.Services;

namespace DeskFolders.Core.Tests;

public class LayoutAndNamingTests
{
    private static readonly Rect Screen = new(0, 0, 1920, 1080);

    [Theory]
    [InlineData(100, 100, 100, 100)]      // 在范围内不变
    [InlineData(-50, -20, 0, 0)]          // 左上越界
    [InlineData(3000, 2000, 1800, 940)]   // 右下越界（副屏被拔掉）
    public void Clamp_KeepsWindowInsideBounds(double x, double y, double ex, double ey)
    {
        var (cx, cy) = LayoutHelper.Clamp(x, y, 120, 140, Screen);
        Assert.Equal(ex, cx);
        Assert.Equal(ey, cy);
    }

    [Fact]
    public void Clamp_WindowLargerThanBounds_PinsToTopLeft()
    {
        var (x, y) = LayoutHelper.Clamp(500, 500, 3000, 3000, Screen);
        Assert.Equal((0d, 0d), (x, y));
    }

    [Fact]
    public void Clamp_SupportsNegativeVirtualScreenOrigin()
    {
        var bounds = new Rect(-1920, 0, 3840, 1080); // 副屏在主屏左侧
        Assert.Equal((-1920d, 0d), LayoutHelper.Clamp(-5000, 0, 100, 100, bounds));
        Assert.Equal((-1000d, 10d), LayoutHelper.Clamp(-1000, 10, 100, 100, bounds));
    }

    [Fact]
    public void CenterAndClamp_CentersPopupOnTile()
    {
        Assert.Equal((400d, 300d), LayoutHelper.CenterAndClamp(600, 500, 400, 400, Screen));
        Assert.Equal((0d, 0d), LayoutHelper.CenterAndClamp(10, 10, 400, 400, Screen));
    }

    [Theory]
    [InlineData("/home/a/Google Chrome.lnk", false, "Google Chrome")]
    [InlineData("/apps/notepad.exe", false, "notepad")]
    [InlineData("/data/项目资料", true, "项目资料")]
    [InlineData("/data/项目资料/", true, "项目资料")]
    [InlineData("/data/v1.2", true, "v1.2")]
    [InlineData("noext", false, "noext")]
    public void FromPath_ProducesFriendlyName(string path, bool isDir, string expected)
        => Assert.Equal(expected, EntryNaming.FromPath(path, isDir));
}

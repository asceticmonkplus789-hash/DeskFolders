namespace DeskFolders.Core.Services;

public readonly record struct Rect(double X, double Y, double Width, double Height)
{
    public double Right => X + Width;
    public double Bottom => Y + Height;
}

public static class LayoutHelper
{
    /// <summary>
    /// 把一个 width×height 的窗口位置限制在 bounds 内（例如拔掉副屏后防止磁贴跑到屏幕外）。
    /// 窗口比 bounds 还大时贴左/上边。
    /// </summary>
    public static (double X, double Y) Clamp(double x, double y, double width, double height, Rect bounds)
    {
        var maxX = Math.Max(bounds.X, bounds.Right - width);
        var maxY = Math.Max(bounds.Y, bounds.Bottom - height);
        return (Math.Clamp(x, bounds.X, maxX), Math.Clamp(y, bounds.Y, maxY));
    }

    /// <summary>以 (centerX, centerY) 为中心放置窗口，并限制在 bounds 内。</summary>
    public static (double X, double Y) CenterAndClamp(double centerX, double centerY, double width, double height, Rect bounds)
        => Clamp(centerX - width / 2, centerY - height / 2, width, height, bounds);
}

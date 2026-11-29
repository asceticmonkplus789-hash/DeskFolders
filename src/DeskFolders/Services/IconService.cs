using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static DeskFolders.Interop.NativeMethods;

namespace DeskFolders.Services;

/// <summary>
/// 获取文件 / 快捷方式 / 文件夹的高清图标。优先使用 IShellItemImageFactory（与资源管理器"大图标"一致），
/// 失败时退回 SHGetFileInfo。结果缓存在内存和 %APPDATA%\DeskFolders\icons\*.png。
/// 必须在 UI 线程调用。
/// </summary>
internal sealed class IconService
{
    /// <summary>提取的像素尺寸。界面上显示 48 DIP，96px 足以覆盖 200% 缩放。</summary>
    public const int PixelSize = 96;

    private readonly Dictionary<string, ImageSource> _memory = new(StringComparer.OrdinalIgnoreCase);

    public static IconService Instance { get; } = new();

    public ImageSource? GetIcon(string path)
    {
        var key = CacheKey(path);
        if (_memory.TryGetValue(key, out var cached)) return cached;

        var image = LoadFromDisk(key) ?? Extract(path);
        if (image is null) return null;

        _memory[key] = image;
        return image;
    }

    /// <summary>清除缓存（托盘菜单"刷新图标"）。</summary>
    public void ClearCache()
    {
        _memory.Clear();
        try
        {
            if (Directory.Exists(AppPaths.IconCacheDirectory))
                Directory.Delete(AppPaths.IconCacheDirectory, recursive: true);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static string CacheKey(string path)
    {
        long stamp = 0;
        try
        {
            if (File.Exists(path)) stamp = File.GetLastWriteTimeUtc(path).Ticks;
        }
        catch { /* 忽略 */ }

        var raw = $"{path.ToLowerInvariant()}|{PixelSize}|{stamp}";
        return Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(raw)));
    }

    private static string CacheFile(string key) => Path.Combine(AppPaths.IconCacheDirectory, key + ".png");

    private static ImageSource? LoadFromDisk(string key)
    {
        var file = CacheFile(key);
        if (!File.Exists(file)) return null;
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.UriSource = new Uri(file);
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    private ImageSource? Extract(string path)
    {
        BitmapSource? bmp = null;
        try
        {
            bmp = ExtractWithShellItem(path) ?? ExtractWithFileInfo(path);
        }
        catch (Exception ex)
        {
            AppPaths.LogError($"提取图标失败: {path}", ex);
        }

        if (bmp is null) return null;
        bmp.Freeze();
        SaveToDisk(CacheKey(path), bmp);
        return bmp;
    }

    private static void SaveToDisk(string key, BitmapSource bmp)
    {
        try
        {
            Directory.CreateDirectory(AppPaths.IconCacheDirectory);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bmp));
            using var fs = File.Create(CacheFile(key));
            encoder.Save(fs);
        }
        catch (Exception ex)
        {
            AppPaths.LogError("保存图标缓存失败", ex);
        }
    }

    private static BitmapSource? ExtractWithShellItem(string path)
    {
        IShellItemImageFactory? factory = null;
        try
        {
            SHCreateItemFromParsingName(path, IntPtr.Zero, typeof(IShellItemImageFactory).GUID, out factory);
            var hr = factory.GetImage(new SIZE(PixelSize, PixelSize), SIIGBF.ResizeToFit | SIIGBF.IconOnly, out var hbitmap);
            if (hr != 0 || hbitmap == IntPtr.Zero) return null;
            try
            {
                return FromHBitmapWithAlpha(hbitmap);
            }
            finally
            {
                DeleteObject(hbitmap);
            }
        }
        catch (Exception)
        {
            return null; // 交给 SHGetFileInfo 兜底
        }
        finally
        {
            if (factory is not null) Marshal.ReleaseComObject(factory);
        }
    }

    /// <summary>
    /// Imaging.CreateBitmapSourceFromHBitmap 会丢掉 alpha 通道（透明区域变黑），这里用 GetDIBits 手动拷贝像素。
    /// 不同类型文件返回的位图有的是预乘 alpha、有的不是，这里根据像素自动判断。
    /// </summary>
    private static BitmapSource? FromHBitmapWithAlpha(IntPtr hbitmap)
    {
        if (GetObject(hbitmap, Marshal.SizeOf<BITMAP>(), out var info) == 0) return null;

        int width = info.bmWidth;
        int height = Math.Abs(info.bmHeight);
        if (width <= 0 || height <= 0) return null;

        var bmi = new BITMAPINFO
        {
            bmiHeader = new BITMAPINFOHEADER
            {
                biSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>(),
                biWidth = width,
                biHeight = -height, // 负数 = 自上而下
                biPlanes = 1,
                biBitCount = 32,
                biCompression = BI_RGB,
            },
            bmiColors = new uint[4],
        };

        int stride = width * 4;
        var pixels = new byte[stride * height];
        var hdc = GetDC(IntPtr.Zero);
        try
        {
            if (GetDIBits(hdc, hbitmap, 0, (uint)height, pixels, ref bmi, DIB_RGB_COLORS) == 0) return null;
        }
        finally
        {
            ReleaseDC(IntPtr.Zero, hdc);
        }

        // 有些图标（老式 24 位）alpha 全为 0，此时视为完全不透明
        bool hasAlpha = false;
        bool premultiplied = true;
        for (int i = 0; i < pixels.Length; i += 4)
        {
            var a = pixels[i + 3];
            if (a != 0) hasAlpha = true;
            // 预乘数据中每个颜色分量都不会大于 alpha
            if (pixels[i] > a || pixels[i + 1] > a || pixels[i + 2] > a) premultiplied = false;
        }
        if (!hasAlpha)
        {
            for (int i = 3; i < pixels.Length; i += 4) pixels[i] = 255;
            premultiplied = false;
        }

        return BitmapSource.Create(width, height, 96, 96,
            premultiplied ? PixelFormats.Pbgra32 : PixelFormats.Bgra32, null, pixels, stride);
    }

    private static BitmapSource? ExtractWithFileInfo(string path)
    {
        var shfi = new SHFILEINFO();
        var result = SHGetFileInfo(path, 0, ref shfi, (uint)Marshal.SizeOf<SHFILEINFO>(), SHGFI_ICON | SHGFI_LARGEICON);
        if (result == IntPtr.Zero || shfi.hIcon == IntPtr.Zero) return null;
        try
        {
            return Imaging.CreateBitmapSourceFromHIcon(shfi.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
        }
        finally
        {
            DestroyIcon(shfi.hIcon);
        }
    }
}

using System.IO;

namespace DeskFolders.Services;

internal static class AppPaths
{
    /// <summary>%APPDATA%\DeskFolders</summary>
    public static string DataDirectory { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DeskFolders");

    public static string IconCacheDirectory => Path.Combine(DataDirectory, "icons");

    public static string ErrorLogPath => Path.Combine(DataDirectory, "error.log");

    public static void LogError(string context, Exception ex)
    {
        try
        {
            Directory.CreateDirectory(DataDirectory);
            File.AppendAllText(ErrorLogPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {context}{Environment.NewLine}{ex}{Environment.NewLine}{Environment.NewLine}");
        }
        catch
        {
            // 记录日志失败时忽略
        }
    }
}

using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using DeskFolders.Core.Models;

namespace DeskFolders.Services;

internal static class AppLauncher
{
    private const int ErrorCancelled = 1223; // 用户在 UAC 提示中点了"否"

    public static bool PathExists(string path) => File.Exists(path) || Directory.Exists(path);

    /// <summary>入口是否已失效：原始文件不存在，或快捷方式指向的本地目标不存在。</summary>
    public static bool IsMissing(AppEntry entry)
    {
        if (!PathExists(entry.Path)) return true;
        var target = entry.TargetPath;
        return !string.IsNullOrEmpty(target)
               && Path.IsPathFullyQualified(target)
               && !target.StartsWith(@"\\", StringComparison.Ordinal) // 网络路径可能暂时不可用，不判失效
               && !PathExists(target);
    }

    /// <summary>启动入口。返回 null 表示成功，否则返回错误信息。</summary>
    public static string? Launch(AppEntry entry, bool asAdmin = false)
    {
        if (!PathExists(entry.Path))
            return $"找不到“{entry.Path}”。\n它可能已被移动或删除。";

        var psi = new ProcessStartInfo(entry.Path) { UseShellExecute = true };
        if (asAdmin) psi.Verb = "runas";

        // 直接启动 exe 时，把工作目录设为 exe 所在目录（很多程序依赖这一点）；.lnk 自带工作目录
        if (string.Equals(Path.GetExtension(entry.Path), ".exe", StringComparison.OrdinalIgnoreCase))
            psi.WorkingDirectory = Path.GetDirectoryName(entry.Path) ?? "";

        try
        {
            using var _ = Process.Start(psi);
            return null;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == ErrorCancelled)
        {
            return null;
        }
        catch (Exception ex)
        {
            AppPaths.LogError($"启动失败: {entry.Path}", ex);
            return $"无法打开“{entry.DisplayName}”：\n{ex.Message}";
        }
    }

    /// <summary>在资源管理器中定位：优先定位快捷方式的目标。</summary>
    public static void OpenLocation(AppEntry entry)
    {
        var path = !string.IsNullOrEmpty(entry.TargetPath) && PathExists(entry.TargetPath) ? entry.TargetPath : entry.Path;
        try
        {
            if (PathExists(path))
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true })?.Dispose();
            else if (Path.GetDirectoryName(path) is { } dir && Directory.Exists(dir))
                Process.Start(new ProcessStartInfo(dir) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex)
        {
            AppPaths.LogError($"打开位置失败: {path}", ex);
        }
    }
}

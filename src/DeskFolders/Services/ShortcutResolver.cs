using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using DeskFolders.Interop;

namespace DeskFolders.Services;

internal sealed record ShortcutInfo(string? TargetPath, string? Arguments, string? WorkingDirectory);

/// <summary>通过 Shell 的 IShellLink 解析 .lnk 快捷方式。必须在 STA 线程（UI 线程）调用。</summary>
internal static class ShortcutResolver
{
    public static bool IsShortcut(string path)
        => string.Equals(Path.GetExtension(path), ".lnk", StringComparison.OrdinalIgnoreCase);

    public static ShortcutInfo? TryResolve(string lnkPath)
    {
        IShellLinkW? link = null;
        try
        {
            link = (IShellLinkW)new ShellLinkCoClass();
            ShellLinkNative.AsPersistFile(link).Load(lnkPath, ShellLinkNative.STGM_READ);

            var target = new StringBuilder(1024);
            link.GetPath(target, target.Capacity, IntPtr.Zero, 0);

            var args = new StringBuilder(2048);
            link.GetArguments(args, args.Capacity);

            var dir = new StringBuilder(1024);
            link.GetWorkingDirectory(dir, dir.Capacity);

            return new ShortcutInfo(NullIfEmpty(target), NullIfEmpty(args), NullIfEmpty(dir));
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or UnauthorizedAccessException or IOException)
        {
            return null;
        }
        finally
        {
            if (link is not null) Marshal.FinalReleaseComObject(link);
        }
    }

    private static string? NullIfEmpty(StringBuilder sb)
    {
        var s = sb.ToString().Trim();
        return s.Length == 0 ? null : Environment.ExpandEnvironmentVariables(s);
    }
}

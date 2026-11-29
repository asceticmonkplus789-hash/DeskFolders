namespace DeskFolders.Core.Services;

public static class EntryNaming
{
    /// <summary>
    /// 根据路径生成默认显示名：文件去掉扩展名（与 Windows 桌面显示一致），文件夹保留名称，盘符根目录显示为 "C:"。
    /// </summary>
    public static string FromPath(string path, bool isDirectory)
    {
        var trimmed = path.TrimEnd('\\', '/');
        if (trimmed.Length == 0) return path;

        var name = isDirectory ? Path.GetFileName(trimmed) : Path.GetFileNameWithoutExtension(trimmed);
        if (string.IsNullOrEmpty(name))
            name = Path.GetFileName(trimmed);
        return string.IsNullOrEmpty(name) ? trimmed : name;
    }
}

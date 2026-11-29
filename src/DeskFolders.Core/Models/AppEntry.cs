namespace DeskFolders.Core.Models;

/// <summary>文件夹中的一个应用入口。</summary>
public sealed class AppEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>显示名称（可由用户重命名）。</summary>
    public string DisplayName { get; set; } = "";

    /// <summary>拖入时的原始路径：.exe / .lnk / .url / 文件夹 / 普通文件。启动时使用它。</summary>
    public string Path { get; set; } = "";

    /// <summary>快捷方式解析出的目标路径（仅用于"打开文件位置"和失效检测），可为空。</summary>
    public string? TargetPath { get; set; }

    /// <summary>快捷方式参数（仅展示用）。</summary>
    public string? Arguments { get; set; }
}

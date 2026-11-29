namespace DeskFolders.Core.Models;

/// <summary>保存到 config.json 的全部状态。</summary>
public sealed class AppConfig
{
    public const int CurrentVersion = 1;

    public int Version { get; set; } = CurrentVersion;

    /// <summary>锁定布局后不能拖动磁贴位置。</summary>
    public bool LockLayout { get; set; }

    /// <summary>是否隐藏所有桌面磁贴（托盘图标仍在）。</summary>
    public bool HideAll { get; set; }

    public List<FolderGroup> Groups { get; set; } = new();

    public static AppConfig CreateDefault() => new()
    {
        Groups = { new FolderGroup { Name = "我的应用", X = 40, Y = 40 } },
    };
}

namespace DeskFolders.Core.Models;

/// <summary>桌面上的一个"文件夹"分组。</summary>
public sealed class FolderGroup
{
    public const int MinColumns = 3;
    public const int MaxColumns = 8;

    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "新建文件夹";

    /// <summary>磁贴左上角位置（WPF 设备无关像素）。</summary>
    public double X { get; set; }
    public double Y { get; set; }

    /// <summary>展开后每行显示的图标数量。</summary>
    public int Columns { get; set; } = 4;

    public List<AppEntry> Items { get; set; } = new();
}

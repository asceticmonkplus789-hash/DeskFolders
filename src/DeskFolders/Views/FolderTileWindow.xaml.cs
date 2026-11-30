using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using DeskFolders.Core.Services;
using DeskFolders.Interop;
using DeskFolders.ViewModels;
using CoreRect = DeskFolders.Core.Services.Rect;
using Forms = System.Windows.Forms;

namespace DeskFolders.Views;

/// <summary>桌面上的文件夹磁贴（折叠态）。</summary>
public partial class FolderTileWindow : Window
{
    public const double TileWidth = 112;
    public const double TileHeight = 136;

    private readonly AppController _controller;
    private readonly DesktopAttacher _attacher;
    private Point? _mouseDown;
    private bool _moved;

    internal FolderTileWindow(AppController controller, FolderGroupViewModel group)
    {
        _controller = controller;
        Group = group;
        InitializeComponent();
        DataContext = group;
        Left = group.Model.X;
        Top = group.Model.Y;

        _attacher = new DesktopAttacher(this);
        _attacher.ExplorerRestarted += (_, _) => _controller.OnExplorerRestarted();
        Loaded += (_, _) => KeepInWorkingArea();
    }

    public FolderGroupViewModel Group { get; }

    /// <summary>由程序主动关闭（删除分组 / 退出），而不是被系统销毁。</summary>
    public bool ClosingByApp { get; set; }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _attacher.Attach();
    }

    /// <summary>重新挂到当前的桌面窗口上，返回是否找到了桌面。</summary>
    public bool Reattach() => _attacher.Reattach();

    /// <summary>当前是否挂在现存的桌面窗口（Progman）上。</summary>
    internal bool IsAttachedToDesktop => _attacher.IsAttached;

    internal void KeepInWorkingArea()
    {
        if (!IsVisible) return;

        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero || !NativeMethods.GetWindowRect(hwnd, out var rect)) return;

        // 窗口矩形和显示器工作区使用同一套屏幕像素坐标，避免用当前 DPI 换算整个桌面。
        // 原显示器断开时，FromHandle 会返回最近的可用显示器。
        var area = Forms.Screen.FromHandle(hwnd).WorkingArea;
        var (x, y) = LayoutHelper.Clamp(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top,
            new CoreRect(area.Left, area.Top, area.Width, area.Height));
        if ((x != rect.Left || y != rect.Top) &&
            !NativeMethods.SetWindowPos(hwnd, IntPtr.Zero, (int)x, (int)y, 0, 0,
                NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE))
            return;

        _controller.UpdatePosition(Group, Left, Top);
    }

    // ------------------------------------------------------------------ 点击 / 拖动位置

    protected override void OnMouseEnter(MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        TileBorder.Background = (System.Windows.Media.Brush)FindResource("TileBackgroundHover");
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        TileBorder.Background = (System.Windows.Media.Brush)FindResource("TileBackground");
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        _mouseDown = e.GetPosition(this);
        _moved = false;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_mouseDown is not { } start || e.LeftButton != MouseButtonState.Pressed || _controller.LockLayout) return;

        var delta = e.GetPosition(this) - start;
        if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance) return;

        _moved = true;
        _mouseDown = null;
        DragMove(); // 阻塞直到松开鼠标
        // 拖出屏幕边缘或拖到任务栏下方时弹回工作区，并保存位置
        KeepInWorkingArea();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        var wasClick = _mouseDown is not null && !_moved;
        _mouseDown = null;
        if (wasClick) _controller.OpenGroup(Group);
    }

    // ------------------------------------------------------------------ 拖放添加

    protected override void OnDragEnter(DragEventArgs e)
    {
        base.OnDragEnter(e);
        UpdateDragEffects(e);
    }

    protected override void OnDragOver(DragEventArgs e)
    {
        base.OnDragOver(e);
        UpdateDragEffects(e);
    }

    protected override void OnDragLeave(DragEventArgs e)
    {
        base.OnDragLeave(e);
        SetDropHighlight(false);
    }

    protected override void OnDrop(DragEventArgs e)
    {
        base.OnDrop(e);
        SetDropHighlight(false);

        if (AppController.GetDraggedEntry(e.Data) is { } entry)
        {
            _controller.MoveEntry(entry, Group);
        }
        else if (AppController.GetDroppedFiles(e.Data) is { } files)
        {
            _controller.AddPaths(Group, files);
        }
        e.Handled = true;
    }

    private void UpdateDragEffects(DragEventArgs e)
    {
        if (AppController.GetDraggedEntry(e.Data) is { } entry)
            e.Effects = Group.Items.Contains(entry) ? DragDropEffects.None : DragDropEffects.Move;
        else if (e.Data.GetDataPresent(DataFormats.FileDrop))
            e.Effects = AppController.ChooseFileDropEffect(e.AllowedEffects);
        else
            e.Effects = DragDropEffects.None;

        SetDropHighlight(e.Effects != DragDropEffects.None);
        e.Handled = true;
    }

    private void SetDropHighlight(bool on)
    {
        TileBorder.BorderBrush = (System.Windows.Media.Brush)FindResource(on ? "DropHighlight" : "TileBorder");
        TileBorder.BorderThickness = new Thickness(on ? 2.5 : 1.5);
    }

    // ------------------------------------------------------------------ 右键菜单

    private void TileMenu_Opened(object sender, RoutedEventArgs e)
    {
        LockMenu.IsChecked = _controller.LockLayout;
        foreach (var item in ColumnsMenu.Items.OfType<MenuItem>())
        {
            item.IsCheckable = true;
            item.IsChecked = item.Tag is string s && int.TryParse(s, out var n) && n == Group.Columns;
        }
    }

    private void Open_Click(object sender, RoutedEventArgs e) => _controller.OpenGroup(Group);

    private void Rename_Click(object sender, RoutedEventArgs e) => _controller.RenameGroup(Group);

    private void Columns_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem { Tag: string s } && int.TryParse(s, out var n)) Group.Columns = n;
    }

    private void Delete_Click(object sender, RoutedEventArgs e) => _controller.DeleteGroup(Group);

    private void NewGroup_Click(object sender, RoutedEventArgs e) => _controller.NewGroup();

    private void Lock_Click(object sender, RoutedEventArgs e) => _controller.LockLayout = LockMenu.IsChecked;
}

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using DeskFolders.Core.Services;
using DeskFolders.ViewModels;
using CoreRect = DeskFolders.Core.Services.Rect;
using Forms = System.Windows.Forms;

namespace DeskFolders.Views;

/// <summary>点击磁贴后弹出的展开面板：显示全部图标，支持单击启动、拖动排序、拖入添加。</summary>
public partial class FolderPopupWindow : Window
{
    private static readonly Duration OpenDuration = TimeSpan.FromMilliseconds(170);
    private static readonly Duration CloseDuration = TimeSpan.FromMilliseconds(120);

    private readonly AppController _controller;
    private readonly FolderTileWindow _tile;
    private bool _closing;
    private bool _closed;
    private Point? _dragStart;
    private AppIconControl? _dragCandidate;
    private AppEntryViewModel? _dragging;

    internal FolderPopupWindow(AppController controller, FolderGroupViewModel group, FolderTileWindow tile)
    {
        _controller = controller;
        _tile = tile;
        Group = group;
        InitializeComponent();
        DataContext = group;

        // 先放在磁贴附近，Loaded 时知道实际大小后再精确居中
        Left = tile.Left;
        Top = tile.Top;

        Loaded += OnLoaded;
        Deactivated += (_, _) => { if (!SuppressAutoClose) CloseAnimated(); };
        ItemsHost.PreviewMouseLeftButtonDown += ItemsHost_PreviewMouseLeftButtonDown;
        ItemsHost.PreviewMouseMove += ItemsHost_PreviewMouseMove;
        ItemsHost.PreviewMouseLeftButtonUp += (_, _) => ResetDragCandidate();
    }

    public FolderGroupViewModel Group { get; }

    /// <summary>为 true 时失去焦点不自动折叠（弹出对话框期间）。</summary>
    public bool SuppressAutoClose { get; set; }

    // ------------------------------------------------------------------ 定位与动画

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        PositionNearTile();
        Animate(1, 1, OpenDuration, new CubicEase { EasingMode = EasingMode.EaseOut });
        Keyboard.Focus(ItemsHost);
    }

    /// <summary>以磁贴中心为中心展开，并限制在磁贴所在显示器的工作区内。</summary>
    private void PositionNearTile()
    {
        var dpi = VisualTreeHelper.GetDpi(_tile);
        var centerX = _tile.Left + _tile.ActualWidth / 2;
        var centerY = _tile.Top + _tile.ActualHeight / 2;

        var screen = Forms.Screen.FromPoint(new System.Drawing.Point(
            (int)(centerX * dpi.DpiScaleX), (int)(centerY * dpi.DpiScaleY)));
        var wa = screen.WorkingArea;
        var bounds = new CoreRect(wa.Left / dpi.DpiScaleX, wa.Top / dpi.DpiScaleY,
            wa.Width / dpi.DpiScaleX, wa.Height / dpi.DpiScaleY);

        var (x, y) = LayoutHelper.CenterAndClamp(centerX, centerY, ActualWidth, ActualHeight, bounds);
        Left = x;
        Top = y;
    }

    private void Animate(double to, double opacity, Duration duration, IEasingFunction easing, EventHandler? completed = null)
    {
        var scaleX = new DoubleAnimation(to, duration) { EasingFunction = easing };
        var scaleY = new DoubleAnimation(to, duration) { EasingFunction = easing };
        var fade = new DoubleAnimation(opacity, duration) { EasingFunction = easing };
        if (completed is not null) fade.Completed += completed;
        Scale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleX);
        Scale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleY);
        BeginAnimation(OpacityProperty, fade);
    }

    /// <summary>带折叠动画地关闭。</summary>
    public void CloseAnimated()
    {
        if (_closing || !IsLoaded) return;
        _closing = true;
        Animate(0.9, 0, CloseDuration, new CubicEase { EasingMode = EasingMode.EaseIn }, (_, _) =>
        {
            if (!_closed) Close();
        });
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        _closing = true;
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        _closing = true;
        _closed = true;
        base.OnClosed(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Key.Escape)
        {
            CloseAnimated();
            e.Handled = true;
        }
    }

    private void TitleBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            Keyboard.Focus(ItemsHost);
            e.Handled = true;
        }
    }

    // ------------------------------------------------------------------ 拖动排序

    private static AppIconControl? FindIcon(object? source)
    {
        var d = source as DependencyObject;
        while (d is not null and not AppIconControl)
            d = d is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
        return d as AppIconControl;
    }

    private void ItemsHost_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _dragCandidate = FindIcon(e.OriginalSource);
        _dragStart = _dragCandidate is null ? null : e.GetPosition(this);
    }

    private void ResetDragCandidate()
    {
        _dragCandidate = null;
        _dragStart = null;
    }

    private void ItemsHost_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (_dragStart is not { } start || _dragCandidate?.Entry is not { } entry || e.LeftButton != MouseButtonState.Pressed)
            return;

        var delta = e.GetPosition(this) - start;
        if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance) return;

        var icon = _dragCandidate;
        ResetDragCandidate();
        icon.CancelPress();

        _dragging = entry;
        icon.IsDragSource = true;
        try
        {
            var data = new DataObject(AppController.EntryDataFormat, entry);
            DragDrop.DoDragDrop(icon, data, DragDropEffects.Move);
        }
        finally
        {
            _dragging = null;
            // 排序过程中容器可能被重新生成，统一恢复所有图标的透明度
            foreach (var c in FindVisualChildren<AppIconControl>(ItemsHost)) c.IsDragSource = false;
            _controller.Save();
        }
    }

    private static IEnumerable<T> FindVisualChildren<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T t) yield return t;
            foreach (var nested in FindVisualChildren<T>(child)) yield return nested;
        }
    }

    // ------------------------------------------------------------------ 拖放

    protected override void OnDragOver(DragEventArgs e)
    {
        base.OnDragOver(e);

        if (AppController.GetDraggedEntry(e.Data) is { } entry)
        {
            e.Effects = DragDropEffects.Move;
            // 像手机一样实时挪位：拖到哪个图标上，就把被拖动的图标移到那个位置
            if (FindIcon(e.OriginalSource)?.Entry is { } target && target != entry)
            {
                var index = Group.Items.IndexOf(target);
                if (index >= 0) _controller.MoveEntry(entry, Group, index);
            }
        }
        else if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = AppController.ChooseFileDropEffect(e.AllowedEffects);
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }
        e.Handled = true;
    }

    protected override void OnDrop(DragEventArgs e)
    {
        base.OnDrop(e);

        if (AppController.GetDraggedEntry(e.Data) is { } entry)
        {
            // 从其他分组拖进来、落在空白处时追加到末尾
            if (!Group.Items.Contains(entry)) _controller.MoveEntry(entry, Group);
        }
        else if (AppController.GetDroppedFiles(e.Data) is { } files)
        {
            var index = FindIcon(e.OriginalSource)?.Entry is { } target ? Group.Items.IndexOf(target) : -1;
            _controller.AddPaths(Group, files, index);
        }
        e.Handled = true;
    }
}

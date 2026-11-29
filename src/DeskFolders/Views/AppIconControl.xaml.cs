using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using DeskFolders.ViewModels;

namespace DeskFolders.Views;

/// <summary>展开面板中的单个应用图标。</summary>
public partial class AppIconControl : UserControl
{
    private AppEntryViewModel? _entry;
    private bool _pressed;

    public AppIconControl()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    internal AppEntryViewModel? Entry => _entry;

    private static AppController Controller => AppController.Instance;

    /// <summary>拖动排序时把正在拖动的图标变淡。</summary>
    public bool IsDragSource
    {
        set => Opacity = value ? 0.35 : 1;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_entry is not null) _entry.PropertyChanged -= OnEntryPropertyChanged;
        _entry = e.NewValue as AppEntryViewModel;
        if (_entry is not null) _entry.PropertyChanged += OnEntryPropertyChanged;
        UpdateMissing();
    }

    private void OnEntryPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppEntryViewModel.IsMissing)) UpdateMissing();
    }

    private void UpdateMissing()
    {
        var missing = _entry?.IsMissing == true;
        Img.Opacity = missing ? 0.4 : 1;
        MissingBadge.Visibility = missing ? Visibility.Visible : Visibility.Collapsed;
    }

    protected override void OnMouseEnter(MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        Bd.Background = (Brush)FindResource("ItemHover");
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        _pressed = false;
        Bd.Background = Brushes.Transparent;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        _pressed = true;
        Bd.Background = (Brush)FindResource("ItemPressed");
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        Bd.Background = IsMouseOver ? (Brush)FindResource("ItemHover") : Brushes.Transparent;
        // 单击启动（像手机一样）；拖动排序结束时 _pressed 已被父窗口清除
        if (_pressed && _entry is not null)
        {
            _pressed = false;
            e.Handled = true;
            Controller.Launch(_entry);
        }
    }

    /// <summary>开始拖动时由面板调用，避免松开鼠标时误触发启动。</summary>
    internal void CancelPress()
    {
        _pressed = false;
        Bd.Background = Brushes.Transparent;
    }

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        if (_entry is not null) Controller.Launch(_entry);
    }

    private void RunAsAdmin_Click(object sender, RoutedEventArgs e)
    {
        if (_entry is not null) Controller.Launch(_entry, asAdmin: true);
    }

    private void OpenLocation_Click(object sender, RoutedEventArgs e)
    {
        if (_entry is not null) Controller.OpenLocation(_entry);
    }

    private void Rename_Click(object sender, RoutedEventArgs e)
    {
        if (_entry is not null) Controller.RenameEntry(_entry);
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (_entry is not null) Controller.RemoveEntry(_entry);
    }
}

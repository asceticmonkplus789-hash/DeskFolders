using System.Collections.ObjectModel;
using System.Collections.Specialized;
using DeskFolders.Core.Models;

namespace DeskFolders.ViewModels;

public sealed class FolderGroupViewModel : ObservableObject
{
    public const int PreviewCount = 9;
    public const double CellWidth = 92;

    public FolderGroupViewModel(FolderGroup model)
    {
        Model = model;
        Items = new ObservableCollection<AppEntryViewModel>(model.Items.Select(i => new AppEntryViewModel(i)));
        Items.CollectionChanged += OnItemsChanged;
    }

    public FolderGroup Model { get; }

    public ObservableCollection<AppEntryViewModel> Items { get; }

    /// <summary>磁贴上 3×3 预览的前 9 个。</summary>
    public IEnumerable<AppEntryViewModel> PreviewItems => Items.Take(PreviewCount).ToList();

    public bool IsEmpty => Items.Count == 0;

    public string Name
    {
        get => Model.Name;
        set
        {
            if (Model.Name == value) return;
            Model.Name = value;
            OnPropertyChanged();
        }
    }

    public int Columns
    {
        get => Model.Columns;
        set
        {
            value = Math.Clamp(value, FolderGroup.MinColumns, FolderGroup.MaxColumns);
            if (Model.Columns == value) return;
            Model.Columns = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(PanelWidth));
        }
    }

    /// <summary>展开面板中图标区宽度 = 列数 × 单元格宽度。</summary>
    public double PanelWidth => Columns * CellWidth;

    private void OnItemsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        // 保持模型列表与界面顺序一致
        Model.Items.Clear();
        Model.Items.AddRange(Items.Select(i => i.Model));
        OnPropertyChanged(nameof(PreviewItems));
        OnPropertyChanged(nameof(IsEmpty));
    }
}

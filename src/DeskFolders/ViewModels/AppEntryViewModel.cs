using System.Windows.Media;
using System.Windows.Threading;
using DeskFolders.Core.Models;
using DeskFolders.Services;

namespace DeskFolders.ViewModels;

public sealed class AppEntryViewModel : ObservableObject
{
    private ImageSource? _icon;
    private bool _iconRequested;
    private bool _isMissing;

    public AppEntryViewModel(AppEntry model)
    {
        Model = model;
        RefreshMissing();
    }

    public AppEntry Model { get; }

    public string DisplayName
    {
        get => Model.DisplayName;
        set
        {
            if (Model.DisplayName == value) return;
            Model.DisplayName = value;
            OnPropertyChanged();
        }
    }

    public string ToolTip =>
        string.IsNullOrEmpty(Model.TargetPath) || Model.TargetPath == Model.Path
            ? Model.Path
            : $"{Model.Path}\n→ {Model.TargetPath}";

    /// <summary>首次绑定时在后台优先级加载图标，避免启动时卡住界面。</summary>
    public ImageSource? Icon
    {
        get
        {
            if (!_iconRequested)
            {
                _iconRequested = true;
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, () =>
                {
                    _icon = IconService.Instance.GetIcon(Model.Path);
                    OnPropertyChanged(nameof(Icon));
                });
            }
            return _icon;
        }
    }

    public bool IsMissing
    {
        get => _isMissing;
        private set => SetField(ref _isMissing, value);
    }

    public void RefreshMissing() => IsMissing = AppLauncher.IsMissing(Model);

    public void ReloadIcon()
    {
        _iconRequested = false;
        _icon = null;
        OnPropertyChanged(nameof(Icon));
    }
}

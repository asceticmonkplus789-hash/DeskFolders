using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using DeskFolders.Core.Models;
using DeskFolders.Core.Services;
using DeskFolders.Services;
using DeskFolders.ViewModels;
using DeskFolders.Views;
using Microsoft.Win32;
using CoreRect = DeskFolders.Core.Services.Rect;

namespace DeskFolders;

/// <summary>应用的核心控制器：持有配置、所有分组、桌面磁贴窗口、展开面板和托盘。</summary>
internal sealed class AppController : IDisposable
{
    /// <summary>应用内拖动图标时使用的剪贴板格式。</summary>
    public const string EntryDataFormat = "DeskFolders.AppEntry";

    private const int MaxTileRecreations = 20;

    /// <summary>资源管理器重启后每秒尝试重新挂接一次，最多尝试的次数（约 30 秒）。</summary>
    private const int MaxReattachAttempts = 30;

    private readonly ConfigStore _store = new(AppPaths.DataDirectory);
    private readonly Dictionary<FolderGroupViewModel, FolderTileWindow> _tiles = new();
    private readonly DispatcherTimer _explorerRestartTimer;
    private readonly DispatcherTimer _attachWatchdog;
    private AppConfig _config = AppConfig.CreateDefault();
    private FolderPopupWindow? _popup;
    private TrayIconService? _tray;
    private bool _shuttingDown;
    private bool _disposed;
    private int _tileRecreations;
    private int _reattachAttempts;

    public AppController()
    {
        // 资源管理器重启后，新的 Progman 可能要过几秒才出现，所以每秒重试直到全部挂上
        _explorerRestartTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _explorerRestartTimer.Tick += (_, _) =>
        {
            if (ReattachVisibleTiles() || ++_reattachAttempts >= MaxReattachAttempts)
                _explorerRestartTimer.Stop();
        };

        // 看门狗：即使没收到 TaskbarCreated（例如资源管理器崩溃），也能在 10 秒内重新挂到新的桌面上
        _attachWatchdog = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
        _attachWatchdog.Tick += (_, _) =>
        {
            if (_shuttingDown || _explorerRestartTimer.IsEnabled) return;
            foreach (var tile in _tiles.Values)
            {
                if (tile.IsVisible && !tile.IsAttachedToDesktop) tile.Reattach();
            }
        };
    }

    public static AppController Instance { get; private set; } = null!;

    public List<FolderGroupViewModel> Groups { get; } = new();

    public bool LockLayout
    {
        get => _config.LockLayout;
        set { _config.LockLayout = value; Save(); }
    }

    public bool HideAll => _config.HideAll;

    // ------------------------------------------------------------------ 生命周期

    public void Start()
    {
        Instance = this;
        var firstRun = !_store.Exists;
        _config = _store.Load();

        foreach (var model in _config.Groups)
            AddGroupViewModel(model);

        foreach (var g in Groups)
            CreateTile(g);

        _tray = new TrayIconService(this);
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        _attachWatchdog.Start();

        try { AutoStartService.RefreshPathIfEnabled(); }
        catch (Exception ex) { AppPaths.LogError("刷新自启路径失败", ex); }

        if (firstRun)
        {
            Save();
            _tray.ShowBalloon("DeskFolders 已启动", "把应用、快捷方式或文件夹拖到桌面上的“我的应用”里即可添加。右键托盘图标可新建文件夹。");
        }
    }

    public void Exit()
    {
        if (_shuttingDown) return;
        _shuttingDown = true;

        _popup?.Close();
        foreach (var tile in _tiles.Values.ToList())
        {
            tile.ClosingByApp = true;
            tile.Close();
        }
        _tiles.Clear();

        Dispose();
        Application.Current.Shutdown();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _shuttingDown = true;
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        _attachWatchdog.Stop();
        _explorerRestartTimer.Stop();
        try { _store.Save(_config); }
        catch (Exception ex) { AppPaths.LogError("退出时保存配置失败", ex); }
        _store.Dispose();
        _tray?.Dispose();
        _tray = null;
    }

    public void Save()
    {
        if (_disposed) return;
        try { _store.ScheduleSave(_config); }
        catch (Exception ex) { AppPaths.LogError("保存配置失败", ex); }
    }

    // ------------------------------------------------------------------ 磁贴

    private FolderGroupViewModel AddGroupViewModel(FolderGroup model)
    {
        var vm = new FolderGroupViewModel(model);
        vm.PropertyChanged += (_, _) => Save();
        vm.Items.CollectionChanged += (_, _) => Save();
        Groups.Add(vm);
        return vm;
    }

    private void CreateTile(FolderGroupViewModel group)
    {
        var bounds = new CoreRect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        var (x, y) = LayoutHelper.Clamp(group.Model.X, group.Model.Y,
            FolderTileWindow.TileWidth, FolderTileWindow.TileHeight, bounds);
        group.Model.X = x;
        group.Model.Y = y;

        var tile = new FolderTileWindow(this, group);
        tile.Closed += OnTileClosed;
        _tiles[group] = tile;
        if (!_config.HideAll) tile.Show();
    }

    /// <summary>
    /// 资源管理器崩溃/重启时，被 Progman 拥有的磁贴窗口可能随之被系统销毁，这里自动重建。
    /// </summary>
    private void OnTileClosed(object? sender, EventArgs e)
    {
        if (sender is not FolderTileWindow tile || _shuttingDown || tile.ClosingByApp) return;

        var group = tile.Group;
        if (_tiles.TryGetValue(group, out var current) && current == tile) _tiles.Remove(group);
        if (!Groups.Contains(group) || ++_tileRecreations > MaxTileRecreations) return;

        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            if (!_shuttingDown && Groups.Contains(group) && !_tiles.ContainsKey(group))
                CreateTile(group);
        };
        timer.Start();
    }

    public void OnExplorerRestarted()
    {
        _reattachAttempts = 0;
        _explorerRestartTimer.Stop();
        _explorerRestartTimer.Start();
    }

    /// <summary>重新挂接所有可见磁贴。返回是否全部挂接成功（隐藏的磁贴在重新显示时会自行挂接）。</summary>
    private bool ReattachVisibleTiles()
    {
        var allAttached = true;
        foreach (var tile in _tiles.Values)
        {
            if (!tile.IsVisible) continue;
            if (!tile.Reattach()) allAttached = false;
        }
        return allAttached;
    }

    public void UpdatePosition(FolderGroupViewModel group, double left, double top)
    {
        var x = Math.Round(left);
        var y = Math.Round(top);
        if (group.Model.X == x && group.Model.Y == y) return;

        group.Model.X = x;
        group.Model.Y = y;
        Save();
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            if (_shuttingDown) return;

            _popup?.Close();
            foreach (var tile in _tiles.Values) tile.KeepInWorkingArea();
        });
    }

    public void SetHideAll(bool hide)
    {
        _config.HideAll = hide;
        if (hide) _popup?.CloseAnimated();
        foreach (var tile in _tiles.Values)
        {
            if (hide) tile.Hide();
            else
            {
                tile.Show();
                tile.Reattach();
                tile.KeepInWorkingArea();
            }
        }
        Save();
    }

    public void ShowAll() => SetHideAll(false);

    // ------------------------------------------------------------------ 分组

    public void NewGroup()
    {
        if (_config.HideAll) SetHideAll(false);

        var area = SystemParameters.WorkArea;
        // 从左上角开始依次向下/向右排，避免与已有磁贴重叠
        double x = area.Left + 40, y = area.Top + 40;
        var step = FolderTileWindow.TileHeight + 16;
        for (int i = 0; i < 200 && Groups.Any(g => Math.Abs(g.Model.X - x) < 60 && Math.Abs(g.Model.Y - y) < 60); i++)
        {
            y += step;
            if (y + FolderTileWindow.TileHeight > area.Bottom)
            {
                y = area.Top + 40;
                x += FolderTileWindow.TileWidth + 16;
            }
        }

        var model = new FolderGroup { Name = "新建文件夹", X = x, Y = y };
        _config.Groups.Add(model);
        var vm = AddGroupViewModel(model);
        CreateTile(vm);
        Save();

        RenameGroup(vm);
    }

    public void RenameGroup(FolderGroupViewModel group)
    {
        var name = Prompt("重命名文件夹", "文件夹名称：", group.Name);
        if (name is not null) group.Name = name.Trim();
    }

    public void DeleteGroup(FolderGroupViewModel group)
    {
        if (group.Items.Count > 0)
        {
            var result = ShowMessage($"删除文件夹“{group.Name}”？\n其中的 {group.Items.Count} 个图标入口会被移除（不会删除原程序或快捷方式）。",
                MessageBoxButton.OKCancel, MessageBoxImage.Warning);
            if (result != MessageBoxResult.OK) return;
        }

        if (_popup?.Group == group) _popup.Close();
        Groups.Remove(group);
        _config.Groups.Remove(group.Model);
        if (_tiles.Remove(group, out var tile))
        {
            tile.ClosingByApp = true;
            tile.Close();
        }
        Save();
    }

    public void OpenGroup(FolderGroupViewModel group)
    {
        if (_popup is { } existing)
        {
            var same = existing.Group == group;
            existing.Close();
            if (same) return; // 再次点击同一个磁贴 = 折叠
        }

        if (!_tiles.TryGetValue(group, out var tile)) return;

        foreach (var item in group.Items) item.RefreshMissing();

        var popup = new FolderPopupWindow(this, group, tile);
        popup.Closed += (_, _) => { if (_popup == popup) _popup = null; };
        _popup = popup;
        popup.Show();
        popup.Activate();
    }

    // ------------------------------------------------------------------ 图标入口

    /// <summary>从拖放数据中取出应用内拖动的图标（外部拖入时返回 null）。</summary>
    public static AppEntryViewModel? GetDraggedEntry(IDataObject data)
        => data.GetDataPresent(EntryDataFormat) ? data.GetData(EntryDataFormat) as AppEntryViewModel : null;

    public static string[]? GetDroppedFiles(IDataObject data)
        => data.GetDataPresent(DataFormats.FileDrop) ? data.GetData(DataFormats.FileDrop) as string[] : null;

    /// <summary>外部文件拖入时选择光标效果：优先"链接"，其次"复制"（必须是拖动源允许的效果，否则无法放下）。</summary>
    public static DragDropEffects ChooseFileDropEffect(DragDropEffects allowed)
    {
        if (allowed.HasFlag(DragDropEffects.Link)) return DragDropEffects.Link;
        if (allowed.HasFlag(DragDropEffects.Copy)) return DragDropEffects.Copy;
        if (allowed.HasFlag(DragDropEffects.Move)) return DragDropEffects.Move;
        return DragDropEffects.None;
    }

    public FolderGroupViewModel? FindGroup(AppEntryViewModel entry) => Groups.FirstOrDefault(g => g.Items.Contains(entry));

    /// <summary>添加拖入的路径。index &lt; 0 表示追加到末尾。返回实际添加的数量。</summary>
    public int AddPaths(FolderGroupViewModel group, IEnumerable<string> paths, int index = -1)
    {
        int added = 0;
        foreach (var raw in paths)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            string path;
            try { path = Path.GetFullPath(raw); }
            catch { continue; }

            if (group.Items.Any(i => string.Equals(i.Model.Path, path, StringComparison.OrdinalIgnoreCase))) continue;

            var isDir = Directory.Exists(path);
            if (!isDir && !File.Exists(path)) continue;

            var entry = new AppEntry
            {
                Path = path,
                DisplayName = EntryNaming.FromPath(path, isDir),
            };

            if (!isDir && ShortcutResolver.IsShortcut(path) && ShortcutResolver.TryResolve(path) is { } info)
            {
                entry.TargetPath = info.TargetPath;
                entry.Arguments = info.Arguments;
            }

            var vm = new AppEntryViewModel(entry);
            if (index < 0 || index > group.Items.Count) group.Items.Add(vm);
            else group.Items.Insert(index++, vm);
            added++;
        }
        return added;
    }

    /// <summary>把图标移动到某个分组的 index 位置（同组内即为排序）。</summary>
    public void MoveEntry(AppEntryViewModel entry, FolderGroupViewModel target, int index = -1)
    {
        var source = FindGroup(entry);
        if (source is null) return;

        if (source == target)
        {
            var from = source.Items.IndexOf(entry);
            var to = index < 0 ? source.Items.Count - 1 : Math.Min(index, source.Items.Count - 1);
            if (from != to) source.Items.Move(from, to);
            return;
        }

        source.Items.Remove(entry);
        if (index < 0 || index > target.Items.Count) target.Items.Add(entry);
        else target.Items.Insert(index, entry);
    }

    public void RemoveEntry(AppEntryViewModel entry) => FindGroup(entry)?.Items.Remove(entry);

    public void RenameEntry(AppEntryViewModel entry)
    {
        var name = Prompt("重命名", "显示名称：", entry.DisplayName);
        if (name is null) return;
        entry.DisplayName = string.IsNullOrWhiteSpace(name)
            ? EntryNaming.FromPath(entry.Model.Path, Directory.Exists(entry.Model.Path))
            : name.Trim();
        Save();
    }

    public void Launch(AppEntryViewModel entry, bool asAdmin = false)
    {
        var error = AppLauncher.Launch(entry.Model, asAdmin);
        entry.RefreshMissing();
        if (error is null)
        {
            _popup?.CloseAnimated();
            return;
        }

        var result = ShowMessage(error + "\n\n是否从文件夹中移除这个图标？", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (result == MessageBoxResult.Yes) RemoveEntry(entry);
    }

    public void OpenLocation(AppEntryViewModel entry)
    {
        AppLauncher.OpenLocation(entry.Model);
        _popup?.CloseAnimated();
    }

    public void RefreshIcons()
    {
        IconService.Instance.ClearCache();
        foreach (var item in Groups.SelectMany(g => g.Items))
        {
            item.RefreshMissing();
            item.ReloadIcon();
        }
    }

    public void OpenDataFolder()
    {
        Directory.CreateDirectory(AppPaths.DataDirectory);
        Process.Start(new ProcessStartInfo(AppPaths.DataDirectory) { UseShellExecute = true })?.Dispose();
    }

    // ------------------------------------------------------------------ 对话框

    private Window? DialogOwner => _popup is { IsVisible: true } p ? p : null;

    /// <summary>弹出对话框期间，展开面板不要因失去焦点而折叠。</summary>
    private T WithDialog<T>(Func<Window?, T> show)
    {
        var popup = _popup;
        if (popup is not null) popup.SuppressAutoClose = true;
        try
        {
            return show(DialogOwner);
        }
        finally
        {
            if (popup is not null)
            {
                popup.SuppressAutoClose = false;
                if (popup.IsVisible) popup.Activate();
            }
        }
    }

    public string? Prompt(string title, string label, string initial)
        => WithDialog(owner => InputDialog.Show(owner, title, label, initial));

    public MessageBoxResult ShowMessage(string text, MessageBoxButton buttons, MessageBoxImage image)
        => WithDialog(owner => owner is null
            ? MessageBox.Show(text, "DeskFolders", buttons, image)
            : MessageBox.Show(owner, text, "DeskFolders", buttons, image));
}

using System.Windows;
using Forms = System.Windows.Forms;

namespace DeskFolders.Services;

/// <summary>系统托盘图标和菜单（使用 WinForms 的 NotifyIcon，资源管理器重启后会自动重新添加）。</summary>
internal sealed class TrayIconService : IDisposable
{
    private readonly AppController _controller;
    private readonly Forms.NotifyIcon _icon;
    private readonly Forms.ToolStripMenuItem _showItem;
    private readonly Forms.ToolStripMenuItem _lockItem;
    private readonly Forms.ToolStripMenuItem _autoStartItem;

    public TrayIconService(AppController controller)
    {
        _controller = controller;

        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("新建文件夹", null, (_, _) => _controller.NewGroup());
        menu.Items.Add(new Forms.ToolStripSeparator());

        _showItem = new Forms.ToolStripMenuItem("在桌面上显示", null, (_, _) => _controller.SetHideAll(!_controller.HideAll));
        _lockItem = new Forms.ToolStripMenuItem("锁定布局", null, (_, _) => _controller.LockLayout = !_controller.LockLayout);
        _autoStartItem = new Forms.ToolStripMenuItem("开机自动启动", null, (_, _) => ToggleAutoStart());
        menu.Items.Add(_showItem);
        menu.Items.Add(_lockItem);
        menu.Items.Add(_autoStartItem);

        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("刷新图标", null, (_, _) => _controller.RefreshIcons());
        menu.Items.Add("打开配置目录", null, (_, _) => _controller.OpenDataFolder());
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("退出", null, (_, _) => _controller.Exit());

        menu.Opening += (_, _) =>
        {
            _showItem.Checked = !_controller.HideAll;
            _lockItem.Checked = _controller.LockLayout;
            try { _autoStartItem.Checked = AutoStartService.IsEnabled; }
            catch { _autoStartItem.Checked = false; }
        };

        _icon = new Forms.NotifyIcon
        {
            Text = "DeskFolders 桌面文件夹",
            Icon = LoadIcon(),
            ContextMenuStrip = menu,
            Visible = true,
        };
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left) _controller.ShowAll();
        };
    }

    public void ShowBalloon(string title, string text)
        => _icon.ShowBalloonTip(8000, title, text, Forms.ToolTipIcon.Info);

    private void ToggleAutoStart()
    {
        try
        {
            AutoStartService.SetEnabled(!AutoStartService.IsEnabled);
        }
        catch (Exception ex)
        {
            AppPaths.LogError("设置开机自启失败", ex);
            _controller.ShowMessage("设置开机自启失败：\n" + ex.Message, MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static System.Drawing.Icon LoadIcon()
    {
        var info = Application.GetResourceStream(new Uri("pack://application:,,,/Resources/app.ico"));
        if (info is null) return System.Drawing.SystemIcons.Application;
        using var stream = info.Stream;
        return new System.Drawing.Icon(stream, Forms.SystemInformation.SmallIconSize);
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.ContextMenuStrip?.Dispose();
        _icon.Icon?.Dispose();
        _icon.Dispose();
    }
}

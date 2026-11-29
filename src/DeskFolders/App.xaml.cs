using System.Threading;
using System.Windows;
using System.Windows.Threading;
using DeskFolders.Services;

namespace DeskFolders;

public partial class App : Application
{
    private Mutex? _mutex;
    private bool _ownsMutex;
    private AppController? _controller;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _mutex = new Mutex(true, @"Local\DeskFolders.SingleInstance", out _ownsMutex);
        if (!_ownsMutex)
        {
            MessageBox.Show("DeskFolders 已经在运行，可以在任务栏右下角的系统托盘中找到它。", "DeskFolders",
                MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex) AppPaths.LogError("未处理的异常", ex);
        };

        try
        {
            _controller = new AppController();
            _controller.Start();
        }
        catch (Exception ex)
        {
            AppPaths.LogError("启动失败", ex);
            MessageBox.Show($"DeskFolders 启动失败：{ex.Message}\n\n详细信息：{AppPaths.ErrorLogPath}", "DeskFolders",
                MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _controller?.Dispose();
        if (_ownsMutex) _mutex?.ReleaseMutex();
        _mutex?.Dispose();
        base.OnExit(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        AppPaths.LogError("界面线程异常", e.Exception);
        e.Handled = true;
        MessageBox.Show($"发生错误：{e.Exception.Message}\n\n详细信息已记录到：\n{AppPaths.ErrorLogPath}",
            "DeskFolders", MessageBoxButton.OK, MessageBoxImage.Error);
    }
}

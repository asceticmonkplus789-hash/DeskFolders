using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using static DeskFolders.Interop.NativeMethods;

namespace DeskFolders.Interop;

/// <summary>
/// 把 WPF 窗口"钉"在桌面层：
/// 1. WS_EX_TOOLWINDOW —— 不出现在任务栏 / Alt+Tab / 任务视图；
/// 2. 所有者设为桌面窗口 Progman —— "显示桌面"(Win+D) 会把桌面提到前面，被它拥有的窗口跟着一起显示；
/// 3. 拦截 WM_WINDOWPOSCHANGING 强制放在 Z 序最底部 —— 永远在普通窗口之下，点击也不会盖住其他窗口。
/// 资源管理器重启后 Progman 句柄会变，收到 "TaskbarCreated" 广播时调用 <see cref="Reattach"/>。
/// </summary>
internal sealed class DesktopAttacher
{
    private static readonly int TaskbarCreatedMessage = RegisterWindowMessage("TaskbarCreated");

    private readonly Window _window;
    private IntPtr _hwnd;

    public DesktopAttacher(Window window)
    {
        _window = window;
    }

    /// <summary>资源管理器重启（任务栏重建）时触发。</summary>
    public event EventHandler? ExplorerRestarted;

    public void Attach()
    {
        _hwnd = new WindowInteropHelper(_window).EnsureHandle();

        var ex = GetWindowLongPtr(_hwnd, GWL_EXSTYLE).ToInt64();
        ex |= WS_EX_TOOLWINDOW;
        ex &= ~WS_EX_APPWINDOW;
        SetWindowLongPtr(_hwnd, GWL_EXSTYLE, new IntPtr(ex));

        HwndSource.FromHwnd(_hwnd)?.AddHook(WndProc);
        Reattach();
    }

    /// <summary>重新设置所有者为当前的 Progman 并沉到底部。返回是否找到了桌面窗口。</summary>
    public bool Reattach()
    {
        if (_hwnd == IntPtr.Zero) return false;

        var progman = FindWindow("Progman", null);
        if (progman != IntPtr.Zero)
            SetWindowLongPtr(_hwnd, GWLP_HWNDPARENT, progman);

        SendToBottom();
        return progman != IntPtr.Zero;
    }

    /// <summary>
    /// 所有者是否仍是当前的 Progman。资源管理器重启后旧 Progman 被销毁、新 Progman 句柄不同，此时返回 false。
    /// </summary>
    public bool IsAttached
    {
        get
        {
            if (_hwnd == IntPtr.Zero) return false;
            var progman = FindWindow("Progman", null);
            return progman != IntPtr.Zero && GetWindow(_hwnd, GW_OWNER) == progman;
        }
    }

    public void SendToBottom()
    {
        if (_hwnd == IntPtr.Zero) return;
        SetWindowPos(_hwnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }

    private static bool IsDesktopForeground()
    {
        var fg = GetForegroundWindow();
        if (fg == IntPtr.Zero) return false;
        var sb = new System.Text.StringBuilder(32);
        GetClassName(fg, sb, sb.Capacity);
        var cls = sb.ToString();
        return cls is "Progman" or "WorkerW";
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_WINDOWPOSCHANGING && lParam != IntPtr.Zero)
        {
            var pos = Marshal.PtrToStructure<WINDOWPOS>(lParam);
            // 桌面处于前台（例如刚按了 Win+D）时由系统决定层级，以免和"显示桌面"的动作冲突
            if ((pos.flags & SWP_NOZORDER) == 0 && pos.hwndInsertAfter != HWND_BOTTOM && !IsDesktopForeground())
            {
                pos.hwndInsertAfter = HWND_BOTTOM;
                Marshal.StructureToPtr(pos, lParam, false);
            }
        }
        else if (msg == TaskbarCreatedMessage && TaskbarCreatedMessage != 0)
        {
            ExplorerRestarted?.Invoke(this, EventArgs.Empty);
        }

        return IntPtr.Zero;
    }
}

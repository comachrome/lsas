using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace LightSteamAccountSwitcher.Windows;

public class TrayIconHelper : ITrayIconHelper
{
    private const int WM_USER = 0x0400;
    public const int WM_TRAYICON = WM_USER + 0x0100;

    private const int NIM_ADD = 0x00000000;
    private const int NIM_MODIFY = 0x00000001;
    private const int NIM_DELETE = 0x00000002;

    private const int NIF_MESSAGE = 0x00000001;
    private const int NIF_ICON = 0x00000002;
    private const int NIF_TIP = 0x00000004;
    private const int NIF_INFO = 0x00000010;

    private const int WM_LBUTTONUP = 0x0202;
    private const int WM_LBUTTONDBLCLK = 0x0203;
    private const int WM_RBUTTONUP = 0x0205;

    public event EventHandler? TrayIconClicked;
    public event EventHandler? TrayIconRightClicked;

    // Broadcast to all top-level windows when Explorer (and the taskbar) starts again.
    private static readonly int WM_TASKBARCREATED = RegisterWindowMessage("TaskbarCreated");

    private IntPtr _hWnd;
    private bool _isCreated;
    private bool _wantIcon; // icon requested and not hidden; survives Explorer restarts and early-boot failures
    private string _tooltipText = string.Empty;
    private const int IconId = 1001;
    private static Icon? _appIcon;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATA
    {
        public int cbSize;
        public IntPtr hWnd;
        public int uID;
        public int uFlags;
        public int uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szTip;
        public int dwState;
        public int dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string szInfo;
        public int uTimeoutOrVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string szInfoTitle;
        public int dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIcon(int dwMessage, ref NOTIFYICONDATA lpData);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int RegisterWindowMessage(string lpString);

    public void Initialize(IntPtr windowHandle, string tooltipText)
    {
        _hWnd = windowHandle;
        _tooltipText = tooltipText;
        _wantIcon = true;
        AddIcon();
    }

    private void AddIcon()
    {
        var iconHandle = GetAppIconHandle();
        var tooltipText = _tooltipText;

        var nid = new NOTIFYICONDATA
        {
            cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
            hWnd = _hWnd,
            uID = IconId,
            uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP,
            uCallbackMessage = WM_TRAYICON,
            hIcon = iconHandle,
            szTip = tooltipText.Length > 127 ? tooltipText[..127] : tooltipText
        };

        if (Shell_NotifyIcon(NIM_ADD, ref nid))
        {
            _isCreated = true;
        }
    }

    public void Show()
    {
        if (!_isCreated) return;
        var nid = new NOTIFYICONDATA
        {
            cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
            hWnd = _hWnd,
            uID = IconId,
            uFlags = NIF_ICON,
            hIcon = GetAppIconHandle()
        };
        Shell_NotifyIcon(NIM_MODIFY, ref nid);
    }

    public void Hide()
    {
        _wantIcon = false;
        if (!_isCreated) return;
        var nid = new NOTIFYICONDATA
        {
            cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
            hWnd = _hWnd,
            uID = IconId
        };
        Shell_NotifyIcon(NIM_DELETE, ref nid);
        _isCreated = false;
        _wantIcon = false;
    }

    public void ShowBalloon(string title, string text)
    {
        if (!_isCreated) return;
        var nid = new NOTIFYICONDATA
        {
            cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
            hWnd = _hWnd,
            uID = IconId,
            uFlags = NIF_INFO,
            szInfoTitle = title.Length > 63 ? title[..63] : title,
            szInfo = text.Length > 255 ? text[..255] : text,
            dwInfoFlags = 1 // NIIF_INFO
        };
        Shell_NotifyIcon(NIM_MODIFY, ref nid);
    }

    public IntPtr ProcessWindowMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_TASKBARCREATED && WM_TASKBARCREATED != 0 && _wantIcon)
        {
            // Explorer restarted and dropped every notification icon: register ours again.
            AddIcon();
            return IntPtr.Zero;
        }

        if (msg == WM_TRAYICON && wParam.ToInt32() == IconId)
        {
            var l = lParam.ToInt32();
            if (l == WM_LBUTTONUP || l == WM_LBUTTONDBLCLK)
            {
                TrayIconClicked?.Invoke(this, EventArgs.Empty);
                handled = true;
            }
            else if (l == WM_RBUTTONUP)
            {
                TrayIconRightClicked?.Invoke(this, EventArgs.Empty);
                handled = true;
            }
        }
        return IntPtr.Zero;
    }

    private static IntPtr GetAppIconHandle()
    {
        if (_appIcon != null)
        {
            return _appIcon.Handle;
        }

        try
        {
            var exePath = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(exePath) && System.IO.File.Exists(exePath))
            {
                _appIcon = Icon.ExtractAssociatedIcon(exePath);
                if (_appIcon != null)
                {
                    return _appIcon.Handle;
                }
            }
        }
        catch { }

        try
        {
            if (System.Windows.Application.Current != null)
            {
                var sri = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Assets/LSAS.ico"));
                if (sri?.Stream != null)
                {
                    _appIcon = new Icon(sri.Stream);
                    return _appIcon.Handle;
                }
            }
        }
        catch { }

        return SystemIcons.Application.Handle;
    }

    public void Dispose()
    {
        Hide();
        _appIcon?.Dispose();
        _appIcon = null;
    }
}

using System.Runtime.InteropServices;
using SnapShelf.Core.Models;
using SnapShelf.Core.Services;

namespace SnapShelf.App.Interop;

[StructLayout(LayoutKind.Sequential)]
public struct POINT
{
    public int X;
    public int Y;
}

[StructLayout(LayoutKind.Sequential)]
public struct RECT
{
    public int Left;
    public int Top;
    public int Right;
    public int Bottom;
}

[StructLayout(LayoutKind.Sequential)]
internal struct MSLLHOOKSTRUCT
{
    public POINT pt;
    public uint mouseData;
    public uint flags;
    public uint time;
    public nuint dwExtraInfo;
}

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
internal struct MONITORINFO
{
    public uint cbSize;
    public RECT rcMonitor;
    public RECT rcWork;
    public uint dwFlags;
}

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
internal struct NOTIFYICONDATA
{
    public uint cbSize;
    public nint hWnd;
    public uint uID;
    public uint uFlags;
    public uint uCallbackMessage;
    public nint hIcon;
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
    public string szTip;
    public uint dwState;
    public uint dwStateMask;
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
    public string szInfo;
    public uint uTimeoutOrVersion;
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
    public string szInfoTitle;
    public uint dwInfoFlags;
    public Guid guidItem;
    public nint hBalloonIcon;
}

internal static partial class NativeMethods
{
    public const int WH_MOUSE_LL = 14;
    public const int WM_MOUSEMOVE = 0x0200;
    public const int WM_LBUTTONUP = 0x0202;
    public const int WM_HOTKEY = 0x0312;
    public const int WM_CLIPBOARDUPDATE = 0x031D;
    public const int WM_APP = 0x8000;
    public const int WM_RBUTTONUP = 0x0205;
    public const int WM_LBUTTONDBLCLK = 0x0203;
    public const int VK_LBUTTON = 0x01;
    public const int GWLP_WNDPROC = -4;

    public const uint MOD_ALT = 0x0001;
    public const uint MOD_SHIFT = 0x0004;
    public const uint MOD_NOREPEAT = 0x4000;

    public const uint MONITOR_DEFAULTTONEAREST = 0x00000002;

    public const uint NIF_MESSAGE = 0x00000001;
    public const uint NIF_ICON = 0x00000002;
    public const uint NIF_TIP = 0x00000004;
    public const uint NIM_ADD = 0x00000000;
    public const uint NIM_MODIFY = 0x00000001;
    public const uint NIM_DELETE = 0x00000002;

    public const uint TPM_RETURNCMD = 0x0100;
    public const uint TPM_RIGHTBUTTON = 0x0002;
    public const uint MF_STRING = 0x0000;
    public const uint MF_SEPARATOR = 0x0800;

    public delegate nint LowLevelMouseProc(int nCode, nint wParam, nint lParam);
    public delegate nint WndProcDelegate(nint hWnd, uint msg, nint wParam, nint lParam);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern nint SetWindowsHookExW(int idHook, LowLevelMouseProc lpfn, nint hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool UnhookWindowsHookEx(nint hhk);

    [DllImport("user32.dll")]
    public static extern nint CallNextHookEx(nint hhk, int nCode, nint wParam, nint lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern nint GetModuleHandleW(string? lpModuleName);

    [DllImport("user32.dll")]
    public static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    public static extern nint MonitorFromPoint(POINT pt, uint dwFlags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool GetMonitorInfoW(nint hMonitor, ref MONITORINFO lpmi);

    [DllImport("user32.dll")]
    public static extern uint GetDpiForWindow(nint hwnd);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool RegisterHotKey(nint hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool UnregisterHotKey(nint hWnd, int id);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool AddClipboardFormatListener(nint hwnd);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool RemoveClipboardFormatListener(nint hwnd);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    public static extern nint SetWindowLongPtr(nint hWnd, int nIndex, nint dwNewLong);

    [DllImport("user32.dll")]
    public static extern nint CallWindowProcW(nint lpPrevWndFunc, nint hWnd, uint Msg, nint wParam, nint lParam);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool Shell_NotifyIconW(uint dwMessage, ref NOTIFYICONDATA lpData);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern nint LoadIconW(nint hInstance, nint lpIconName);

    [DllImport("user32.dll")]
    public static extern nint CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool AppendMenuW(nint hMenu, uint uFlags, nuint uIDNewItem, string? lpNewItem);

    [DllImport("user32.dll")]
    public static extern uint TrackPopupMenu(nint hMenu, uint uFlags, int x, int y, int nReserved, nint hWnd, nint prcRect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool DestroyMenu(nint hMenu);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetForegroundWindow(nint hWnd);
}

public sealed class MouseShakeHook : IDisposable
{
    private readonly ShakeDetector _detector = new();
    private readonly NativeMethods.LowLevelMouseProc _hookProc;
    private nint _hookHandle;
    private bool _enabled = true;

    public event Action<POINT>? ShakeDetected;

    public MouseShakeHook()
    {
        _hookProc = HookCallback;
    }

    public bool Enabled
    {
        get => _enabled;
        set
        {
            _enabled = value;
            if (!value) _detector.Reset();
        }
    }

    public ShakeSensitivity Sensitivity
    {
        get => _detector.Sensitivity;
        set => _detector.Sensitivity = value;
    }

    public void Start()
    {
        if (_hookHandle != 0) return;
        nint mod = NativeMethods.GetModuleHandleW(null);
        _hookHandle = NativeMethods.SetWindowsHookExW(NativeMethods.WH_MOUSE_LL, _hookProc, mod, 0);
    }

    private nint HookCallback(int nCode, nint wParam, nint lParam)
    {
        if (nCode >= 0 && _enabled)
        {
            int msg = (int)wParam;
            if (msg == NativeMethods.WM_MOUSEMOVE)
            {
                var data = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
                bool isLeftButtonDown = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_LBUTTON) & 0x8000) != 0;
                if (_detector.Feed(data.pt.X, data.pt.Y, Environment.TickCount64, isLeftButtonDown))
                {
                    POINT pt = data.pt;
                    ThreadPool.QueueUserWorkItem(_ => ShakeDetected?.Invoke(pt));
                }
            }
            else if (msg == NativeMethods.WM_LBUTTONUP)
            {
                _detector.Reset();
            }
        }

        return NativeMethods.CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    public void Dispose()
    {
        if (_hookHandle != 0)
        {
            NativeMethods.UnhookWindowsHookEx(_hookHandle);
            _hookHandle = 0;
        }
    }
}

public sealed class WindowMessageHooks : IDisposable
{
    private const int HotkeyId = 0x5348; // 'SH'
    private const uint TrayIconId = 1001;
    private const uint WmTrayCallback = NativeMethods.WM_APP + 42;

    private readonly nint _hwnd;
    private readonly NativeMethods.WndProcDelegate _newWndProc;
    private nint _oldWndProc;
    private bool _trayAdded;

    public event Action? HotkeyTriggered;
    public event Action? ClipboardUpdated;
    public event Action? TrayToggleRequested;
    public event Action? TraySettingsRequested;
    public event Action? TrayExitRequested;

    public WindowMessageHooks(nint hwnd)
    {
        _hwnd = hwnd;
        _newWndProc = WndProc;
        _oldWndProc = NativeMethods.SetWindowLongPtr(
            _hwnd,
            NativeMethods.GWLP_WNDPROC,
            Marshal.GetFunctionPointerForDelegate(_newWndProc));

        NativeMethods.AddClipboardFormatListener(_hwnd);
        AddTrayIcon();
    }

    public void SetHotkeyEnabled(bool enabled)
    {
        NativeMethods.UnregisterHotKey(_hwnd, HotkeyId);
        if (enabled)
        {
            // Alt + Shift + D
            NativeMethods.RegisterHotKey(
                _hwnd,
                HotkeyId,
                NativeMethods.MOD_ALT | NativeMethods.MOD_SHIFT | NativeMethods.MOD_NOREPEAT,
                0x44);
        }
    }

    private void AddTrayIcon()
    {
        nint icon = NativeMethods.LoadIconW(0, 32512); // IDI_APPLICATION fallback
        NOTIFYICONDATA nid = new()
        {
            cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATA>(),
            hWnd = _hwnd,
            uID = TrayIconId,
            uFlags = NativeMethods.NIF_MESSAGE | NativeMethods.NIF_ICON | NativeMethods.NIF_TIP,
            uCallbackMessage = WmTrayCallback,
            hIcon = icon,
            szTip = "SnapShelf — Shake while dragging or press Alt+Shift+D"
        };
        _trayAdded = NativeMethods.Shell_NotifyIconW(NativeMethods.NIM_ADD, ref nid);
    }

    private nint WndProc(nint hWnd, uint msg, nint wParam, nint lParam)
    {
        switch (msg)
        {
            case NativeMethods.WM_HOTKEY when wParam == HotkeyId:
                HotkeyTriggered?.Invoke();
                return 0;

            case NativeMethods.WM_CLIPBOARDUPDATE:
                ClipboardUpdated?.Invoke();
                break;

            case WmTrayCallback:
                uint mouseMsg = (uint)(lParam.ToInt64() & 0xFFFF);
                if (mouseMsg is NativeMethods.WM_LBUTTONUP or NativeMethods.WM_LBUTTONDBLCLK)
                {
                    TrayToggleRequested?.Invoke();
                }
                else if (mouseMsg == NativeMethods.WM_RBUTTONUP)
                {
                    ShowTrayContextMenu();
                }
                return 0;
        }

        return NativeMethods.CallWindowProcW(_oldWndProc, hWnd, msg, wParam, lParam);
    }

    private void ShowTrayContextMenu()
    {
        nint menu = NativeMethods.CreatePopupMenu();
        if (menu == 0) return;

        try
        {
            NativeMethods.AppendMenuW(menu, NativeMethods.MF_STRING, 1, "Show / Hide SnapShelf (Alt+Shift+D)");
            NativeMethods.AppendMenuW(menu, NativeMethods.MF_STRING, 2, "Settings & Pro License");
            NativeMethods.AppendMenuW(menu, NativeMethods.MF_SEPARATOR, 0, null);
            NativeMethods.AppendMenuW(menu, NativeMethods.MF_STRING, 3, "Exit SnapShelf");

            NativeMethods.GetCursorPos(out POINT pt);
            NativeMethods.SetForegroundWindow(_hwnd);
            uint cmd = NativeMethods.TrackPopupMenu(
                menu,
                NativeMethods.TPM_RETURNCMD | NativeMethods.TPM_RIGHTBUTTON,
                pt.X,
                pt.Y,
                0,
                _hwnd,
                0);

            switch (cmd)
            {
                case 1: TrayToggleRequested?.Invoke(); break;
                case 2: TraySettingsRequested?.Invoke(); break;
                case 3: TrayExitRequested?.Invoke(); break;
            }
        }
        finally
        {
            NativeMethods.DestroyMenu(menu);
        }
    }

    public static (int X, int Y) GetClampedPositionNearCursor(nint hwnd, int windowWidthPx, int windowHeightPx, POINT? preferredPoint = null)
    {
        POINT pt = preferredPoint ?? (NativeMethods.GetCursorPos(out POINT cur) ? cur : new POINT { X = 400, Y = 300 });
        nint monitor = NativeMethods.MonitorFromPoint(pt, NativeMethods.MONITOR_DEFAULTTONEAREST);
        MONITORINFO mi = new() { cbSize = (uint)Marshal.SizeOf<MONITORINFO>() };
        if (!NativeMethods.GetMonitorInfoW(monitor, ref mi))
        {
            return (Math.Max(0, pt.X - windowWidthPx / 2), Math.Max(0, pt.Y - 40));
        }

        int x = pt.X - (windowWidthPx / 2);
        int y = pt.Y + 24;

        if (y + windowHeightPx > mi.rcWork.Bottom)
        {
            y = pt.Y - windowHeightPx - 18;
        }

        x = Math.Clamp(x, mi.rcWork.Left + 12, Math.Max(mi.rcWork.Left + 12, mi.rcWork.Right - windowWidthPx - 12));
        y = Math.Clamp(y, mi.rcWork.Top + 12, Math.Max(mi.rcWork.Top + 12, mi.rcWork.Bottom - windowHeightPx - 12));
        return (x, y);
    }

    /// <summary>
    /// Converts a size in effective (96 DPI) pixels to the physical pixels AppWindow expects,
    /// capped so the window still fits the work area of the monitor under the cursor.
    /// </summary>
    public static (int Width, int Height) ScaleToPhysicalPixels(nint hwnd, int widthDip, int heightDip)
    {
        uint dpi = NativeMethods.GetDpiForWindow(hwnd);
        double scale = dpi > 0 ? dpi / 96.0 : 1.0;
        int width = (int)Math.Round(widthDip * scale);
        int height = (int)Math.Round(heightDip * scale);

        POINT pt = NativeMethods.GetCursorPos(out POINT cur) ? cur : new POINT { X = 400, Y = 300 };
        nint monitor = NativeMethods.MonitorFromPoint(pt, NativeMethods.MONITOR_DEFAULTTONEAREST);
        MONITORINFO mi = new() { cbSize = (uint)Marshal.SizeOf<MONITORINFO>() };
        if (NativeMethods.GetMonitorInfoW(monitor, ref mi))
        {
            width = Math.Min(width, mi.rcWork.Right - mi.rcWork.Left - 24);
            height = Math.Min(height, mi.rcWork.Bottom - mi.rcWork.Top - 24);
        }

        return (width, height);
    }

    public void Dispose()
    {
        NativeMethods.UnregisterHotKey(_hwnd, HotkeyId);
        NativeMethods.RemoveClipboardFormatListener(_hwnd);

        if (_trayAdded)
        {
            NOTIFYICONDATA nid = new()
            {
                cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATA>(),
                hWnd = _hwnd,
                uID = TrayIconId
            };
            NativeMethods.Shell_NotifyIconW(NativeMethods.NIM_DELETE, ref nid);
            _trayAdded = false;
        }

        if (_oldWndProc != 0)
        {
            NativeMethods.SetWindowLongPtr(_hwnd, NativeMethods.GWLP_WNDPROC, _oldWndProc);
            _oldWndProc = 0;
        }
    }
}

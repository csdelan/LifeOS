using System.Runtime.InteropServices;

namespace LifeOs.Desktop.Docking;

/// <summary>The Win32 calls the strip needs.</summary>
internal static class Native
{
    public const uint AbmNew = 0, AbmRemove = 1, AbmQueryPos = 2, AbmSetPos = 3, AbmActivate = 6, AbmWindowPosChanged = 9;
    public const int AbnPosChanged = 1, AbnFullScreenApp = 2;
    public const int WmActivate = 0x0006, WmWindowPosChanged = 0x0047, WmDisplayChange = 0x007E, WmDpiChanged = 0x02E0;
    public const int GwlExStyle = -20;
    public const nint WsExToolWindow = 0x80;
    public const uint SwpNoSize = 1, SwpNoMove = 2, SwpNoActivate = 0x10;
    public static readonly nint HwndTopmost = -1, HwndBottom = 1;

    [StructLayout(LayoutKind.Sequential)]
    public struct AppBarData
    {
        public int Size;
        public nint Window;
        public uint CallbackMessage;
        public uint Edge;
        public PixelRect Rect;
        public nint Param;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct MonitorInfo
    {
        public int Size;
        public PixelRect Bounds;
        public PixelRect WorkArea;
        public uint Flags;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string Device;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct LastInput
    {
        public int Size;
        public uint Tick;
    }

    public delegate bool MonitorCallback(nint monitor, nint dc, nint rect, nint data);

    [DllImport("shell32.dll")]
    public static extern nuint SHAppBarMessage(uint message, ref AppBarData data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern uint RegisterWindowMessageW(string name);

    [DllImport("user32.dll")]
    public static extern bool EnumDisplayMonitors(nint dc, nint clip, MonitorCallback callback, nint data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);

    [DllImport("shcore.dll")]
    public static extern int GetDpiForMonitor(nint monitor, int type, out uint x, out uint y);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(nint window, out PixelRect rect);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    public static extern nint GetWindowLongPtr(nint window, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    public static extern nint SetWindowLongPtr(nint window, int index, nint value);

    [DllImport("user32.dll")]
    public static extern bool GetLastInputInfo(ref LastInput info);

    [DllImport("dwmapi.dll")]
    public static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);
}

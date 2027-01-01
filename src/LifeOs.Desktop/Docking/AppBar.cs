using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace LifeOs.Desktop.Docking;

/// <summary>
/// Docks a window to a screen edge the way the taskbar does (an "application desktop toolbar"):
/// Windows takes the strip's room out of the work area, so a maximized window stops at the strip.
/// Windows keeps that room until <see cref="Dispose"/>, so every way out of the app must reach it.
/// </summary>
internal sealed class AppBar : IDisposable
{
    private readonly Window _window;
    private readonly HwndSource _source;
    private readonly uint _callback = Native.RegisterWindowMessageW("LifeOs.Desktop.AppBar");
    private bool _registered;
    private bool _pending;

    public AppBar(Window window, DockEdge edge, string? device)
    {
        _window = window;
        Edge = edge;
        Device = device;
        nint handle = new WindowInteropHelper(window).EnsureHandle();
        _source = HwndSource.FromHwnd(handle);
        _source.AddHook(OnMessage);

        // Out of Alt+Tab and the taskbar.
        Native.SetWindowLongPtr(handle, Native.GwlExStyle, Native.GetWindowLongPtr(handle, Native.GwlExStyle) | Native.WsExToolWindow);

        Native.AppBarData data = Data();
        data.CallbackMessage = _callback;
        _registered = Native.SHAppBarMessage(Native.AbmNew, ref data) != 0;
        Place();
    }

    /// <summary>The strip moved, or the room around it changed.</summary>
    public event Action? Placed;

    public DockEdge Edge { get; private set; }

    public string? Device { get; private set; }

    /// <summary>False when Windows refused the registration: the strip shows but reserves nothing.</summary>
    public bool Reserves => _registered;

    public void MoveTo(DockEdge edge, string? device)
    {
        Edge = edge;
        Device = device;
        Place();
    }

    public void Dispose()
    {
        if (_registered)
        {
            _registered = false;
            Native.AppBarData data = Data();
            Native.SHAppBarMessage(Native.AbmRemove, ref data);
        }

        _source.RemoveHook(OnMessage);
    }

    private Native.AppBarData Data() => new()
    {
        Size = Marshal.SizeOf<Native.AppBarData>(),
        Window = _source.Handle,
        Edge = (uint)Edge,
    };

    private void Place()
    {
        Screen screen = Screens.Pick(Device);
        PixelRect strip = DockGeometry.Strip(screen.Bounds, Edge, screen.Dpi);
        if (_registered)
        {
            // Ask for the edge, and Windows answers with the room left beside the taskbar and other
            // docked bars. It trims without keeping the thickness, so cut the strip again from that.
            Native.AppBarData data = Data();
            data.Rect = screen.Bounds;
            Native.SHAppBarMessage(Native.AbmQueryPos, ref data);
            data.Rect = DockGeometry.Strip(data.Rect, Edge, screen.Dpi);
            Native.SHAppBarMessage(Native.AbmSetPos, ref data);
            strip = data.Rect;
        }

        Native.SetWindowPos(_source.Handle, Native.HwndTopmost, strip.Left, strip.Top, strip.Width, strip.Height, Native.SwpNoActivate);
        Placed?.Invoke();
    }

    /// <summary>Places again once the current message is done; WPF resizes the window itself as its DPI changes.</summary>
    private void PlaceSoon()
    {
        if (_pending)
        {
            return;
        }

        _pending = true;
        _window.Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            _pending = false;
            if (!_source.IsDisposed)
            {
                Place();
            }
        });
    }

    private nint OnMessage(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message == _callback)
        {
            if (wParam == Native.AbnPosChanged)
            {
                PlaceSoon();
            }
            else if (wParam == Native.AbnFullScreenApp)
            {
                // A full-screen video or game covers the strip, and it comes back after.
                Native.SetWindowPos(
                    window,
                    lParam != 0 ? Native.HwndBottom : Native.HwndTopmost,
                    0,
                    0,
                    0,
                    0,
                    Native.SwpNoMove | Native.SwpNoSize | Native.SwpNoActivate);
            }

            handled = true;
        }
        else if (message is Native.WmDisplayChange or Native.WmDpiChanged)
        {
            PlaceSoon();
        }
        else if (_registered && message is (Native.WmActivate or Native.WmWindowPosChanged))
        {
            Native.AppBarData data = Data();
            Native.SHAppBarMessage(message == Native.WmActivate ? Native.AbmActivate : Native.AbmWindowPosChanged, ref data);
        }

        return 0;
    }
}

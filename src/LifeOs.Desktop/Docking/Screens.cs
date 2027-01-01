namespace LifeOs.Desktop.Docking;

/// <summary>One monitor as Windows sees it now.</summary>
internal sealed record Screen(string Device, PixelRect Bounds, PixelRect WorkArea, bool IsPrimary, uint Dpi);

internal static class Screens
{
    public static IReadOnlyList<Screen> All()
    {
        List<Screen> screens = [];
        Native.EnumDisplayMonitors(
            0,
            0,
            (monitor, _, _, _) =>
            {
                Native.MonitorInfo info = new() { Size = System.Runtime.InteropServices.Marshal.SizeOf<Native.MonitorInfo>() };
                if (Native.GetMonitorInfoW(monitor, ref info))
                {
                    uint dpi = Native.GetDpiForMonitor(monitor, 0, out uint x, out _) == 0 ? x : 96;
                    screens.Add(new Screen(info.Device, info.Bounds, info.WorkArea, (info.Flags & 1) != 0, dpi));
                }

                return true;
            },
            0);
        return screens;
    }

    /// <summary>The screen chosen before if it's still plugged in, else a side monitor, else the main one.</summary>
    public static Screen Pick(string? device)
    {
        IReadOnlyList<Screen> all = All();
        return all.FirstOrDefault(s => s.Device == device) ?? all.FirstOrDefault(s => !s.IsPrimary) ?? all[0];
    }
}

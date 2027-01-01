using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LifeOs.Desktop.Docking;

namespace LifeOs.Desktop;

/// <summary>
/// <c>LifeOs.Desktop.exe --check &lt;folder&gt;</c>: docks to each edge beside a real maximized window
/// and checks that Windows kept the two apart, then that quitting gives the room back. It writes
/// report.txt and a picture of each window there, and exits 1 on a failure. Only Windows can answer
/// this, so CI runs it on a Windows machine. It keeps its own settings, not yours.
/// </summary>
internal static class SelfCheck
{
    public static async void Run(string folder)
    {
        List<string> report = [];
        bool passed = true;
        void Check(string what, bool ok)
        {
            passed &= ok;
            report.Add($"{(ok ? "PASS" : "FAIL")}  {what}");
        }

        try
        {
            Directory.CreateDirectory(folder);
            string settings = Path.Combine(folder, "settings.json");
            File.Delete(settings);
            PixelRect before = Screens.Pick(null).WorkArea;

            StripWindow strip = new(settings);
            strip.Show();
            Check("Windows registered the strip", strip.Docked.Reserves);

            Window other = new() { Title = "Another app", WindowStartupLocation = WindowStartupLocation.Manual, Left = before.Left, Top = before.Top };
            other.Show();
            other.WindowState = WindowState.Maximized;

            foreach (DockEdge edge in Enum.GetValues<DockEdge>())
            {
                strip.Apply(strip.Settings with { Edge = edge, Theme = (StripTheme)(int)edge });
                await Task.Delay(1000);
                Screen screen = strip.CurrentScreen;
                PixelRect at = RectOf(strip);
                int thick = edge == DockEdge.Top ? at.Height : at.Width;
                int want = DockGeometry.Scale(edge == DockEdge.Top ? DockGeometry.BarHeight : DockGeometry.RailWidth, screen.Dpi);
                report.Add($"      {edge}: strip {at}, work area {screen.WorkArea}, other {RectOf(other)}, dpi {screen.Dpi}");
                Check($"{edge}: the strip is {want} px thick", thick == want);
                Check($"{edge}: the work area leaves the strip out", !screen.WorkArea.Overlaps(at) && screen.WorkArea != before);

                // A maximized window hangs its invisible frame a few pixels past the work area.
                PixelRect o = RectOf(other);
                Check($"{edge}: a maximized window stops at the strip", !new PixelRect(o.Left + 16, o.Top + 16, o.Right - 16, o.Bottom - 16).Overlaps(at));

                strip.TogglePanel();
                await Task.Delay(500);
                Check($"{edge}: the panel opens beside the strip", strip.Panel.IsVisible && !RectOf(strip.Panel).Overlaps(at));
                Check($"{edge}: opening it moves nothing", RectOf(other) == o && strip.CurrentScreen.WorkArea == screen.WorkArea);
                Picture(strip, Path.Combine(folder, $"{edge}-strip.png"));
                Picture(strip.Panel, Path.Combine(folder, $"{edge}-panel.png"));
                strip.Panel.Hide();
            }

            Check("The choice is remembered", StripSettings.Load(settings) == strip.Settings);
            strip.Undock();
            await Task.Delay(1000);
            Check("Quitting gives the room back", Screens.Pick(null).WorkArea == before);
        }
        catch (Exception ex)
        {
            Check(ex.ToString(), false);
        }

        await File.WriteAllLinesAsync(Path.Combine(folder, "report.txt"), report);
        Application.Current.Shutdown(passed ? 0 : 1);
    }

    private static PixelRect RectOf(Window window)
    {
        Native.GetWindowRect(new WindowInteropHelper(window).Handle, out PixelRect rect);
        return rect;
    }

    private static void Picture(Window window, string path)
    {
        FrameworkElement content = (FrameworkElement)window.Content;
        DrawingVisual page = new();
        using (DrawingContext draw = page.RenderOpen())
        {
            Rect all = new(0, 0, window.ActualWidth, window.ActualHeight);
            draw.DrawRectangle(window.Background, null, all);
            draw.DrawRectangle(new VisualBrush(content) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, all);
        }

        RenderTargetBitmap image = new((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        image.Render(page);
        PngBitmapEncoder png = new() { Frames = { BitmapFrame.Create(image) } };
        using FileStream file = File.Create(path);
        png.Save(file);
    }
}

using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LifeOs.Desktop.Docking;
using LifeOs.Desktop.Live;

namespace LifeOs.Desktop;

/// <summary>
/// <c>LifeOs.Desktop.exe --check &lt;folder&gt;</c>: docks to each edge beside a real maximized window
/// and checks that Windows kept the two apart, then that quitting gives the room back. It writes
/// report.txt and a picture of each window there, and exits 1 on a failure. Only Windows can answer
/// this, so CI runs it on a Windows machine. It keeps its own settings, not yours, and shows made-up
/// tasks: it never signs in.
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

            MadeUp lifeOs = new();
            TodayModel today = new(lifeOs, TimeProvider.System);
            CaptureModel capture = new(lifeOs, lifeOs, TimeProvider.System, _ => { });
            StripWindow strip = new(settings, new StripSettings(), today, capture, lifeOs);
            strip.Show();
            strip.TogglePanel();
            await Task.Delay(500);
            Picture(strip.Panel, Path.Combine(folder, "signed-out.png"));
            strip.Panel.Hide();

            today.SetSignedIn(true);
            await today.RefreshAsync();
            strip.TogglePanel();
            await Task.Delay(500);
            Picture(strip.Panel, Path.Combine(folder, "nothing-typed.png"));
            strip.Panel.Hide();
            Check("Windows registered the strip", strip.Docked.Reserves);

            Window other = new() { Title = "Another app", WindowStartupLocation = WindowStartupLocation.Manual, Left = before.Left, Top = before.Top };
            other.Show();
            other.WindowState = WindowState.Maximized;

            // Left draws a timer just started and its question with a recording running, Top one running
            // beside a typed Spark, Right one paused and a recording to check.
            await today.TimeAsync(MadeUp.Run, "start");
            Check("A started timer shows", today.Running && today.HasQuestion);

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
                if (edge == DockEdge.Top)
                {
                    capture.Text = "A bench under the kitchen window";
                }
                else
                {
                    await capture.RecordAsync();
                    if (edge == DockEdge.Right)
                    {
                        await capture.StopAsync();
                    }
                }

                await Task.Delay(500);
                Check($"{edge}: the panel opens beside the strip", strip.Panel.IsVisible && !RectOf(strip.Panel).Overlaps(at));
                Check($"{edge}: opening it moves nothing", RectOf(other) == o && strip.CurrentScreen.WorkArea == screen.WorkArea);
                Picture(strip, Path.Combine(folder, $"{edge}-strip.png"));
                Picture(strip.Panel, Path.Combine(folder, $"{edge}-panel.png"));
                Check($"{edge}: the Spark box holds its words", (edge == DockEdge.Top ? strip.BarBox : strip.Panel.SparkBox).Text == capture.Text && capture.HasWords);
                capture.Discard();
                strip.Panel.Hide();
                await (edge == DockEdge.Left ? today.AnswerAsync(true) : today.PauseOrResumeAsync());
            }

            // The runner has no microphone: starting one must say so in words, never crash.
            WindowsRecorder microphone = new(strip.Dispatcher);
            try
            {
                await microphone.StartAsync(_ => { }, off => report.Add($"      dictation: no words will come (setting off: {off})"));
                await Task.Delay(1500);
                report.Add($"      microphone: recorded {(await microphone.StopAsync())?.Bytes.Length} bytes");
            }
            catch (LifeOsException ex)
            {
                report.Add($"      microphone: {ex.Message} ({ex.InnerException?.GetType().Name} 0x{ex.InnerException?.HResult:X8} {ex.InnerException?.Message})");
            }

            microphone.Discard();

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

    /// <summary>A LifeOS with a few tasks and one timer, in memory.</summary>
    private sealed class MadeUp : ILifeOs, IAccount, IRecorder
    {
        public static readonly Guid Run = Guid.NewGuid();

        private readonly DateOnly _today = new(2027, 1, 1);
        private string _status = "Not started";
        private TimerRow? _timer;

        public Task<FocusRead> FocusAsync(CancellationToken cancellationToken) => Task.FromResult(new FocusRead(
            new FocusTitle("Run a 10K this year", ""),
            [
                new TaskRow(Guid.NewGuid(), "Book the dentist", "In progress", Due: "2026-12-30"),
                new TaskRow(Run, "30 minute easy run", _status, Due: "2027-01-01"),
                new TaskRow(Guid.NewGuid(), "Fix the side gate latch before the next windy weekend takes it off its hinges", Scheduled: "2027-01-01"),
            ]));

        public Task<IReadOnlyList<TimerRow>> ActiveTimersAsync(CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<TimerRow>>(_timer is null ? [] : [_timer]);

        public Task<TimerResult> TimerAsync(Guid task, string action, CancellationToken cancellationToken)
        {
            DateTimeOffset now = TimeProvider.System.GetUtcNow();
            bool runs = action is "start" or "resume";
            _timer = new TimerRow(task, "30 minute easy run", runs ? "running" : "paused", runs ? now : null, 1500, 754, now);
            return Task.FromResult(new TimerResult(_timer, [], false));
        }

        public Task SetStatusAsync(Guid task, string status, CancellationToken cancellationToken)
        {
            _status = status;
            return Task.CompletedTask;
        }

        public Task CaptureAsync(string text, string kind, Guid request, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task CaptureVoiceAsync(string transcript, string kind, VoiceRecording? keep, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task StartAsync(Action<string> heard, Action<bool> deaf)
        {
            heard("remember to ask about the gate latch before the weekend");
            return Task.CompletedTask;
        }

        public Task<VoiceRecording?> StopAsync() => Task.FromResult<VoiceRecording?>(new VoiceRecording([1], "audio/mp4", "voice.m4a"));

        public void Play()
        {
        }

        public void Discard()
        {
        }

        public Task SettleAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<DateOnly> TodayAsync(CancellationToken cancellationToken) => Task.FromResult(_today);

        public Task SignInAsync() => Task.CompletedTask;

        public Task SignOutAsync() => Task.CompletedTask;
    }

    private static PixelRect RectOf(Window window)
    {
        Native.GetWindowRect(new WindowInteropHelper(window).Handle, out PixelRect rect);
        return rect;
    }

    private static void Picture(Window window, string path)
    {
        RenderTargetBitmap image = new((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        image.Render(window);
        PngBitmapEncoder png = new() { Frames = { BitmapFrame.Create(image) } };
        using FileStream file = File.Create(path);
        png.Save(file);
    }
}

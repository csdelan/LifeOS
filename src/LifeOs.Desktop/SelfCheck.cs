using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LifeOs.Desktop.Docking;
using LifeOs.Desktop.Live;
using Windows.Media.Transcoding;
using Windows.Storage;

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

            List<Uri> opened = [];
            strip.Browse = opened.Add;
            static IEnumerable<T> Within<T>(DependencyObject parent) where T : DependencyObject
                => Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(parent)).Select(n => VisualTreeHelper.GetChild(parent, n))
                    .SelectMany(child => Within<T>(child).Concat(child is T found ? [found] : Array.Empty<T>()));
            static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));

            today.SetSignedIn(true);
            await today.RefreshAsync();
            strip.TogglePanel();
            await Task.Delay(500);
            Picture(strip.Panel, Path.Combine(folder, "nothing-typed.png"));
            Picture(strip, Path.Combine(folder, "one-back-strip.png"));
            Check("The focus list starts folded", !strip.Panel.TaskList.IsVisible && strip.Panel.AddObjective.IsVisible);
            today.ShowsList = true;
            await Task.Delay(300);
            Picture(strip.Panel, Path.Combine(folder, "focus-list.png"));
            Click(Within<Button>(strip.Panel.TaskList).Single(b => b.Content is "30 minute easy run"));
            Check("A task's title opens it in the browser", opened.Count == 1 && opened[0].PathAndQuery == $"/tasks?selected={MadeUp.Run}");
            Check("What came back shows", today.HasBack && strip.Panel.BackCards.Items.Count == 1 && strip.RailBack.IsVisible);

            // Objectives: one starred in the list, one found, and a new one; the count is on the strip.
            await today.PickAsync(MadeUp.Run, true);
            today.Adding = true;
            await today.FindAsync("den");
            await Task.Delay(300);
            Picture(strip.Panel, Path.Combine(folder, "objective-find.png"));
            Check("A task is found to pick", strip.Panel.FoundList.Items.Count == 1 && strip.Panel.FindBox.IsVisible);
            await today.PickAsync(today.Found[0].Id, true);
            today.Adding = true;
            await today.FindAsync("Write to Grandma");
            await today.PickNamedAsync();
            lifeOs.Finish("Book the dentist");
            await today.RefreshAsync();
            today.ShowsList = false;
            await Task.Delay(300);
            Picture(strip.Panel, Path.Combine(folder, "objectives.png"));
            Picture(strip, Path.Combine(folder, "objectives-strip.png"));
            Check("Three objectives show, one done", strip.Panel.ObjectiveList.Items.Count == 3 && today.Count == "1 of 3" && !strip.Panel.AddObjective.IsVisible);

            // Parking: the days under a task, then a month under what came back, then it's away again.
            today.AskToPark(MadeUp.Run);
            await Task.Delay(300);
            Picture(strip.Panel, Path.Combine(folder, "parking.png"));
            today.AskToPark(MadeUp.Chair);
            today.PickParkDay();
            await Task.Delay(300);
            Picture(strip.Panel, Path.Combine(folder, "parking-month.png"));
            today.AskToPark(MadeUp.Chair);

            // Logging something done: its words and day, then it's in Done today.
            capture.IsDidIt = true;
            capture.Text = "Helped a neighbor move a couch";
            await Task.Delay(300);
            Picture(strip.Panel, Path.Combine(folder, "did-it.png"));
            await capture.PickDayAsync();
            await Task.Delay(300);
            Picture(strip.Panel, Path.Combine(folder, "did-it-month.png"));
            capture.DoneToday = true;
            Check("What's done is logged and listed", await capture.SaveAsync() && today.DoneToday.Count == 2);
            await Task.Delay(300);
            Check("The panel lists it", strip.Panel.DoneList.Items.Count == 2);

            // The Inbox: its list, an item opened, its title as a Task, and Undo after a dismissal.
            today.ShowsInbox = true;
            await Task.Delay(300);
            Check("The Inbox lists what waits", strip.Panel.InboxView.IsVisible && strip.Panel.InboxList.Items.Count == 3);
            Picture(strip.Panel, Path.Combine(folder, "inbox.png"));
            today.OpenItem(MadeUp.Latch);
            await Task.Delay(300);
            Picture(strip.Panel, Path.Combine(folder, "inbox-open.png"));
            today.DraftTask();
            await Task.Delay(300);
            Picture(strip.Panel, Path.Combine(folder, "inbox-task.png"));
            await today.MakeTaskAsync(forToday: true);
            Check("An Inbox item is planned for today", lifeOs.Planned);
            await today.DismissAsync(MadeUp.Bench);
            await Task.Delay(300);
            Picture(strip.Panel, Path.Combine(folder, "inbox-undo.png"));
            Check("A dismissal can be undone", today.Inbox.Count == 1 && strip.Panel.Undo.IsVisible);
            strip.Apply(strip.Settings with { Edge = DockEdge.Top });
            await Task.Delay(500);
            Picture(strip.Panel, Path.Combine(folder, "inbox-top.png"));
            strip.Apply(strip.Settings with { Edge = DockEdge.Right });
            await Task.Delay(500);
            today.ShowsFocus = true;
            strip.Panel.Hide();

            // Do it: a new Task with its timer running, completed without a question.
            capture.IsDoIt = true;
            capture.Text = "Water the plants";
            strip.TogglePanel();
            await Task.Delay(300);
            Picture(strip.Panel, Path.Combine(folder, "do-it.png"));
            bool began = await capture.SaveAsync();
            await Task.Delay(300);
            Picture(strip.Panel, Path.Combine(folder, "do-it-started.png"));
            Picture(strip, Path.Combine(folder, "do-it-rail.png"));

            // The notification about a long timer: Windows takes it, Stop stops that timer only, and it goes.
            Notices notices = new(today, strip.Dispatcher, () => { });
            report.Add($"      notifications allowed: {Notices.Allowed}");
            Guid watering = today.Active!.SubjectId;
            notices.Show(new TimerNudge(watering, today.TimerTitle, 5400));
            notices.AskToPick();
            await Task.Delay(1000);
            Check("Windows lists the notifications", Microsoft.Toolkit.Uwp.Notifications.ToastNotificationManagerCompat.History.GetHistory().Count == 2);
            Check("An old one stops nothing", !await notices.AnswerAsync(Notices.StopArgument(MadeUp.Run)) && today.Running);
            strip.Panel.SetupToggle.IsChecked = true;
            await Task.Delay(300);
            Picture(strip.Panel, Path.Combine(folder, "settings.png"));
            strip.Panel.SetupToggle.IsChecked = false;
            Check("Do it starts a timer", began && today.Running && today.Headline == "Water the plants" && strip.RailDone.IsVisible);
            strip.Apply(strip.Settings with { Edge = DockEdge.Top });
            await Task.Delay(500);
            Picture(strip, Path.Combine(folder, "do-it-bar.png"));
            Click(strip.BarTitle);
            Click(strip.Panel.TimerLink);
            Check("So does the timer's", opened.Count == 3 && opened[1] == opened[2] && opened[1] == WebPages.Task(strip.Settings.ServerAddress, today.Active!.SubjectId));
            Check("The top bar has room for it", strip.BarDo.IsVisible && strip.BarDone.IsVisible);
            await today.CompleteAsync();
            Check("It completes in one click", !today.HasQuestion && !today.HasTimer);
            await Task.Delay(500);
            Check("Each goes once it's settled", Microsoft.Toolkit.Uwp.Notifications.ToastNotificationManagerCompat.History.GetHistory().Count == 0);
            strip.Apply(strip.Settings with { Edge = DockEdge.Right });
            await Task.Delay(500);
            strip.Panel.Hide();
            Check("Windows registered the strip", strip.Docked.Reserves);

            Window other = new() { Title = "Another app", WindowStartupLocation = WindowStartupLocation.Manual, Left = before.Left, Top = before.Top };
            other.Show();
            other.WindowState = WindowState.Maximized;

            // Left draws a timer just started and its question with a recording running, Top one running
            // beside something done, Right one paused and a recording to check.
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
                    capture.IsDidIt = true;
                    capture.Text = "Swept the garage";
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
                await microphone.StartAsync(_ => { }, () => report.Add("      microphone: no live words will come"));
                await Task.Delay(1500);
                report.Add($"      microphone: recorded {(await microphone.StopAsync())?.Bytes.Length} bytes");
            }
            catch (LifeOsException ex)
            {
                report.Add($"      microphone: {ex.Message} ({ex.InnerException?.GetType().Name} 0x{ex.InnerException?.HResult:X8} {ex.InnerException?.Message})");
            }

            microphone.Discard();

            // A voice reads a sentence into speech.wav before the check; the words must come back.
            string speech = Path.GetFullPath(Path.Combine(folder, "speech.wav"));
            if (File.Exists(speech))
            {
                List<double> shown = [];
                string live = "";

                // Said at the speed of speech: the words must show before it's over, however slow the download was.
                await SpeechToText.GetReadyAsync();
                float[] said = LiveTranscript.FromPcm((await SpeechToText.ToWavAsync(speech, CancellationToken.None)).ToArray().AsSpan(44));
                using (CancellationTokenSource over = new())
                {
                    Stopwatch since = new();
                    Task following = SpeechToText.FollowAsync(
                        transcript => _ = Task.Run(async () =>
                        {
                            since.Start();
                            for (int at = 0; at < said.Length; at += 1600)
                            {
                                while (since.Elapsed.TotalSeconds < at / (double)LiveTranscript.Rate)
                                {
                                    await Task.Delay(20);
                                }

                                transcript.Add(said.AsSpan(at, Math.Min(1600, said.Length - at)));
                            }
                        }),
                        now =>
                        {
                            lock (report)
                            {
                                live = now;
                                shown.Add(since.Elapsed.TotalSeconds);
                                report.Add($"      live at {since.Elapsed.TotalSeconds:0.0} s: \"{now}\"");
                            }
                        },
                        over.Token);
                    await Task.Delay(TimeSpan.FromSeconds(said.Length / (double)LiveTranscript.Rate + 2));
                    over.Cancel();
                    await Task.WhenAny(following);
                    report.Add($"      following ended: {following.Status}, {following.Exception?.InnerException?.Message}");
                }

                lock (report)
                {
                    Check("Words show while they're said", shown.Count > 3 && shown[0] < 10 && live.Contains("garden gate", StringComparison.OrdinalIgnoreCase));
                }

                // Then whole, in the recorder's own format.
                StorageFile spoken = await StorageFile.GetFileFromPathAsync(speech);
                StorageFile kept = await (await spoken.GetParentAsync()).CreateFileAsync("speech.m4a", CreationCollisionOption.ReplaceExisting);
                await (await new MediaTranscoder().PrepareFileTranscodeAsync(spoken, kept, WindowsRecorder.Format())).TranscodeAsync();
                speech = kept.Path;
                Stopwatch took = Stopwatch.StartNew();
                string words = await SpeechToText.WriteDownAsync(speech, _ => { }, CancellationToken.None);
                TimeSpan first = took.Elapsed;
                took.Restart();
                await SpeechToText.WriteDownAsync(speech, _ => { }, CancellationToken.None);
                report.Add($"      speech: \"{words}\", {first.TotalSeconds:0.0} s with the download, {took.Elapsed.TotalSeconds:0.0} s without");
                Check("A recording is written down", words.Contains("garden gate", StringComparison.OrdinalIgnoreCase));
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

    /// <summary>A LifeOS with a few tasks and one timer, in memory.</summary>
    private sealed class MadeUp : ILifeOs, IAccount, IRecorder
    {
        public static readonly Guid Run = Guid.NewGuid();
        public static readonly Guid Chair = Guid.NewGuid();
        public static readonly Guid Latch = Guid.NewGuid();
        public static readonly Guid Bench = Guid.NewGuid();

        private readonly DateOnly _today = new(2027, 1, 1);
        private readonly List<DoneRow> _done = [new DoneRow(Guid.NewGuid(), "Order new running shoes", "task")];
        private readonly HashSet<Guid> _gone = [];
        private readonly List<Guid> _picked = [];
        private readonly HashSet<Guid> _finished = [];
        private readonly List<TaskRow> _tasks =
        [
            new TaskRow(Guid.NewGuid(), "Book the dentist", "In progress", Due: "2026-12-30"),
            new TaskRow(Run, "30 minute easy run", "Not started", Due: "2027-01-01"),
            new TaskRow(Guid.NewGuid(), "Fix the side gate latch before the next windy weekend takes it off its hinges", Scheduled: "2027-01-01"),
        ];

        private string _status = "Not started";
        private TimerRow? _timer;
        private (Guid Id, string Title) _quick;

        public Task<FocusRead> FocusAsync(CancellationToken cancellationToken) => Task.FromResult(new FocusRead(
            new FocusTitle("Run a 10K this year", ""),
            [.. _tasks.Select(Now).Where(t => !t.Done)]));

        private TaskRow Now(TaskRow task) => task with
        {
            Status = _finished.Contains(task.Id) ? "Completed" : task.Id == Run ? _status : task.Status,
            Done = _finished.Contains(task.Id),
        };

        public void Finish(string title) => _finished.Add(_tasks.Single(t => t.Title == title).Id);

        public Task<ObjectivesRead> ObjectivesAsync(CancellationToken cancellationToken)
            => Task.FromResult(new ObjectivesRead([.. _picked.Select(id => Now(_tasks.Single(t => t.Id == id)))]));

        public Task PickAsync(Guid task, bool picked, CancellationToken cancellationToken)
        {
            _picked.Remove(task);
            if (picked)
            {
                _picked.Add(task);
            }

            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<TaskRow>> FindTasksAsync(string words, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<TaskRow>>([.. _tasks.Where(t => t.Title.Contains(words, StringComparison.OrdinalIgnoreCase))]);

        public Task<int> HourAsync(CancellationToken cancellationToken) => Task.FromResult(10);

        public Task<IReadOnlyList<TimerRow>> ActiveTimersAsync(CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<TimerRow>>(_timer is null ? [] : [_timer]);

        public Task<TimerResult> TimerAsync(Guid task, string action, CancellationToken cancellationToken)
        {
            DateTimeOffset now = TimeProvider.System.GetUtcNow();
            bool runs = action is "start" or "resume";
            if (action == "complete")
            {
                TimerRow ended = _timer! with { State = "stopped" };
                _timer = null;
                return Task.FromResult(new TimerResult(ended, [], true));
            }

            bool quick = task == _quick.Id;
            _timer = new TimerRow(task, quick ? _quick.Title : "30 minute easy run", runs ? "running" : "paused", runs ? now : null, quick ? 0 : 1500, quick ? 0 : 754, now);
            return Task.FromResult(new TimerResult(_timer, [], false));
        }

        public Task SetStatusAsync(Guid task, string status, CancellationToken cancellationToken)
        {
            _status = task == Run ? status : _status;
            return Task.CompletedTask;
        }

        public Task CaptureAsync(string text, string kind, Guid request, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task CaptureVoiceAsync(string transcript, string kind, VoiceRecording? keep, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task LogDoneAsync(string text, DateOnly on, Guid request, CancellationToken cancellationToken)
        {
            _done.Add(new DoneRow(request, text));
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<DoneRow>> DoneAsync(DateOnly day, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<DoneRow>>([.. _done]);

        public Task<IReadOnlyList<InboxRow>> InboxAsync(CancellationToken cancellationToken)
        {
            InboxRow[] all =
            [
                new InboxRow(Latch, new DateTimeOffset(2027, 1, 1, 9, 5, 0, TimeSpan.Zero), EventKind: "voice",
                    EventContent: "Remember to fix the latch on the garden gate before the windy weekend, and ask Sam about the lumber\nThe hinge squeaks too."),
                new InboxRow(Bench, new DateTimeOffset(2026, 12, 31, 9, 0, 0, TimeSpan.Zero), "A bench under the window", SubjectType: "Idea"),
                new InboxRow(Chair, new DateTimeOffset(2026, 12, 4, 9, 0, 0, TimeSpan.Zero), EventContent: "See if the new chair helps", CameBackOn: "2027-01-01"),
            ];
            return Task.FromResult<IReadOnlyList<InboxRow>>([.. all.Where(i => !_gone.Contains(i.ItemId))]);
        }

        public Task ParkAsync(Guid item, DateOnly until, CancellationToken cancellationToken) => DismissAsync(item, cancellationToken);

        public Task DismissAsync(Guid item, CancellationToken cancellationToken)
        {
            _gone.Add(item);
            return Task.CompletedTask;
        }

        public Task<Guid> NewTaskAsync(string title, string? description, DateOnly planned, CancellationToken cancellationToken)
        {
            _quick = (Guid.NewGuid(), title);
            _tasks.Add(new TaskRow(_quick.Id, title, Scheduled: "2027-01-01"));
            return Task.FromResult(_quick.Id);
        }

        public bool Planned { get; private set; }

        public async Task<Guid> MakeTaskAsync(Guid item, string title, CancellationToken cancellationToken)
        {
            await DismissAsync(item, cancellationToken);
            return item;
        }

        public Task PlanAsync(Guid task, DateOnly day, CancellationToken cancellationToken)
        {
            Planned = task == Latch && day == _today;
            return Task.CompletedTask;
        }

        public Task FlagAsync(Guid item, CancellationToken cancellationToken)
        {
            _gone.Remove(item);
            return Task.CompletedTask;
        }

        public Task StartAsync(Action<string> heard, Action deaf)
        {
            heard("remember to ask about the gate latch before the weekend");
            return Task.CompletedTask;
        }

        public Task<VoiceRecording?> StopAsync() => Task.FromResult<VoiceRecording?>(new VoiceRecording([1], "audio/mp4", "voice.m4a"));

        public Task<string> WriteDownAsync(Action<int> downloading, CancellationToken cancellationToken) => Task.FromResult("");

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

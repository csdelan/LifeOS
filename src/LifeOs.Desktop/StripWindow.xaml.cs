using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using LifeOs.Desktop.Docking;
using LifeOs.Desktop.Live;

namespace LifeOs.Desktop;

/// <summary>The docked strip: the running timer or the focus at a glance, a Spark box, and the panel with today's tasks.</summary>
public partial class StripWindow : Window
{
    private readonly string _settingsPath;
    private readonly AppBar _bar;
    private readonly PanelWindow _panel;

    internal StripWindow(string settingsPath, StripSettings settings, TodayModel today, CaptureModel capture, IAccount account)
    {
        InitializeComponent();
        _settingsPath = settingsPath;
        Settings = settings;
        Today = today;
        Capture = capture;
        Account = account;
        DataContext = today;
        RailSpark.DataContext = BarSpark.DataContext = capture;
        today.PropertyChanged += (_, _) => ShowSpark();
        capture.Landed += async () => await today.RefreshAsync();
        capture.Started += today.Started;
        ShowSpark();
        App.UseTheme(settings.Theme);

        _panel = new PanelWindow(this);
        _panel.IsVisibleChanged += (_, _) => TurnArrow();
        ShowEdge();
        _bar = new AppBar(this, Settings.Edge, Settings.Device);
        _bar.Placed += () => _panel.Place(CurrentScreen, Settings.Edge);
    }

    internal StripSettings Settings { get; private set; }

    internal TodayModel Today { get; }

    internal CaptureModel Capture { get; }

    internal IAccount Account { get; }

    internal AppBar Docked => _bar;

    internal PanelWindow Panel => _panel;

    internal Screen CurrentScreen => Screens.Pick(Settings.Device);

    internal void Apply(StripSettings settings)
    {
        StripSettings old = Settings;
        Settings = settings;
        settings.Save(_settingsPath);
        if (old.Theme != settings.Theme)
        {
            App.UseTheme(settings.Theme);
        }

        if (old.Edge != settings.Edge || old.Device != settings.Device)
        {
            ShowEdge();
            _bar.MoveTo(settings.Edge, settings.Device);
        }
    }

    /// <summary>Opens a page in the browser. SelfCheck only notes which.</summary>
    internal Action<Uri> Browse { get; set; } = page => Process.Start(new ProcessStartInfo(page.AbsoluteUri) { UseShellExecute = true })?.Dispose();

    /// <summary>Opens a Task in the web app, to read or edit it (TASKS-1).</summary>
    internal void OpenTask(Guid task) => Browse(WebPages.Task(Settings.ServerAddress, task));

    /// <summary>Opens the Task being timed.</summary>
    internal void OpenTimed()
    {
        if (Today.Active is { } timer)
        {
            OpenTask(timer.SubjectId);
        }
    }

    private void OnOpenTimed(object sender, RoutedEventArgs e) => OpenTimed();

    internal void Undock() => _bar.Dispose();

    internal void TogglePanel()
    {
        if (_panel.IsVisible)
        {
            _panel.Hide();
        }
        else
        {
            OpenPanel();
        }
    }

    /// <summary>Opens the panel on what it knows, and reads today again behind it.</summary>
    internal async void OpenPanel()
    {
        _panel.Open(CurrentScreen, Settings.Edge);
        await Today.RefreshAsync();
    }

    private async void OnPauseOrResume(object sender, RoutedEventArgs e) => await Today.PauseOrResumeAsync();

    private async void OnStop(object sender, RoutedEventArgs e) => await Today.StopAsync();

    /// <summary>One that Do it started completes at once; any other asks first, in the panel.</summary>
    private async void OnComplete(object sender, RoutedEventArgs e)
    {
        await Today.CompleteAsync();
        if (Today.HasQuestion && !_panel.IsVisible)
        {
            OpenPanel();
        }
    }

    /// <summary>
    /// A new Task for right now (CAP-8). What's in the box starts at once; an empty one waits for the
    /// words, in the top bar's own box or the panel's.
    /// </summary>
    private async void OnDoIt(object sender, RoutedEventArgs e)
    {
        Capture.IsDoIt = true;
        if (Settings.Edge != DockEdge.Top || Capture.Recording)
        {
            OpenSpark();
        }
        else if (!Capture.HasWords)
        {
            Activate();
            BarBox.Focus();
        }
        else if (!await Capture.SaveAsync())
        {
            OpenSpark(); // where the reason shows
        }
    }

    private void OnSpark(object sender, RoutedEventArgs e) => OpenSpark();

    /// <summary>Records, with the panel open to show the words, or stops.</summary>
    private async void OnMic(object sender, RoutedEventArgs e)
    {
        bool recording = Capture.Recording;
        OpenSpark();
        if (recording)
        {
            await _panel.StopAsync();
        }
        else
        {
            await Capture.RecordAsync(); // nothing while one waits to be checked: the panel shows it
        }
    }

    private void OpenSpark()
    {
        if (!_panel.IsVisible)
        {
            OpenPanel();
        }

        _panel.Activate();
        _panel.FocusSpark();
    }

    /// <summary>Keeps the newest words in sight while they're being said.</summary>
    private void OnBarWords(object sender, TextChangedEventArgs e)
    {
        if (Capture.Recording)
        {
            BarBox.UpdateLayout();
            BarBox.ScrollToHorizontalOffset(BarBox.ExtentWidth);
        }
    }

    /// <summary>The top bar's box: Enter captures without opening anything, Esc lets the draft go.</summary>
    private async void OnBarKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Capture.Discard();
        }
        else if (e.Key == Key.Enter)
        {
            e.Handled = true;
            if (Capture.Recording)
            {
                OpenSpark();
                await _panel.StopAsync();
            }
            else if (Capture.HasWords && !await Capture.SaveAsync())
            {
                OpenSpark(); // where the reason shows
            }
        }
    }

    private void ShowSpark() => RailSpark.Visibility = BarSpark.Visibility = Today.SignedIn ? Visibility.Visible : Visibility.Collapsed;

    private void OnToggle(object sender, RoutedEventArgs e) => TogglePanel();

    private void ShowEdge()
    {
        bool top = Settings.Edge == DockEdge.Top;
        Rail.Visibility = top ? Visibility.Collapsed : Visibility.Visible;
        Bar.Visibility = top ? Visibility.Visible : Visibility.Collapsed;
        Frame.BorderThickness = Settings.Edge switch
        {
            DockEdge.Left => new Thickness(0, 0, 1, 0),
            DockEdge.Right => new Thickness(1, 0, 0, 0),
            _ => new Thickness(0, 0, 0, 1),
        };
        TurnArrow();
    }

    /// <summary>The arrow points where the panel will go: away from the edge to open, back to it to close.</summary>
    private void TurnArrow()
    {
        double open = Settings.Edge switch { DockEdge.Right => 0, DockEdge.Left => 180, _ => -90 };
        RailArrow.RenderTransform = BarArrow.RenderTransform = new RotateTransform(_panel.IsVisible ? open + 180 : open);
    }
}

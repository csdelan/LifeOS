using System.Windows;
using System.Windows.Media;
using LifeOs.Desktop.Docking;
using LifeOs.Desktop.Live;

namespace LifeOs.Desktop;

/// <summary>The docked strip: the running timer or the focus at a glance, and the panel with today's tasks.</summary>
public partial class StripWindow : Window
{
    private readonly string _settingsPath;
    private readonly AppBar _bar;
    private readonly PanelWindow _panel;

    internal StripWindow(string settingsPath, StripSettings settings, TodayModel today, IAccount account)
    {
        InitializeComponent();
        _settingsPath = settingsPath;
        Settings = settings;
        Today = today;
        Account = account;
        DataContext = today;
        App.UseTheme(settings.Theme);

        _panel = new PanelWindow(this);
        _panel.IsVisibleChanged += (_, _) => TurnArrow();
        ShowEdge();
        _bar = new AppBar(this, Settings.Edge, Settings.Device);
        _bar.Placed += () => _panel.Place(CurrentScreen, Settings.Edge);
    }

    internal StripSettings Settings { get; private set; }

    internal TodayModel Today { get; }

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

using System.Windows;
using System.Windows.Media;
using LifeOs.Desktop.Docking;

namespace LifeOs.Desktop;

/// <summary>The docked strip. Every button opens the same panel for now: this is a proof of the docking.</summary>
public partial class StripWindow : Window
{
    private readonly string _settingsPath;
    private readonly AppBar _bar;
    private readonly PanelWindow _panel;

    internal StripWindow(string settingsPath)
    {
        InitializeComponent();
        _settingsPath = settingsPath;
        Settings = StripSettings.Load(settingsPath);
        App.UseTheme(Settings.Theme);

        _panel = new PanelWindow(this);
        _panel.IsVisibleChanged += (_, _) => TurnArrow();
        ShowEdge();
        _bar = new AppBar(this, Settings.Edge, Settings.Device);
        _bar.Placed += () => _panel.Place(CurrentScreen, Settings.Edge);
    }

    internal StripSettings Settings { get; private set; }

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
            _panel.Open(CurrentScreen, Settings.Edge);
        }
    }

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

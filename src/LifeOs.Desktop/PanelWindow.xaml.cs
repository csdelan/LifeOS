using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using LifeOs.Desktop.Docking;
using LifeOs.Desktop.Live;

namespace LifeOs.Desktop;

/// <summary>
/// What the strip opens. It floats over the other windows and reserves no room, so opening it
/// never moves them. Esc, or a click anywhere else, closes it.
/// </summary>
public partial class PanelWindow : Window
{
    private readonly StripWindow _strip;

    internal PanelWindow(StripWindow strip)
    {
        InitializeComponent();
        _strip = strip;
        DataContext = strip.Today;

        nint handle = new WindowInteropHelper(this).EnsureHandle();
        Native.SetWindowLongPtr(handle, Native.GwlExStyle, Native.GetWindowLongPtr(handle, Native.GwlExStyle) | Native.WsExToolWindow);
        int round = 2;
        Native.DwmSetWindowAttribute(handle, 33, ref round, sizeof(int)); // Windows 11's corners and shadow; older ones refuse

        // A click on the strip is the strip's to answer, or it would close the panel and open it again.
        Deactivated += (_, _) =>
        {
            if (!_strip.IsMouseOver)
            {
                Hide();
            }
        };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                Hide();
            }
        };
    }

    internal void Open(Screen screen, DockEdge edge)
    {
        ShowChoices(screen);
        Place(screen, edge);
        Show();
        Place(screen, edge); // again: showing on a screen of another DPI resizes it
        Activate();
        if (SystemParameters.ClientAreaAnimation)
        {
            Body.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)));
        }
    }

    internal void Place(Screen screen, DockEdge edge)
    {
        Arrange(edge);
        PixelRect at = DockGeometry.Panel(screen.WorkArea, edge, screen.Dpi);
        Native.SetWindowPos(
            new WindowInteropHelper(this).Handle, Native.HwndTopmost, at.Left, at.Top, at.Width, at.Height, Native.SwpNoActivate);
    }

    private void Arrange(DockEdge edge)
    {
        bool top = edge == DockEdge.Top;
        Sections.RowDefinitions.Clear();
        Sections.ColumnDefinitions.Clear();
        if (top)
        {
            Sections.ColumnDefinitions.Add(new ColumnDefinition());
            Sections.ColumnDefinitions.Add(new ColumnDefinition());
        }
        else
        {
            Sections.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Sections.RowDefinitions.Add(new RowDefinition());
        }

        NowPart.Margin = new Thickness(0, 0, top ? 32 : 0, 0);
        Grid.SetRow(TodayPart, top ? 0 : 1);
        Grid.SetColumn(TodayPart, top ? 1 : 0);
    }

    private void ShowChoices(Screen current)
    {
        StripSettings settings = _strip.Settings;
        Fill(Edges, Enum.GetValues<DockEdge>(), e => e.ToString(), settings.Edge, e => _strip.Settings with { Edge = e });
        Fill(Looks, Enum.GetValues<StripTheme>(), ThemeName, settings.Theme, t => _strip.Settings with { Theme = t });

        IReadOnlyList<Screen> screens = Screens.All();
        ScreensLabel.Visibility = ScreenChoices.Visibility = screens.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        Fill(
            ScreenChoices,
            screens.Select(s => s.Device),
            d => d.Replace(@"\\.\DISPLAY", "Screen ", StringComparison.Ordinal),
            current.Device,
            d => _strip.Settings with { Device = d });

        if (!_strip.Docked.Reserves)
        {
            Status.Visibility = Visibility.Visible;
            Status.Text = "Windows refused to reserve room, so other windows can cover this strip's place.";
        }
    }

    private static string ThemeName(StripTheme theme) => theme == StripTheme.Windows ? "Windows 11" : theme.ToString();

    private void Fill<T>(Panel into, IEnumerable<T> choices, Func<T, string> name, T current, Func<T, StripSettings> pick)
    {
        into.Children.Clear();
        foreach (T choice in choices)
        {
            RadioButton button = new()
            {
                Content = name(choice),
                GroupName = into.Name,
                IsChecked = Equals(choice, current),
                Style = (Style)FindResource("Choice"),
            };
            button.Checked += (_, _) => _strip.Apply(pick(choice));
            into.Children.Add(button);
        }
    }

    private async void OnTime(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is TaskLine task)
        {
            await _strip.Today.TimeAsync(task.Id, task.Does);
        }
    }

    private async void OnPauseOrResume(object sender, RoutedEventArgs e) => await _strip.Today.PauseOrResumeAsync();

    private async void OnStop(object sender, RoutedEventArgs e) => await _strip.Today.StopAsync();

    private void OnComplete(object sender, RoutedEventArgs e) => _strip.Today.AskToComplete();

    private async void OnYes(object sender, RoutedEventArgs e) => await _strip.Today.AnswerAsync(true);

    private async void OnNo(object sender, RoutedEventArgs e) => await _strip.Today.AnswerAsync(false);

    /// <summary>The browser takes over and this panel closes behind it; it opens again with what came of it.</summary>
    private async void OnSignIn(object sender, RoutedEventArgs e)
    {
        SignIn.IsEnabled = false;
        await _strip.Account.SignInAsync();
        SignIn.IsEnabled = true;
        if (!IsVisible)
        {
            _strip.OpenPanel();
        }
    }

    private async void OnSignOut(object sender, RoutedEventArgs e) => await _strip.Account.SignOutAsync();

    private void OnQuit(object sender, RoutedEventArgs e) => Application.Current.Shutdown();
}

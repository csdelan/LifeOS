using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using LifeOs.Desktop.Docking;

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
        SparkBox.Focus();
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
        for (int i = 0; i < (top ? 3 : 1); i++)
        {
            Sections.ColumnDefinitions.Add(new ColumnDefinition());
        }

        for (int i = 0; i < (top ? 2 : 5); i++)
        {
            Sections.RowDefinitions.Add(new RowDefinition { Height = i == (top ? 1 : 4) ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
        }

        Put(FocusPart, 0, 0, top);
        Put(TodayPart, top ? 0 : 1, top ? 1 : 0, top);
        Put(NudgePart, top ? 1 : 2, 0, top);
        Put(SetupPart, top ? 1 : 3, top ? 1 : 0, top);
        Put(SparkPart, top ? 0 : 4, top ? 2 : 0, top);
        Grid.SetRowSpan(SparkPart, top ? 2 : 1);
        SparkPart.VerticalAlignment = top ? VerticalAlignment.Top : VerticalAlignment.Bottom;
    }

    private static void Put(FrameworkElement part, int row, int column, bool top)
    {
        Grid.SetRow(part, row);
        Grid.SetColumn(part, column);
        Thickness margin = part.Margin;
        part.Margin = new Thickness(margin.Left, margin.Top, top && column < 2 ? 36 : 0, margin.Bottom);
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

    private void OnQuit(object sender, RoutedEventArgs e) => Application.Current.Shutdown();
}

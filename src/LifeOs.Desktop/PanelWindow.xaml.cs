using System.Globalization;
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
    private bool _closeOnSave;

    internal PanelWindow(StripWindow strip)
    {
        InitializeComponent();
        _strip = strip;
        DataContext = strip.Today;
        SparkPart.DataContext = strip.Capture;
        strip.Today.PropertyChanged += (_, _) => ShowSpark();
        ShowSpark();

        nint handle = new WindowInteropHelper(this).EnsureHandle();
        Native.SetWindowLongPtr(handle, Native.GwlExStyle, Native.GetWindowLongPtr(handle, Native.GwlExStyle) | Native.WsExToolWindow);
        int round = 2;
        Native.DwmSetWindowAttribute(handle, 33, ref round, sizeof(int)); // Windows 11's corners and shadow; older ones refuse

        // A click on the strip is the strip's to answer, or it would close the panel and open it again.
        // A recording stays in sight until it's dealt with.
        Deactivated += (_, _) =>
        {
            if (!_strip.IsMouseOver && _strip.Capture.Typing)
            {
                Hide();
            }
        };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                _strip.Capture.Discard(); // as the web's Escape does (CAP-1)
                Hide();
            }
        };
    }

    internal void Open(Screen screen, DockEdge edge)
    {
        _closeOnSave = false;
        Lists.ScrollToTop(); // where today's objectives are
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
            Sections.ColumnDefinitions.Add(new ColumnDefinition());
        }
        else
        {
            Sections.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Sections.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Sections.RowDefinitions.Add(new RowDefinition());
        }

        SparkPart.Margin = NowPart.Margin = new Thickness(0, 0, top ? 32 : 0, 0);
        Grid.SetRow(NowPart, top ? 0 : 1);
        Grid.SetColumn(NowPart, top ? 1 : 0);
        Grid.SetRow(TodayPart, top ? 0 : 2);
        Grid.SetColumn(TodayPart, top ? 2 : 0);
    }

    private void ShowChoices(Screen current)
    {
        StripSettings settings = _strip.Settings;
        Fill(Edges, Enum.GetValues<DockEdge>(), e => e.ToString(), settings.Edge, e => _strip.Settings with { Edge = e });
        Fill(Looks, Enum.GetValues<StripTheme>(), ThemeName, settings.Theme, t => _strip.Settings with { Theme = t });
        Fill(Nudges, [60, 90, 120, 0], m => m == 0 ? "Never" : TodayModel.FormatTracked(m * 60), settings.NudgeMinutes, m => _strip.Settings with { NudgeMinutes = m });
        Fill(PickHours, [9, StripSettings.MidMorning, 11, 0], h => h == 0 ? "Never" : $"{h} AM", settings.PickHour, h => _strip.Settings with { PickHour = h });
        NudgesOff.Visibility = Notices.Allowed ? Visibility.Collapsed : Visibility.Visible;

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

    /// <summary>Nothing can be captured signed out; the draft waits in the model.</summary>
    private void ShowSpark() => SparkPart.Visibility = _strip.Today.SignedIn ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Puts the cursor in the Spark box, and closes the panel once that Spark is saved.</summary>
    internal void FocusSpark()
    {
        _closeOnSave = true;
        SparkBox.Focus();
        SparkBox.CaretIndex = SparkBox.Text.Length;
    }

    /// <summary>Enter captures, or stops a recording; Ctrl+Enter and Shift+Enter break the line.</summary>
    private async void OnSparkKey(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || Keyboard.Modifiers == ModifierKeys.Shift)
        {
            return;
        }

        e.Handled = true;
        if (_strip.Capture.Recording)
        {
            await StopAsync();
        }
        else if (Keyboard.Modifiers != ModifierKeys.None)
        {
            if (!_strip.Capture.Locked)
            {
                SparkBox.SelectedText = Environment.NewLine;
                SparkBox.CaretIndex += Environment.NewLine.Length;
            }
        }
        else
        {
            await SaveAsync();
        }
    }

    private async void OnCapture(object sender, RoutedEventArgs e) => await SaveAsync();

    private void OnDiscard(object sender, RoutedEventArgs e) => _strip.Capture.Discard();

    private void OnPlay(object sender, RoutedEventArgs e) => _strip.Capture.Play();

    private async void OnMic(object sender, RoutedEventArgs e)
    {
        if (_strip.Capture.Recording)
        {
            await StopAsync();
        }
        else if (_strip.Capture.Reviewing)
        {
            _strip.Capture.Discard(); // record it again
            await _strip.Capture.RecordAsync();
        }
        else
        {
            await _strip.Capture.RecordAsync();
        }
    }

    /// <summary>Keeps the newest words in sight while they're being said.</summary>
    private void OnWords(object sender, TextChangedEventArgs e)
    {
        if (_strip.Capture.Recording)
        {
            SparkBox.ScrollToEnd();
        }
    }

    /// <summary>Stops, with the cursor in the words to check.</summary>
    internal async Task StopAsync()
    {
        await _strip.Capture.StopAsync();
        SparkBox.Focus();
        SparkBox.CaretIndex = SparkBox.Text.Length;
    }

    private async Task SaveAsync()
    {
        if (await _strip.Capture.SaveAsync() && _closeOnSave)
        {
            Hide();
        }
    }

    private async void OnTime(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is TaskLine task)
        {
            await _strip.Today.TimeAsync(task.Id, task.Does);
        }
    }

    /// <summary>Stars a task for today, or takes its star off.</summary>
    private async void OnPick(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is TaskLine task)
        {
            await _strip.Today.PickAsync(task.Id, !task.Picked);
        }
    }

    private void OnAddObjective(object sender, RoutedEventArgs e) => _strip.Today.Adding = true;

    private void OnStopAdding(object sender, RoutedEventArgs e) => _strip.Today.Adding = false;

    private async void OnPickNamed(object sender, RoutedEventArgs e) => await _strip.Today.PickNamedAsync();

    private async void OnFindKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await _strip.Today.PickNamedAsync();
        }
    }

    private void OnPark(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is TaskLine task)
        {
            _strip.Today.AskToPark(task.Id);
        }
    }

    private void OnParkAgain(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is BackLine back)
        {
            _strip.Today.AskToPark(back.Item);
        }
    }

    private async void OnDismissBack(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is BackLine back)
        {
            await _strip.Today.DismissAsync(back.Item);
        }
    }

    /// <summary>Opens it in the web's Inbox, where it can be promoted, related or read in full.</summary>
    private void OnOpenBack(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is BackLine back)
        {
            OpenOnWeb(back.Item);
        }
    }

    private void OpenOnWeb(Guid item) => _strip.Browse(WebPages.InboxItem(_strip.Settings.ServerAddress, item));

    /// <summary>A task of today's, or one that's done.</summary>
    private void OnOpenTask(object sender, RoutedEventArgs e)
    {
        switch (((FrameworkElement)sender).DataContext)
        {
            case TaskLine task:
                _strip.OpenTask(task.Id);
                break;
            case DoneRow done:
                _strip.OpenTask(done.Id);
                break;
        }
    }

    private void OnOpenTimed(object sender, RoutedEventArgs e) => _strip.OpenTimed();

    private void OnView(object sender, RoutedEventArgs e) => Lists?.ScrollToTop();

    private async void OnUndo(object sender, RoutedEventArgs e) => await _strip.Today.UndoAsync();

    private void OnOpenItem(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is InboxLine line)
        {
            _strip.Today.OpenItem(line.Item);
        }
    }

    private void OnParkItem(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is InboxLine line)
        {
            _strip.Today.AskToPark(line.Item);
        }
    }

    private async void OnDismissItem(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is InboxLine line)
        {
            await _strip.Today.DismissAsync(line.Item);
        }
    }

    private void OnOpenOnWeb(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is InboxLine line)
        {
            OpenOnWeb(line.Item);
        }
    }

    private void OnDraftTask(object sender, RoutedEventArgs e) => _strip.Today.DraftTask();

    private void OnDropDraft(object sender, RoutedEventArgs e) => _strip.Today.DropDraft();

    private async void OnMakeTask(object sender, RoutedEventArgs e) => await _strip.Today.MakeTaskAsync();

    private async void OnMakeTaskToday(object sender, RoutedEventArgs e) => await _strip.Today.MakeTaskAsync(forToday: true);

    private async void OnTitleKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await _strip.Today.MakeTaskAsync();
        }
    }

    /// <summary>Puts the cursor in the title, ready to change.</summary>
    private void OnTitleShown(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is TextBox { IsVisible: true } title)
        {
            title.Focus();
            title.CaretIndex = title.Text.Length;
            title.BringIntoView();
        }
    }

    private async void OnParkUntil(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is NamedDay day)
        {
            await _strip.Today.ParkAsync(day.Day);
        }
    }

    /// <summary>Opened under the last task in sight, the days would be past the list's end.</summary>
    private void OnChoicesShown(object sender, RoutedEventArgs e) => ((FrameworkElement)sender).BringIntoView();

    private void OnPickParkDay(object sender, RoutedEventArgs e) => _strip.Today.PickParkDay();

    private async void OnPickDay(object sender, RoutedEventArgs e) => await _strip.Capture.PickDayAsync();

    private async void OnDay(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is DayCell day)
        {
            await day.PickAsync();
        }
    }

    private void OnTurnMonth(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: MonthModel month, Tag: string months })
        {
            month.Turn(int.Parse(months, CultureInfo.InvariantCulture));
        }
    }

    private async void OnPauseOrResume(object sender, RoutedEventArgs e) => await _strip.Today.PauseOrResumeAsync();

    private async void OnStop(object sender, RoutedEventArgs e) => await _strip.Today.StopAsync();

    private async void OnComplete(object sender, RoutedEventArgs e) => await _strip.Today.CompleteAsync();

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

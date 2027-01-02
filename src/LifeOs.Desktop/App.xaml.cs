using System.Windows;

namespace LifeOs.Desktop;

public partial class App : Application
{
    private Mutex? _single;
    private StripWindow? _strip;

    internal static void UseTheme(StripTheme theme) =>
        Current.Resources.MergedDictionaries[^1] = new ResourceDictionary
        {
            Source = new Uri($"Themes/{theme}.xaml", UriKind.Relative),
        };

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        int check = Array.IndexOf(e.Args, "--check");
        if (check >= 0)
        {
            SelfCheck.Run(e.Args.ElementAtOrDefault(check + 1) ?? "strip-check");
            return;
        }

        _single = new Mutex(initiallyOwned: true, "LifeOs.Desktop", out bool first);
        if (!first)
        {
            Shutdown();
            return;
        }

        // Windows holds the strip's room until it's given back, so a crash gives it back too.
        DispatcherUnhandledException += (_, _) => _strip?.Undock();
        SessionEnding += (_, _) => _strip?.Undock();

        StripSettings settings = StripSettings.Load(StripSettings.DefaultPath);
        Account account = new(settings.ServerAddress);
        _strip = new StripWindow(StripSettings.DefaultPath, settings, account.Today, account.Capture, account);
        Notices notices = new(account.Today, Dispatcher, () => _strip.OpenPanel());
        account.NudgeAfter = () => _strip.Settings.NudgeAfter;
        account.Nudged += notices.Show;
        account.PickHour = () => _strip.Settings.PickHour;
        account.PickNudged += notices.AskToPick;
        _strip.Show();
        account.Start();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _strip?.Undock();
        _single?.Dispose();
        base.OnExit(e);
    }
}

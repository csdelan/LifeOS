using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Threading;
using LifeOs.Desktop.Docking;
using LifeOs.Desktop.Live;
using Microsoft.Win32;

namespace LifeOs.Desktop;

/// <summary>Signing in and out, which the panel's buttons ask for.</summary>
internal interface IAccount
{
    Task SignInAsync();

    Task SignOutAsync();
}

/// <summary>The strip's connection to LifeOS: its sign-in, its model, and when that reads again.</summary>
internal sealed class Account : IAccount
{
    /// <summary>
    /// How often it looks for a change made elsewhere, such as a timer started on the web. The
    /// server sleeps when nobody asks, so it isn't more often, and not at all while Chris is away.
    /// </summary>
    private static readonly TimeSpan Look = TimeSpan.FromMinutes(5);

    private readonly Session _session;
    private readonly DispatcherTimer _second = new() { Interval = TimeSpan.FromSeconds(1) };
    private long _looked = Environment.TickCount64;
    private bool _signingIn;

    public Account(Uri server)
    {
        HttpClient api = new() { BaseAddress = server, Timeout = Timeout.InfiniteTimeSpan }; // Web.SendAsync times each call
        PublicConfig? config = null;
        async Task<PublicConfig> ConfigAsync(CancellationToken ct) => config ??= await PublicConfig.ReadAsync(api, ct);

        _session = new Session(new HttpClient { Timeout = Timeout.InfiniteTimeSpan }, ConfigAsync, new ProtectedToken(), TimeProvider.System);
        LifeOsClient lifeOs = new(api, _session.TokenAsync, ConfigAsync, TimeProvider.System);
        Today = new TodayModel(lifeOs, TimeProvider.System);
        Capture = new CaptureModel(lifeOs, new WindowsRecorder(Dispatcher.CurrentDispatcher), TimeProvider.System, why => Today.SetSignedIn(false, why));
    }

    public TodayModel Today { get; }

    public CaptureModel Capture { get; }

    /// <summary>How long a timer may run before <see cref="Nudged"/>; null is never.</summary>
    public Func<TimeSpan?> NudgeAfter { get; set; } = () => null;

    public event Action<TimerNudge>? Nudged;

    /// <summary>The hour from which <see cref="PickNudged"/> asks for the day's objectives; 0 is never.</summary>
    public Func<int> PickHour { get; set; } = () => 0;

    public event Action? PickNudged;

    public async void Start()
    {
        _second.Tick += OnSecond;
        _second.Start();
        Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
        SystemEvents.PowerModeChanged += (_, e) =>
        {
            if (e.Mode == PowerModes.Resume)
            {
                // The network takes a moment to come back after sleep.
                dispatcher.BeginInvoke(() => _looked = Environment.TickCount64 - (long)(Look - TimeSpan.FromSeconds(10)).TotalMilliseconds);
            }
        };

        Today.SetSignedIn(_session.SignedIn);
        await Today.RefreshAsync();
    }

    public async Task SignInAsync()
    {
        if (_signingIn)
        {
            return;
        }

        _signingIn = true;
        try
        {
            await _session.SignInAsync((start, ct) => SignInReturn.WaitAsync(start, Open, ct), CancellationToken.None);
            Today.SetSignedIn(true);
        }
        catch (LifeOsException ex)
        {
            Today.SetSignedIn(false, ex.Message);
        }
        finally
        {
            _signingIn = false;
        }
    }

    public async Task SignOutAsync()
    {
        Today.SetSignedIn(false);
        await _session.SignOutAsync(CancellationToken.None);
    }

    private static void Open(Uri page) => Process.Start(new ProcessStartInfo(page.AbsoluteUri) { UseShellExecute = true })?.Dispose();

    private async void OnSecond(object? sender, EventArgs e)
    {
        Today.Tick();
        Capture.Tick();
        if (Away())
        {
            return; // what a long timer has to ask waits until he's back
        }

        if (NudgeAfter() is { } after && await Today.NudgeAsync(after) is { } nudge)
        {
            Nudged?.Invoke(nudge);
        }

        if (PickHour() is > 0 and int hour && await Today.PickNudgeAsync(hour))
        {
            PickNudged?.Invoke();
        }

        if (Environment.TickCount64 - _looked < Look.TotalMilliseconds)
        {
            return;
        }

        _looked = Environment.TickCount64;
        if (!Today.Busy)
        {
            await Today.RefreshAsync();
        }
    }

    private static bool Away()
    {
        Native.LastInput last = new() { Size = System.Runtime.InteropServices.Marshal.SizeOf<Native.LastInput>() };
        return Native.GetLastInputInfo(ref last) && unchecked((uint)Environment.TickCount - last.Tick) > Look.TotalMilliseconds;
    }

    /// <summary>The refresh token, encrypted by Windows so only this Windows account on this computer can read it.</summary>
    private sealed class ProtectedToken : ITokenStore
    {
        private static readonly string File = Path.Combine(Path.GetDirectoryName(StripSettings.DefaultPath)!, "desktop-session.bin");

        public string? Read()
        {
            try
            {
                return Encoding.UTF8.GetString(ProtectedData.Unprotect(System.IO.File.ReadAllBytes(File), null, DataProtectionScope.CurrentUser));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
            {
                return null;
            }
        }

        public void Write(string? refreshToken)
        {
            try
            {
                if (refreshToken is null)
                {
                    System.IO.File.Delete(File);
                    return;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(File)!);
                string next = File + ".new";
                System.IO.File.WriteAllBytes(next, ProtectedData.Protect(Encoding.UTF8.GetBytes(refreshToken), null, DataProtectionScope.CurrentUser));
                System.IO.File.Move(next, File, overwrite: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
            {
                // Still signed in until the app closes; the next run asks again.
            }
        }
    }
}

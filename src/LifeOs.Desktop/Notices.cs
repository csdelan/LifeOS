using System.Windows.Threading;
using LifeOs.Desktop.Live;
using Microsoft.Toolkit.Uwp.Notifications;
using Windows.UI.Notifications;

namespace LifeOs.Desktop;

/// <summary>Windows notifications. There's one about the timer at most: a newer one takes its place, and it goes once that timer stops.</summary>
internal sealed class Notices
{
    private const string Timer = "timer";

    private readonly TodayModel _today;
    private TimerNudge? _shown;

    /// <param name="open">What a click on the notification itself does.</param>
    public Notices(TodayModel today, Dispatcher dispatcher, Action open)
    {
        _today = today;
        today.PropertyChanged += (_, _) =>
        {
            if (_shown is { } about && !(today.Running && today.Active?.SubjectId == about.Task))
            {
                Clear();
            }
        };

        // Windows calls on a thread of its own, also for one clicked in its notification list.
        ToastNotificationManagerCompat.OnActivated += clicked => dispatcher.BeginInvoke(async () =>
        {
            if (!await AnswerAsync(clicked.Argument))
            {
                open();
            }
        });
    }

    /// <summary>Windows shows this app's notifications. Chris can turn them off there.</summary>
    public static bool Allowed
    {
        get
        {
            try
            {
                return ToastNotificationManagerCompat.CreateToastNotifier().Setting == NotificationSetting.Enabled;
            }
            catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or UnauthorizedAccessException)
            {
                return false;
            }
        }
    }

    public void Show(TimerNudge nudge)
    {
        try
        {
            new ToastContentBuilder()
                .AddArgument("open", "timer")
                .AddText(nudge.Title)
                .AddText(nudge.Says)
                .AddButton(new ToastButton("Stop the timer", StopArgument(nudge.Task)))
                .AddButton(new ToastButtonDismiss("Still on it"))
                .Show(toast => toast.Tag = Timer);
            _shown = nudge;
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or UnauthorizedAccessException)
        {
            // Windows won't show one; the strip still shows the clock.
        }
    }

    public static string StopArgument(Guid task) => $"stop={task}";

    /// <summary>Stops the timer it asked about. False when there's something to see in the panel instead.</summary>
    public async Task<bool> AnswerAsync(string argument)
    {
        if (!argument.StartsWith("stop=", StringComparison.Ordinal) || !Guid.TryParse(argument["stop=".Length..], out Guid task))
        {
            return false;
        }

        // An old notification must not stop the timer of something else.
        if (!_today.Running || _today.Active?.SubjectId != task)
        {
            return false;
        }

        await _today.StopAsync();
        return !(_today.Running && _today.Active?.SubjectId == task);
    }

    private void Clear()
    {
        _shown = null;
        try
        {
            ToastNotificationManagerCompat.History.Remove(Timer);
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or UnauthorizedAccessException)
        {
            // It stays in Windows' list until it's dismissed there.
        }
    }
}

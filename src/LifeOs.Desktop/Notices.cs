using System.Windows.Threading;
using LifeOs.Desktop.Live;
using Microsoft.Toolkit.Uwp.Notifications;
using Windows.UI.Notifications;

namespace LifeOs.Desktop;

/// <summary>
/// Windows notifications: one about a timer left running, one that the day has no objectives. A newer
/// one takes the older one's place, and each goes once what it asks is settled.
/// </summary>
internal sealed class Notices
{
    private const string Timer = "timer";
    private const string Objectives = "objectives";

    private readonly TodayModel _today;
    private TimerNudge? _shown;
    private bool _asksToPick;

    /// <param name="open">What a click on the notification itself does.</param>
    public Notices(TodayModel today, Dispatcher dispatcher, Action open)
    {
        _today = today;
        today.PropertyChanged += (_, _) =>
        {
            if (_shown is { } about && !(today.Running && today.Active?.SubjectId == about.Task))
            {
                _shown = null;
                Clear(Timer);
            }

            if (_asksToPick && today.Objectives.Count > 0)
            {
                _asksToPick = false;
                Clear(Objectives);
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
        _shown = nudge;
        Show(Timer, nudge.Title, nudge.Says, new ToastButton("Stop the timer", StopArgument(nudge.Task)), "Still on it");
    }

    public void AskToPick()
    {
        _asksToPick = true;
        Show(Objectives, "What matters most today?", "You haven't picked any objectives yet.", new ToastButton("Pick them", "open"), "Not now");
    }

    private static void Show(string tag, string title, string text, ToastButton button, string dismiss)
    {
        try
        {
            new ToastContentBuilder()
                .AddArgument("open", tag)
                .AddText(title)
                .AddText(text)
                .AddButton(button)
                .AddButton(new ToastButtonDismiss(dismiss))
                .Show(toast => toast.Tag = tag);
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or UnauthorizedAccessException)
        {
            // Windows won't show one; the strip still shows the clock and the day.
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

    private static void Clear(string tag)
    {
        try
        {
            ToastNotificationManagerCompat.History.Remove(tag);
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or UnauthorizedAccessException)
        {
            // It stays in Windows' list until it's dismissed there.
        }
    }
}

using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using LifeOS.App.Services;

namespace LifeOS.App;

/// <summary>
/// Keeps the app alive and shows a live notification (running time, pause, stop, cancel) while a timer or stopwatch is
/// running, like any other timer app. It stops as soon as the timer stops. On Android 16 and newer it asks to be a
/// "Live Update", which phones show in the status bar and on the lock screen (Samsung: the Now Bar).
/// </summary>
[Service(Name = "com.lifecraft.app.TimerService", Exported = false, ForegroundServiceType = ForegroundService.TypeSpecialUse)]
public class TimerService : Service
{
    public const string ChannelId = "lifeos_timer";
    private const int NotificationId = 4242;
    public const string ActionShow = "com.lifecraft.app.TIMER_SHOW";
    public const string ActionPause = "com.lifecraft.app.TIMER_PAUSE";
    public const string ActionResume = "com.lifecraft.app.TIMER_RESUME";
    public const string ActionStop = "com.lifecraft.app.TIMER_STOP";
    public const string ActionCancel = "com.lifecraft.app.TIMER_CANCEL";
    public const string ActionDismissed = "com.lifecraft.app.TIMER_DISMISSED";

    /// <summary>The user swiped the notification away: it is not pushed to the status bar again for this timer.</summary>
    internal static bool Dismissed;

    public override IBinder? OnBind(Intent? intent) => null;

    public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId)
    {
        try { return Handle(intent); }
        catch
        {
            // A notification problem must never crash the app: the timer keeps working without it.
            try { StopSelf(); } catch { }
            return StartCommandResult.NotSticky;
        }
    }

    private StartCommandResult Handle(Intent? intent)
    {
        var timer = IPlatformApplication.Current?.Services.GetService<FocusTimer>();
        switch (intent?.Action)
        {
            case ActionPause:
                timer?.Pause();
                return StartCommandResult.Sticky;
            case ActionResume:
                timer?.Start();
                return StartCommandResult.Sticky;
            case ActionStop:
            case ActionCancel:
                // Stop saves the time; cancel throws it away.
                timer?.Stop(save: intent.Action == ActionStop);
                StopForeground(StopForegroundFlags.Remove);
                StopSelf();
                return StartCommandResult.NotSticky;
            case ActionDismissed:
                Dismissed = true;
                return StartCommandResult.Sticky;
        }

        string title = intent?.GetStringExtra("title") ?? "Timer";
        string text = intent?.GetStringExtra("text") ?? "";
        bool running = intent?.GetBooleanExtra("running", true) ?? true;
        bool countdown = intent?.GetBooleanExtra("countdown", true) ?? true;
        long baseMs = intent?.GetLongExtra("base", 0) ?? 0;

        EnsureChannel();
        var notification = Build(title, text, running, countdown, baseMs);
        if (OperatingSystem.IsAndroidVersionAtLeast(29))
            StartForeground(NotificationId, notification, ForegroundService.TypeSpecialUse);
        else
            StartForeground(NotificationId, notification);
        return StartCommandResult.Sticky;
    }

    private void EnsureChannel()
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(26)) return;
        var nm = (NotificationManager?)GetSystemService(NotificationService);
        nm?.CreateNotificationChannel(new NotificationChannel(ChannelId, "Timer", NotificationImportance.Low)
        {
            Description = "Shows the running timer or stopwatch",
        });
    }

    private PendingIntent Action(string action, int code) =>
        PendingIntent.GetService(this, code, new Intent(this, typeof(TimerService)).SetAction(action),
            PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;

    private Notification Build(string title, string text, bool running, bool countdown, long baseMs)
    {
        Notification.Builder b = OperatingSystem.IsAndroidVersionAtLeast(26) ? new Notification.Builder(this, ChannelId) : new Notification.Builder(this);
        b.SetSmallIcon(Android.Resource.Drawable.IcLockIdleAlarm)
         .SetContentTitle(title)
         .SetOngoing(true)
         .SetOnlyAlertOnce(true)
         .SetCategory(Notification.CategoryProgress);

        if (running)
        {
            b.SetContentText(countdown ? "Time left" : "Time passed")
             .SetShowWhen(true).SetWhen(baseMs).SetUsesChronometer(true);
            if (OperatingSystem.IsAndroidVersionAtLeast(24)) b.SetChronometerCountDown(countdown);
        }
        else b.SetContentText("Paused at " + text).SetShowWhen(false);

        var launch = PackageManager?.GetLaunchIntentForPackage(PackageName!);
        if (launch != null)
            b.SetContentIntent(PendingIntent.GetActivity(this, 0, launch, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent));

        b.AddAction(new Notification.Action.Builder(0, running ? "Pause" : "Resume", Action(running ? ActionPause : ActionResume, 1)).Build());
        b.AddAction(new Notification.Action.Builder(0, "Stop & save", Action(ActionStop, 2)).Build());
        b.AddAction(new Notification.Action.Builder(0, "Cancel", Action(ActionCancel, 3)).Build());
        b.SetDeleteIntent(Action(ActionDismissed, 4));

        // Live Update (Android 16+). Older versions ignore these two values.
        if (!Dismissed)
        {
            var extras = new Bundle();
            extras.PutBoolean("android.requestPromotedOngoing", true);
            if (!running) extras.PutString("android.shortCriticalText", "Paused");
            b.AddExtras(extras);
        }
        return b.Build()!;
    }
}

/// <summary>Called by the timer: shows or updates the live notification, or removes it.</summary>
public sealed class AndroidTimerOngoing : ITimerOngoing
{
    public void Update(TimerOngoingState state)
    {
        try
        {
            var ctx = Android.App.Application.Context;
            var intent = new Intent(ctx, typeof(TimerService)).SetAction(TimerService.ActionShow);
            intent.PutExtra("title", state.Title);
            intent.PutExtra("text", state.DisplayText);
            intent.PutExtra("running", state.Running);
            intent.PutExtra("countdown", state.Countdown);
            intent.PutExtra("base", state.ChronometerBaseMs);
            if (OperatingSystem.IsAndroidVersionAtLeast(26)) ctx.StartForegroundService(intent);
            else ctx.StartService(intent);
        }
        catch { /* the timer itself keeps working without the notification */ }
    }

    public void Hide()
    {
        // The next timer may be shown in the status bar again.
        TimerService.Dismissed = false;
        try
        {
            var ctx = Android.App.Application.Context;
            ctx.StopService(new Intent(ctx, typeof(TimerService)));
        }
        catch { }
    }
}

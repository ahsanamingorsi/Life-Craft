using System.Text.Json;
using Android.App;
using Android.Content;
using LifeOS.App.Services;

namespace LifeOS.App;

/// <summary>
/// Android alarms for class, travel and task reminders. The list is also saved in the app's preferences,
/// so it can be set again after the phone restarts or the app is updated.
/// </summary>
public static class ReminderAlarms
{
    private const string Prefs = "lifeos_reminders";
    private const string ListKey = "items";
    private const int FirstCode = 20000;

    private sealed record Saved(int Code, long At, string Title, string Body);

    public static void Replace(Context context, IReadOnlyList<ScheduledReminder> reminders)
    {
        var manager = (AlarmManager?)context.GetSystemService(Context.AlarmService);
        if (manager == null) return;

        foreach (var old in Load(context))
            manager.Cancel(Pending(context, old));

        var list = reminders.Select((r, i) => new Saved(FirstCode + i, new DateTimeOffset(r.At).ToUnixTimeMilliseconds(), r.Title, r.Body)).ToList();
        context.GetSharedPreferences(Prefs, FileCreationMode.Private)!.Edit()!.PutString(ListKey, JsonSerializer.Serialize(list))!.Apply();
        foreach (var item in list) Set(context, manager, item);
    }

    public static void Restore(Context context)
    {
        var manager = (AlarmManager?)context.GetSystemService(Context.AlarmService);
        if (manager == null) return;
        long now = DateTimeOffset.Now.ToUnixTimeMilliseconds();
        foreach (var item in Load(context).Where(i => i.At > now)) Set(context, manager, item);
    }

    private static List<Saved> Load(Context context)
    {
        try
        {
            var json = context.GetSharedPreferences(Prefs, FileCreationMode.Private)!.GetString(ListKey, null);
            return json == null ? new() : JsonSerializer.Deserialize<List<Saved>>(json) ?? new();
        }
        catch { return new(); }
    }

    private static PendingIntent Pending(Context context, Saved item)
    {
        var intent = new Intent(context, typeof(ReminderReceiver));
        intent.PutExtra("title", item.Title);
        intent.PutExtra("body", item.Body);
        return PendingIntent.GetBroadcast(context, item.Code, intent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;
    }

    private static void Set(Context context, AlarmManager manager, Saved item)
    {
        try
        {
            // Exact when the phone allows it; otherwise Android may deliver it a few minutes late.
            if (OperatingSystem.IsAndroidVersionAtLeast(31) && !manager.CanScheduleExactAlarms())
                manager.SetAndAllowWhileIdle(AlarmType.RtcWakeup, item.At, Pending(context, item));
            else
                manager.SetExactAndAllowWhileIdle(AlarmType.RtcWakeup, item.At, Pending(context, item));
        }
        catch { /* one refused alarm must not stop the others */ }
    }
}

[BroadcastReceiver(Name = "com.lifecraft.app.ReminderReceiver", Exported = false)]
public class ReminderReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        var title = intent?.GetStringExtra("title");
        if (title != null) new AndroidNotifier().Show(title, intent!.GetStringExtra("body") ?? "");
    }
}

[BroadcastReceiver(Name = "com.lifecraft.app.BootReceiver", Exported = false)]
[IntentFilter(new[] { Intent.ActionBootCompleted, Intent.ActionMyPackageReplaced })]
public class BootReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context == null) return;
        ReminderAlarms.Restore(context);
        StrictAlarmClock.Restore(context);
        // The widgets' next-change alarm was lost too.
        Widgets.WidgetUpdater.Request();
    }
}

public sealed class AndroidBackgroundReminders : IBackgroundReminders
{
    public void ReplaceAll(IReadOnlyList<ScheduledReminder> reminders) =>
        ReminderAlarms.Replace(Android.App.Application.Context, reminders);
}

using System.Text.Json;
using Android.App;
using Android.Content;
using Android.Media;
using Android.OS;
using LifeOS.App.Services;
using LifeOS.MVC.Data;
using LifeOS.MVC.Services;
using AndroidSettings = Android.Provider.Settings;

namespace LifeOS.App;

/// <summary>
/// The strict alarms, set like a real alarm clock so battery saving does not delay them.
/// The list is also saved, so it can be set again after the phone restarts or the app is updated.
/// </summary>
public static class StrictAlarmClock
{
    private const string Prefs = "lifecraft_strict_alarms";
    private const string ListKey = "items";
    private const string ChannelId = "lifecraft_strict_alarm";
    private const int FirstCode = 30000;
    private const int TestCode = 29999;
    /// <summary>The sound stops by itself after this long, so a forgotten phone does not ring all day.</summary>
    private const long RingMilliseconds = 5 * 60 * 1000;

    public const string CodeExtra = "lifecraft.alarm.code";
    public const string KeyExtra = "lifecraft.alarm.key";
    public const string TitleExtra = "lifecraft.alarm.title";
    public const string DetailExtra = "lifecraft.alarm.detail";
    public const string AtExtra = "lifecraft.alarm.at";

    private sealed record Saved(int Code, long At, string Key, string Title, string Detail);

    public static void Replace(Context context, IReadOnlyList<StrictAlarm> alarms)
    {
        var manager = (AlarmManager?)context.GetSystemService(Context.AlarmService);
        if (manager == null) return;

        foreach (var old in Load(context))
            manager.Cancel(Receiver(context, old));

        var list = alarms.Select((a, i) => new Saved(FirstCode + i, Milliseconds(a.At), a.Key, a.Title, a.Detail)).ToList();
        context.GetSharedPreferences(Prefs, FileCreationMode.Private)!.Edit()!.PutString(ListKey, JsonSerializer.Serialize(list))!.Apply();
        foreach (var item in list) Set(context, manager, item);
    }

    public static void Test(Context context, int seconds)
    {
        var manager = (AlarmManager?)context.GetSystemService(Context.AlarmService);
        if (manager == null) return;
        Set(context, manager, new Saved(TestCode, Milliseconds(DateTime.Now.AddSeconds(seconds)), StrictAlarm.TestKey, "Test alarm", "This is how a strict alarm looks and sounds."));
    }

    public static void Restore(Context context)
    {
        var manager = (AlarmManager?)context.GetSystemService(Context.AlarmService);
        if (manager == null) return;
        long now = DateTimeOffset.Now.ToUnixTimeMilliseconds();
        foreach (var item in Load(context).Where(i => i.At > now)) Set(context, manager, item);
    }

    private static long Milliseconds(DateTime time) => new DateTimeOffset(time).ToUnixTimeMilliseconds();

    private static List<Saved> Load(Context context)
    {
        try
        {
            var json = context.GetSharedPreferences(Prefs, FileCreationMode.Private)!.GetString(ListKey, null);
            return json == null ? new() : JsonSerializer.Deserialize<List<Saved>>(json) ?? new();
        }
        catch { return new(); }
    }

    private static Intent Fill(Intent intent, Saved item)
    {
        intent.PutExtra(CodeExtra, item.Code);
        intent.PutExtra(KeyExtra, item.Key);
        intent.PutExtra(TitleExtra, item.Title);
        intent.PutExtra(DetailExtra, item.Detail);
        intent.PutExtra(AtExtra, item.At);
        return intent;
    }

    private static PendingIntent Receiver(Context context, Saved item) =>
        PendingIntent.GetBroadcast(context, item.Code, Fill(new Intent(context, typeof(StrictAlarmReceiver)), item),
            PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;

    private static void Set(Context context, AlarmManager manager, Saved item)
    {
        try
        {
            if (OperatingSystem.IsAndroidVersionAtLeast(31) && !manager.CanScheduleExactAlarms())
            {
                manager.SetAndAllowWhileIdle(AlarmType.RtcWakeup, item.At, Receiver(context, item));
                return;
            }
            // Tapping the alarm icon of the phone opens the app.
            var show = PendingIntent.GetActivity(context, TestCode, new Intent(context, typeof(MainActivity)), PendingIntentFlags.Immutable);
            manager.SetAlarmClock(new AlarmManager.AlarmClockInfo(item.At, show), Receiver(context, item));
        }
        catch (Exception ex) { Android.Util.Log.Warn("LifeCraft", "Alarm was not set: " + ex.Message); }
    }

    /// <summary>Rings: loud and repeating, with the alarm screen on top.</summary>
    public static void Ring(Context context, Intent alarm)
    {
        var nm = (NotificationManager?)context.GetSystemService(Context.NotificationService);
        if (nm == null) return;
        int code = alarm.GetIntExtra(CodeExtra, TestCode);

        var screen = new Intent(context, typeof(AlarmActivity));
        screen.PutExtras(alarm);
        screen.SetFlags(ActivityFlags.NewTask);
        var open = PendingIntent.GetActivity(context, code, screen, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;

        Notification.Builder builder;
        if (OperatingSystem.IsAndroidVersionAtLeast(26))
        {
            var channel = new NotificationChannel(ChannelId, "Strict alarms", NotificationImportance.High)
            {
                Description = "The full-screen alarms of your daily system",
                LockscreenVisibility = NotificationVisibility.Public,
            };
            channel.SetSound(RingtoneManager.GetDefaultUri(RingtoneType.Alarm),
                new AudioAttributes.Builder().SetUsage(AudioUsageKind.Alarm)!.SetContentType(AudioContentType.Sonification)!.Build());
            channel.EnableVibration(true);
            channel.SetVibrationPattern(new long[] { 0, 700, 500, 700, 500 });
            nm.CreateNotificationChannel(channel);
            builder = new Notification.Builder(context, ChannelId);
            builder.SetTimeoutAfter(RingMilliseconds);
        }
        else
        {
#pragma warning disable CA1422 // the old way, for Android 7
            builder = new Notification.Builder(context);
            builder.SetSound(RingtoneManager.GetDefaultUri(RingtoneType.Alarm));
            builder.SetPriority((int)NotificationPriority.Max);
#pragma warning restore CA1422
        }

        builder.SetSmallIcon(context.ApplicationInfo!.Icon)!
            .SetContentTitle(alarm.GetStringExtra(TitleExtra))!
            .SetContentText(alarm.GetStringExtra(DetailExtra))!
            .SetCategory(Notification.CategoryAlarm)!
            .SetVisibility(NotificationVisibility.Public)!
            .SetOngoing(true)!
            .SetAutoCancel(false)!
            .SetContentIntent(open)!
            .SetFullScreenIntent(open, true);

        var notification = builder.Build()!;
        // Repeats the sound until the user answers.
        notification.Flags |= NotificationFlags.Insistent;
        nm.Notify(code, notification);

        // With "appear on top" allowed, the alarm screen also opens while the phone is being used.
        if (AndroidSettings.CanDrawOverlays(context))
        {
            try { context.StartActivity(screen); }
            catch (Exception ex) { Android.Util.Log.Warn("LifeCraft", "Alarm screen not opened: " + ex.Message); }
        }
    }

    public static void Stop(Context context, int code) =>
        ((NotificationManager?)context.GetSystemService(Context.NotificationService))?.Cancel(code);

    /// <summary>Today's block with this key, or null.</summary>
    public static async Task<SystemBlock?> BlockAsync(AppDbContext db, DateTime day, string key) =>
        (await DaySystem.BuildAsync(db, day, DateTime.Now)).Blocks.FirstOrDefault(b => b.Key == key);
}

[BroadcastReceiver(Name = "com.lifecraft.app.StrictAlarmReceiver", Exported = false)]
public class StrictAlarmReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context == null || intent == null) return;
        var key = intent.GetStringExtra(StrictAlarmClock.KeyExtra);
        var services = IPlatformApplication.Current?.Services;
        if (key == null) return;
        if (key == StrictAlarm.TestKey || services == null)
        {
            StrictAlarmClock.Ring(context, intent);
            return;
        }

        var pending = GoAsync();
        _ = Task.Run(async () =>
        {
            bool ring = true; // when in doubt, ring
            try
            {
                using var scope = services.CreateScope();
                var at = DateTimeOffset.FromUnixTimeMilliseconds(intent.GetLongExtra(StrictAlarmClock.AtExtra, 0)).LocalDateTime;
                var block = await StrictAlarmClock.BlockAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), at.Date, key);
                // Already done, skipped, started, deleted or moved to later: stay quiet.
                ring = block != null && block.State is BlockState.Waiting or BlockState.Missed
                    && at.Date.AddMinutes(block.AlarmAt) <= DateTime.Now.AddMinutes(1);
            }
            catch (Exception ex) { Android.Util.Log.Warn("LifeCraft", "Alarm check failed: " + ex); }
            finally
            {
                if (ring) StrictAlarmClock.Ring(context, intent);
                pending?.Finish();
            }
        });
    }
}

public sealed class AndroidStrictAlarms : IStrictAlarms
{
    private static Context Context => Android.App.Application.Context;

    public bool Supported => true;
    public bool HasPermissions => true;

    public AlarmAccess Access
    {
        get
        {
            var nm = (NotificationManager?)Context.GetSystemService(Context.NotificationService);
            var power = (PowerManager?)Context.GetSystemService(Context.PowerService);
            bool notifications = nm != null && (!OperatingSystem.IsAndroidVersionAtLeast(24) || nm.AreNotificationsEnabled());
            bool fullScreen = !OperatingSystem.IsAndroidVersionAtLeast(34) || nm?.CanUseFullScreenIntent() == true;
            bool battery = power?.IsIgnoringBatteryOptimizations(Context.PackageName) == true;
            return new AlarmAccess(notifications, fullScreen, AndroidSettings.CanDrawOverlays(Context), battery);
        }
    }

    public void Open(AlarmPermission permission)
    {
        var package = Android.Net.Uri.Parse("package:" + Context.PackageName);
        Intent intent;
        switch (permission)
        {
            case AlarmPermission.Notifications when OperatingSystem.IsAndroidVersionAtLeast(26):
                intent = new Intent(AndroidSettings.ActionAppNotificationSettings);
                intent.PutExtra(AndroidSettings.ExtraAppPackage, Context.PackageName);
                break;
            case AlarmPermission.FullScreen when OperatingSystem.IsAndroidVersionAtLeast(34):
                intent = new Intent(AndroidSettings.ActionManageAppUseFullScreenIntent, package);
                break;
            case AlarmPermission.OnTop:
                intent = new Intent(AndroidSettings.ActionManageOverlayPermission, package);
                break;
            case AlarmPermission.Battery:
                intent = new Intent(AndroidSettings.ActionIgnoreBatteryOptimizationSettings);
                break;
            default:
                intent = new Intent(AndroidSettings.ActionApplicationDetailsSettings, package);
                break;
        }
        intent.SetFlags(ActivityFlags.NewTask);
        try { Context.StartActivity(intent); }
        catch
        {
            // Some phones lack that page: show the app's own page instead.
            var details = new Intent(AndroidSettings.ActionApplicationDetailsSettings, package);
            details.SetFlags(ActivityFlags.NewTask);
            try { Context.StartActivity(details); } catch { }
        }
    }

    public void ReplaceAll(IReadOnlyList<StrictAlarm> alarms) => StrictAlarmClock.Replace(Context, alarms);

    public void Test(int seconds) => StrictAlarmClock.Test(Context, seconds);
}

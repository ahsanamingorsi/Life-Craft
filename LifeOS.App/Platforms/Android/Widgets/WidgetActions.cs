using Android.App;
using Android.Appwidget;
using Android.Content;
using Android.OS;
using LifeOS.App.Services;
using LifeOS.MVC.Data;

namespace LifeOS.App.Widgets;

/// <summary>The intents behind everything that can be tapped on a widget.</summary>
public static class WidgetIntents
{
    public const string What = "lifecraft.what";
    public const string Name = "lifecraft.name";
    public const string ItemId = "lifecraft.id";
    public const string Day = "lifecraft.day";
    public const string Toggle = "toggle";
    public const string Prayer = "prayer";

    /// <summary>An intent that asks the app to open something.</summary>
    public static Intent ForApp(Context context, LaunchRequests.Request request)
    {
        var intent = new Intent(context, typeof(MainActivity));
        intent.SetFlags(ActivityFlags.NewTask | ActivityFlags.SingleTop | ActivityFlags.ClearTop);
        intent.PutExtra(What, request.What);
        intent.PutExtra(Name, request.Name);
        intent.PutExtra(ItemId, request.Id);
        return intent;
    }

    public static PendingIntent Open(Context context, int widgetId, LaunchRequests.Request request)
    {
        var intent = ForApp(context, request);
        // Different data addresses keep the pending intents apart.
        intent.SetData(Android.Net.Uri.Parse($"lifecraft://open/{widgetId}/{request.What}/{request.Name}/{request.Id}"));
        return PendingIntent.GetActivity(context, 0, intent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;
    }

    public static PendingIntent Settings(Context context, int widgetId)
    {
        var intent = new Intent(context, typeof(WidgetConfigActivity));
        intent.SetFlags(ActivityFlags.NewTask | ActivityFlags.ClearTask);
        intent.PutExtra(AppWidgetManager.ExtraAppwidgetId, widgetId);
        intent.SetData(Android.Net.Uri.Parse($"lifecraft://widget-settings/{widgetId}"));
        return PendingIntent.GetActivity(context, 0, intent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;
    }

    public static PendingIntent PrayerTap(Context context, int widgetId, int index)
    {
        var intent = new Intent(context, typeof(WidgetActionReceiver));
        intent.PutExtra(What, Prayer);
        intent.PutExtra(ItemId, index);
        intent.PutExtra(Day, DateTime.Today.Ticks);
        intent.SetData(Android.Net.Uri.Parse($"lifecraft://prayer/{widgetId}/{index}"));
        return PendingIntent.GetBroadcast(context, 0, intent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;
    }

    /// <summary>
    /// One intent per list; each row adds what was tapped (Android allows only one per list).
    /// It must be changeable so the rows can add their details, and it names its target, so nothing else can receive it.
    /// </summary>
    public static PendingIntent ListTemplate(Context context, int widgetId)
    {
        var intent = new Intent(context, typeof(WidgetActionActivity));
        intent.SetData(Android.Net.Uri.Parse($"lifecraft://list/{widgetId}"));
        var flags = PendingIntentFlags.UpdateCurrent;
        if (OperatingSystem.IsAndroidVersionAtLeast(31)) flags |= PendingIntentFlags.Mutable;
        return PendingIntent.GetActivity(context, 0, intent, flags)!;
    }
}

/// <summary>
/// Receives the taps on list rows. It has no screen: it passes a tick on to the background receiver,
/// or opens the app, and closes at once.
/// </summary>
[Activity(Name = "com.lifecraft.app.WidgetActionActivity", Theme = "@android:style/Theme.Translucent.NoTitleBar",
    Exported = false, ExcludeFromRecents = true, NoHistory = true, TaskAffinity = "")]
public class WidgetActionActivity : Activity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        var what = Intent?.GetStringExtra(WidgetIntents.What);
        if (what == WidgetIntents.Toggle)
        {
            var work = new Intent(this, typeof(WidgetActionReceiver));
            work.PutExtras(Intent!);
            SendBroadcast(work);
        }
        else if (what != null)
        {
            var request = new LaunchRequests.Request(what, Intent!.GetStringExtra(WidgetIntents.Name) ?? "", Intent.GetIntExtra(WidgetIntents.ItemId, 0));
            StartActivity(WidgetIntents.ForApp(this, request));
        }
        Finish();
    }
}

/// <summary>Saves a tick from a widget without opening the app.</summary>
[BroadcastReceiver(Name = "com.lifecraft.app.WidgetActionReceiver", Exported = false)]
public class WidgetActionReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        var services = IPlatformApplication.Current?.Services;
        var what = intent?.GetStringExtra(WidgetIntents.What);
        if (context == null || services == null || what == null) return;

        int id = intent!.GetIntExtra(WidgetIntents.ItemId, -1);
        var kind = intent.GetStringExtra(WidgetIntents.Name) ?? "";
        // The day the widget showed, so a tap just after midnight does not tick the new day by mistake.
        var day = new DateTime(intent.GetLongExtra(WidgetIntents.Day, DateTime.Today.Ticks));

        var pending = GoAsync();
        _ = Task.Run(async () =>
        {
            try
            {
                using (var scope = services.CreateScope())
                {
                    if (what == WidgetIntents.Prayer)
                        await WidgetData.TogglePrayerAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), id, day);
                    else
                        await WidgetData.ToggleAsync(scope.ServiceProvider, kind, id, day);
                }
                // Reminders, sync and open pages hear about the change, like after a tick inside the app.
                services.GetRequiredService<AppUi>().NotifyDataChanged();
            }
            catch (Exception ex) { Android.Util.Log.Warn("LifeCraft", "Widget tick failed: " + ex); }
            finally
            {
                await WidgetUpdater.RefreshAsync(context);
                pending?.Finish();
            }
        });
    }
}

/// <summary>Redraws the widgets at the planned time and when the clock or time zone is changed.</summary>
[BroadcastReceiver(Name = "com.lifecraft.app.WidgetRefreshReceiver", Exported = false)]
[IntentFilter(new[] { Intent.ActionTimeChanged, Intent.ActionTimezoneChanged })]
public class WidgetRefreshReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context == null) return;
        var pending = GoAsync();
        _ = WidgetUpdater.RefreshAsync(context).ContinueWith(_ => pending?.Finish());
    }
}

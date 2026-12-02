using Android.App;
using Android.Appwidget;
using Android.Content;
using Android.OS;
using LifeOS.App.Services;

namespace LifeOS.App.Widgets;

// One receiver per widget. The class names are stored by the phone's home screen: never rename them.

public abstract class LifeWidgetProvider : AppWidgetProvider
{
    public const string UpdateAction = "android.appwidget.action.APPWIDGET_UPDATE";

    public override void OnUpdate(Context? context, AppWidgetManager? appWidgetManager, int[]? appWidgetIds) => Refresh(context);

    public override void OnAppWidgetOptionsChanged(Context? context, AppWidgetManager? appWidgetManager, int appWidgetId, Bundle? newOptions) => Refresh(context);

    public override void OnDeleted(Context? context, int[]? appWidgetIds)
    {
        if (context == null || appWidgetIds == null) return;
        foreach (var id in appWidgetIds) WidgetSettings.Remove(context, id);
    }

    private void Refresh(Context? context)
    {
        if (context == null) return;
        // GoAsync keeps the app alive until the data has been read.
        var pending = GoAsync();
        _ = WidgetUpdater.RefreshAsync(context).ContinueWith(_ => pending?.Finish());
    }
}

[BroadcastReceiver(Name = "com.lifecraft.app.NextUpWidget", Label = "@string/widget_next_name", Exported = false)]
[IntentFilter(new[] { UpdateAction })]
[MetaData("android.appwidget.provider", Resource = "@xml/widget_next_info")]
public class NextUpWidget : LifeWidgetProvider { }

[BroadcastReceiver(Name = "com.lifecraft.app.TodayWidget", Label = "@string/widget_today_name", Exported = false)]
[IntentFilter(new[] { UpdateAction })]
[MetaData("android.appwidget.provider", Resource = "@xml/widget_today_info")]
public class TodayWidget : LifeWidgetProvider { }

[BroadcastReceiver(Name = "com.lifecraft.app.TasksWidget", Label = "@string/widget_tasks_name", Exported = false)]
[IntentFilter(new[] { UpdateAction })]
[MetaData("android.appwidget.provider", Resource = "@xml/widget_tasks_info")]
public class TasksWidget : LifeWidgetProvider { }

[BroadcastReceiver(Name = "com.lifecraft.app.TravelTasksWidget", Label = "@string/widget_travel_name", Exported = false)]
[IntentFilter(new[] { UpdateAction })]
[MetaData("android.appwidget.provider", Resource = "@xml/widget_travel_info")]
public class TravelTasksWidget : LifeWidgetProvider { }

[BroadcastReceiver(Name = "com.lifecraft.app.HabitsWidget", Label = "@string/widget_habits_name", Exported = false)]
[IntentFilter(new[] { UpdateAction })]
[MetaData("android.appwidget.provider", Resource = "@xml/widget_habits_info")]
public class HabitsWidget : LifeWidgetProvider { }

[BroadcastReceiver(Name = "com.lifecraft.app.PrayersWidget", Label = "@string/widget_prayers_name", Exported = false)]
[IntentFilter(new[] { UpdateAction })]
[MetaData("android.appwidget.provider", Resource = "@xml/widget_prayers_info")]
public class PrayersWidget : LifeWidgetProvider { }

[BroadcastReceiver(Name = "com.lifecraft.app.QuickAddWidget", Label = "@string/widget_quick_name", Exported = false)]
[IntentFilter(new[] { UpdateAction })]
[MetaData("android.appwidget.provider", Resource = "@xml/widget_quick_info")]
public class QuickAddWidget : LifeWidgetProvider { }

public static class WidgetKinds
{
    public static readonly (WidgetKind Kind, Type Provider)[] All =
    {
        (WidgetKind.NextUp, typeof(NextUpWidget)), (WidgetKind.Today, typeof(TodayWidget)), (WidgetKind.Tasks, typeof(TasksWidget)),
        (WidgetKind.Travel, typeof(TravelTasksWidget)), (WidgetKind.Habits, typeof(HabitsWidget)),
        (WidgetKind.Prayers, typeof(PrayersWidget)), (WidgetKind.QuickAdd, typeof(QuickAddWidget)),
    };

    public static ComponentName Component(Context context, WidgetKind kind) =>
        new(context, Java.Lang.Class.FromType(All.First(a => a.Kind == kind).Provider));

    /// <summary>The kind of a widget that is on the home screen, or null.</summary>
    public static WidgetKind? Of(Context context, int widgetId)
    {
        var provider = AppWidgetManager.GetInstance(context)?.GetAppWidgetInfo(widgetId)?.Provider?.ClassName;
        if (provider == null) return null;
        foreach (var (kind, _) in All)
            if (Component(context, kind).ClassName == provider) return kind;
        return null;
    }
}

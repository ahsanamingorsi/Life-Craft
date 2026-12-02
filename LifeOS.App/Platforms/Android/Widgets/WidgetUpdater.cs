using Android.App;
using Android.Appwidget;
using Android.Content;
using Android.Views;
using Android.Widget;
using LifeOS.App.Services;
using LifeOS.MVC.Data;
using LifeOS.MVC.Models;

namespace LifeOS.App.Widgets;

/// <summary>Draws every widget that is on the home screen and plans the next time they must change.</summary>
public static class WidgetUpdater
{
    private static readonly SemaphoreSlim One = new(1, 1);
    private static int _waiting;
    /// <summary>One widget update may only carry a limited amount of data.</summary>
    private const int MaxRows = 100;

    /// <summary>Redraws the widgets in the background. Calls that arrive close together become one.</summary>
    public static void Request()
    {
        if (Interlocked.Exchange(ref _waiting, 1) == 1) return;
        _ = Task.Run(async () =>
        {
            await Task.Delay(300);
            Interlocked.Exchange(ref _waiting, 0);
            await RefreshAsync(Android.App.Application.Context);
        });
    }

    public static async Task RefreshAsync(Context context)
    {
        await One.WaitAsync();
        try
        {
            var manager = AppWidgetManager.GetInstance(context);
            var services = IPlatformApplication.Current?.Services;
            if (manager == null || services == null) return;

            var placed = WidgetKinds.All
                .Select(w => (w.Kind, Ids: manager.GetAppWidgetIds(WidgetKinds.Component(context, w.Kind)) ?? Array.Empty<int>()))
                .Where(w => w.Ids.Length > 0).ToList();
            if (placed.Count == 0) return;

            await Task.Run(async () =>
            {
                using var scope = services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var now = DateTime.Now;
                foreach (var (kind, ids) in placed)
                    foreach (var id in ids)
                        await DrawAsync(context, manager, scope.ServiceProvider, kind, id, now);
                Schedule(context, await WidgetData.NextChangeAsync(db, now));
            });
        }
        catch (Exception ex)
        {
            // A widget problem must never crash the app.
            Android.Util.Log.Warn("LifeCraft", "Widgets could not be updated: " + ex);
        }
        finally { One.Release(); }
    }

    private static async Task DrawAsync(Context context, AppWidgetManager manager, IServiceProvider sp, WidgetKind kind, int id, DateTime now)
    {
        var db = sp.GetRequiredService<AppDbContext>();
        var look = new WidgetLook(context, WidgetSettings.Load(context, id));
        switch (kind)
        {
            case WidgetKind.NextUp:
                manager.UpdateAppWidget(id, NextUpViews(context, id, look, await WidgetData.NextUpAsync(db, now)));
                break;
            case WidgetKind.Prayers:
                manager.UpdateAppWidget(id, PrayerViews(context, id, look, await WidgetData.PrayersAsync(db, now)));
                break;
            case WidgetKind.QuickAdd:
                manager.UpdateAppWidget(id, QuickViews(context, id, look));
                break;
            default:
                var list = await ListAsync(sp, kind, now, look.Settings.ShowDone);
                manager.UpdateAppWidget(id, ListViews(context, id, look, kind, list, now.Date));
                if (!OperatingSystem.IsAndroidVersionAtLeast(31))
                {
#pragma warning disable CA1422 // Android 7 to 11 read the rows from WidgetListService again
                    manager.NotifyAppWidgetViewDataChanged(id, Resource.Id.widget_list);
#pragma warning restore CA1422
                }
                break;
        }
    }

    public static Task<WidgetList> ListAsync(IServiceProvider sp, WidgetKind kind, DateTime now, bool showDone)
    {
        var db = sp.GetRequiredService<AppDbContext>();
        return kind switch
        {
            WidgetKind.Today => WidgetData.TodayAsync(db, now, showDone),
            WidgetKind.Tasks => WidgetData.TasksAsync(sp, now, showDone),
            WidgetKind.Travel => WidgetData.TravelAsync(db, now, showDone),
            _ => WidgetData.HabitsAsync(db, now, showDone),
        };
    }

    private static RemoteViews ListViews(Context context, int id, WidgetLook look, WidgetKind kind, WidgetList list, DateTime day)
    {
        var views = new RemoteViews(context.PackageName, Resource.Layout.widget_list);
        var (title, page, addForm) = kind switch
        {
            WidgetKind.Today => ("Today", "plan", (string?)null),
            WidgetKind.Tasks => ("Tasks", "tasks", "task"),
            WidgetKind.Travel => ("Travel tasks", "travel", "travel-task"),
            _ => ("Habits", "habits", null),
        };

        Frame(context, views, id, look, new LaunchRequests.Request("page", page));
        views.SetTextViewText(Resource.Id.widget_title, title);
        views.SetTextViewText(Resource.Id.widget_subtitle, list.Subtitle);
        views.SetTextViewText(Resource.Id.widget_empty, list.Empty);
        look.Text(views, Resource.Id.widget_title, Paint.Text);
        look.Text(views, Resource.Id.widget_subtitle, Paint.Text2);
        look.Text(views, Resource.Id.widget_empty, Paint.Text2);
        views.SetOnClickPendingIntent(Resource.Id.widget_header, WidgetIntents.Open(context, id, new LaunchRequests.Request("page", page)));

        views.SetViewVisibility(Resource.Id.widget_add, addForm == null ? ViewStates.Gone : ViewStates.Visible);
        if (addForm != null)
        {
            look.Tint(views, Resource.Id.widget_add_bg, Paint.Primary);
            look.Tint(views, Resource.Id.widget_add_icon, Paint.OnPrimary);
            views.SetOnClickPendingIntent(Resource.Id.widget_add, WidgetIntents.Open(context, id, new LaunchRequests.Request("form", addForm)));
        }

        if (OperatingSystem.IsAndroidVersionAtLeast(31))
        {
            // The rows travel with the rest of the widget, so the numbers above always match the list.
            var rows = new RemoteViews.RemoteCollectionItems.Builder();
            rows.SetViewTypeCount(1);
            int position = 0;
            foreach (var row in list.Rows.Take(MaxRows))
                rows.AddItem(position++, WidgetRows.Draw(context, look, row, day));
            views.SetRemoteAdapter(Resource.Id.widget_list, rows.Build());
        }
        else
        {
            var service = new Intent(context, typeof(WidgetListService));
            service.PutExtra(AppWidgetManager.ExtraAppwidgetId, id);
            service.PutExtra(WidgetListService.KindExtra, (int)kind);
            // The data address makes every widget get its own list.
            service.SetData(Android.Net.Uri.Parse($"lifecraft://widget-list/{(int)kind}/{id}"));
#pragma warning disable CA1422
            views.SetRemoteAdapter(Resource.Id.widget_list, service);
#pragma warning restore CA1422
        }
        views.SetEmptyView(Resource.Id.widget_list, Resource.Id.widget_empty);
        views.SetPendingIntentTemplate(Resource.Id.widget_list, WidgetIntents.ListTemplate(context, id));
        return views;
    }

    private static RemoteViews NextUpViews(Context context, int id, WidgetLook look, NextUp next)
    {
        var views = new RemoteViews(context.PackageName, Resource.Layout.widget_next);
        var home = new LaunchRequests.Request("page", "");
        Frame(context, views, id, look, home);
        views.SetOnClickPendingIntent(Resource.Id.widget_root, WidgetIntents.Open(context, id, home));
        Line(views, look, Resource.Id.next_label, next.Label.ToUpperInvariant(), Paint.Primary);
        Line(views, look, Resource.Id.next_title, next.Title, Paint.Text);
        Line(views, look, Resource.Id.next_time, next.Time, Paint.Text);
        Line(views, look, Resource.Id.next_detail, next.Detail, Paint.Text2);
        Line(views, look, Resource.Id.next_extra, next.Extra, Paint.Primary);
        return views;
    }

    private static readonly (int Cell, int Background, int Tick, int Name)[] PrayerCells =
    {
        (Resource.Id.prayer_0, Resource.Id.prayer_bg_0, Resource.Id.prayer_tick_0, Resource.Id.prayer_name_0),
        (Resource.Id.prayer_1, Resource.Id.prayer_bg_1, Resource.Id.prayer_tick_1, Resource.Id.prayer_name_1),
        (Resource.Id.prayer_2, Resource.Id.prayer_bg_2, Resource.Id.prayer_tick_2, Resource.Id.prayer_name_2),
        (Resource.Id.prayer_3, Resource.Id.prayer_bg_3, Resource.Id.prayer_tick_3, Resource.Id.prayer_name_3),
        (Resource.Id.prayer_4, Resource.Id.prayer_bg_4, Resource.Id.prayer_tick_4, Resource.Id.prayer_name_4),
    };

    private static RemoteViews PrayerViews(Context context, int id, WidgetLook look, PrayerState state)
    {
        var views = new RemoteViews(context.PackageName, Resource.Layout.widget_prayers);
        var page = new LaunchRequests.Request("page", state.On ? "spiritual" : "settings");
        Frame(context, views, id, look, page);
        Line(views, look, Resource.Id.widget_title, "Prayers", Paint.Text);
        Line(views, look, Resource.Id.widget_subtitle, state.On ? $"{state.Done.Count(d => d)} of 5" : "", Paint.Text2);
        views.SetOnClickPendingIntent(Resource.Id.widget_header, WidgetIntents.Open(context, id, page));
        views.SetViewVisibility(Resource.Id.prayer_row, state.On ? ViewStates.Visible : ViewStates.Gone);
        Line(views, look, Resource.Id.widget_empty, state.On ? "" : "Prayers are off. Switch them on in Settings.", Paint.Text2);
        if (!state.On) return views;

        for (int i = 0; i < 5; i++)
        {
            var (cell, background, tick, name) = PrayerCells[i];
            bool done = state.Done[i];
            look.Tint(views, background, done ? Paint.Primary : Paint.Surface2);
            look.Text(views, name, done ? Paint.OnPrimary : Paint.Text);
            look.Tint(views, tick, Paint.OnPrimary);
            views.SetViewVisibility(tick, done ? ViewStates.Visible : ViewStates.Gone);
            views.SetTextViewText(name, SpiritualEntry.PrayerNames[i]);
            views.SetContentDescription(cell, $"{SpiritualEntry.PrayerNames[i]}, {(done ? "done" : "not done")}");
            views.SetOnClickPendingIntent(cell, WidgetIntents.PrayerTap(context, id, i));
        }
        return views;
    }

    private static RemoteViews QuickViews(Context context, int id, WidgetLook look)
    {
        var views = new RemoteViews(context.PackageName, Resource.Layout.widget_quick);
        Frame(context, views, id, look, new LaunchRequests.Request("page", ""));
        var buttons = new[]
        {
            (Resource.Id.quick_task, Resource.Id.quick_bg_0, Resource.Id.quick_icon_0, Resource.Id.quick_text_0, new LaunchRequests.Request("form", "task")),
            (Resource.Id.quick_class, Resource.Id.quick_bg_1, Resource.Id.quick_icon_1, Resource.Id.quick_text_1, new LaunchRequests.Request("form", "class")),
            (Resource.Id.quick_travel, Resource.Id.quick_bg_2, Resource.Id.quick_icon_2, Resource.Id.quick_text_2, new LaunchRequests.Request("form", "travel")),
            (Resource.Id.quick_timer, Resource.Id.quick_bg_3, Resource.Id.quick_icon_3, Resource.Id.quick_text_3, new LaunchRequests.Request("timer")),
        };
        foreach (var (button, background, icon, text, request) in buttons)
        {
            look.Tint(views, background, Paint.Surface2);
            look.Tint(views, icon, Paint.Primary);
            look.Text(views, text, Paint.Text);
            views.SetOnClickPendingIntent(button, WidgetIntents.Open(context, id, request));
        }
        return views;
    }

    /// <summary>What every widget has: its background card and the settings button.</summary>
    private static void Frame(Context context, RemoteViews views, int id, WidgetLook look, LaunchRequests.Request open)
    {
        look.Background(views, Resource.Id.widget_background);
        look.Tint(views, Resource.Id.widget_settings, Paint.Text2);
        views.SetOnClickPendingIntent(Resource.Id.widget_settings, WidgetIntents.Settings(context, id));
    }

    /// <summary>A text line that disappears when it has nothing to say.</summary>
    private static void Line(RemoteViews views, WidgetLook look, int id, string text, Paint paint)
    {
        views.SetTextViewText(id, text);
        views.SetViewVisibility(id, text.Length == 0 ? ViewStates.Gone : ViewStates.Visible);
        look.Text(views, id, paint);
    }

    private static PendingIntent RefreshIntent(Context context) =>
        PendingIntent.GetBroadcast(context, 1, new Intent(context, typeof(WidgetRefreshReceiver)),
            PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;

    /// <summary>An alarm for the next change. It does not wake a sleeping phone.</summary>
    private static void Schedule(Context context, DateTime at)
    {
        var manager = (AlarmManager?)context.GetSystemService(Context.AlarmService);
        if (manager == null) return;
        long millis = new DateTimeOffset(at).ToUnixTimeMilliseconds() + 2000;
        try
        {
            if (OperatingSystem.IsAndroidVersionAtLeast(31) && !manager.CanScheduleExactAlarms())
                manager.SetAndAllowWhileIdle(AlarmType.Rtc, millis, RefreshIntent(context));
            else
                manager.SetExactAndAllowWhileIdle(AlarmType.Rtc, millis, RefreshIntent(context));
        }
        catch { /* the half-hourly update of the system still happens */ }
    }
}

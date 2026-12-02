using Android.App;
using Android.Appwidget;
using Android.Content;
using Android.Widget;
using LifeOS.App.Services;

namespace LifeOS.App.Widgets;

/// <summary>
/// Gives the home screen the rows of the list widgets on Android 7 to 11.
/// Android 12 and newer receive the rows together with the rest of the widget (see WidgetUpdater).
/// </summary>
[Service(Name = "com.lifecraft.app.WidgetListService", Permission = "android.permission.BIND_REMOTEVIEWS", Exported = false)]
public class WidgetListService : RemoteViewsService
{
    public const string KindExtra = "lifecraft.widget";

    public override IRemoteViewsFactory OnGetViewFactory(Intent? intent) => new Factory(
        ApplicationContext!,
        (WidgetKind)(intent?.GetIntExtra(KindExtra, (int)WidgetKind.Today) ?? (int)WidgetKind.Today),
        intent?.GetIntExtra(AppWidgetManager.ExtraAppwidgetId, 0) ?? 0);

    private sealed class Factory : Java.Lang.Object, IRemoteViewsFactory
    {
        private readonly Context _context;
        private readonly WidgetKind _kind;
        private readonly int _widgetId;
        private List<WidgetRow> _rows = new();
        private WidgetLook? _look;
        private DateTime _day = DateTime.Today;

        public Factory(Context context, WidgetKind kind, int widgetId)
        {
            _context = context;
            _kind = kind;
            _widgetId = widgetId;
        }

        public void OnCreate() { }
        public void OnDestroy() => _rows = new();

        /// <summary>Runs on a background thread of the home screen's call, so it may read the database directly.</summary>
        public void OnDataSetChanged()
        {
            try
            {
                var services = IPlatformApplication.Current?.Services;
                if (services == null) return;
                _look = new WidgetLook(_context, WidgetSettings.Load(_context, _widgetId));
                var now = DateTime.Now;
                _rows = Task.Run(async () =>
                {
                    using var scope = services.CreateScope();
                    return (await WidgetUpdater.ListAsync(scope.ServiceProvider, _kind, now, _look.Settings.ShowDone)).Rows;
                }).GetAwaiter().GetResult();
                _day = now.Date;
            }
            catch (Exception ex) { Android.Util.Log.Warn("LifeCraft", "Widget list failed: " + ex); }
        }

        public int Count => _rows.Count;
        public int ViewTypeCount => 1;
        public bool HasStableIds => false;
        public RemoteViews? LoadingView => null;
        public long GetItemId(int position) => position;

        public RemoteViews GetViewAt(int position)
        {
            var rows = _rows;
            if (position < 0 || position >= rows.Count || _look == null)
                return new RemoteViews(_context.PackageName, Resource.Layout.widget_row);
            return WidgetRows.Draw(_context, _look, rows[position], _day);
        }
    }
}

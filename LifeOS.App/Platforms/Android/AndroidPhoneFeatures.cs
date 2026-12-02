using Android.App;
using Android.Appwidget;
using Android.Content;
using LifeOS.App.Services;
using LifeOS.App.Widgets;

namespace LifeOS.App;

/// <summary>Widgets, the floating timer and live notifications, as the shared pages see them.</summary>
public sealed class AndroidPhoneFeatures : IPhoneFeatures
{
    private static Context Context => Android.App.Application.Context;

    public AndroidPhoneFeatures(AppUi ui, FocusTimer timer)
    {
        // Widgets follow every change made while the app runs, including data received by sync.
        ui.DataChanged += WidgetUpdater.Request;
        // The floating window and its buttons follow the timer.
        timer.Changed += () => MainThread.BeginInvokeOnMainThread(() => PictureInPicture.Update(Platform.CurrentActivity));
        PictureInPicture.Changed += () => FloatingChanged?.Invoke();
    }

    public bool Available => true;

    public bool CanPinWidgets =>
        OperatingSystem.IsAndroidVersionAtLeast(26) && AppWidgetManager.GetInstance(Context)?.IsRequestPinAppWidgetSupported == true;

    public bool PinWidget(WidgetKind kind) =>
        OperatingSystem.IsAndroidVersionAtLeast(26) && CanPinWidgets
        && AppWidgetManager.GetInstance(Context)!.RequestPinAppWidget(WidgetKinds.Component(Context, kind), null, null);

    public void SaveAppColor(string color)
    {
        if (color == WidgetSettings.AppColor(Context)) return;
        WidgetSettings.SaveAppColor(Context, color);
        WidgetUpdater.Request();
    }

    public bool HasFloatingTimer => PictureInPicture.Supported;

    public bool FloatAutomatically
    {
        get => PictureInPicture.Automatic;
        set
        {
            PictureInPicture.Automatic = value;
            PictureInPicture.Update(Platform.CurrentActivity);
        }
    }

    public bool InFloatingWindow => PictureInPicture.Active;
    public event Action? FloatingChanged;
    public void FloatTimer() => PictureInPicture.Enter(Platform.CurrentActivity);

    public bool HasLiveNotifications => OperatingSystem.IsAndroidVersionAtLeast(36);

    public bool LiveNotificationsAllowed =>
        OperatingSystem.IsAndroidVersionAtLeast(36)
        && ((NotificationManager?)Context.GetSystemService(Context.NotificationService))?.CanPostPromotedNotifications() == true;

    public void OpenLiveNotificationSettings()
    {
        var intent = new Intent("android.settings.MANAGE_APP_PROMOTED_NOTIFICATIONS");
        intent.PutExtra("android.provider.extra.APP_PACKAGE", Context.PackageName);
        intent.SetFlags(ActivityFlags.NewTask);
        try { Context.StartActivity(intent); }
        catch (ActivityNotFoundException)
        {
            // A phone without that page: the app's own notification settings.
            var fallback = new Intent("android.settings.APP_NOTIFICATION_SETTINGS");
            fallback.PutExtra("android.provider.extra.APP_PACKAGE", Context.PackageName);
            fallback.SetFlags(ActivityFlags.NewTask);
            Context.StartActivity(fallback);
        }
    }
}

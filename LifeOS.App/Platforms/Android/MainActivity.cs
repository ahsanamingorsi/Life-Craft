using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Content.Res;
using Android.OS;
using LifeOS.App.Services;
using LifeOS.App.Widgets;

namespace LifeOS.App;

// SingleTop: a tap on a widget goes to the open app instead of starting a second copy of the screen.
[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, SupportsPictureInPicture = true,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        // Only a fresh start: a rebuilt screen, or the app reopened from the recent apps list, must not repeat the request.
        if (savedInstanceState == null && Intent?.Flags.HasFlag(ActivityFlags.LaunchedFromHistory) != true) Read(Intent);
        // Android 13+ asks the user before an app may show notifications.
        if (OperatingSystem.IsAndroidVersionAtLeast(33)
            && CheckSelfPermission("android.permission.POST_NOTIFICATIONS") != Permission.Granted)
            RequestPermissions(new[] { "android.permission.POST_NOTIFICATIONS" }, 1);
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        Read(intent);
    }

    protected override void OnResume()
    {
        base.OnResume();
        PictureInPicture.Update(this);
    }

    protected override void OnStop()
    {
        base.OnStop();
        // Whatever was changed in the app is on the widgets when the home screen appears.
        WidgetUpdater.Request();
    }

    protected override void OnUserLeaveHint()
    {
        base.OnUserLeaveHint();
        PictureInPicture.OnLeaving(this);
    }

#pragma warning disable CA1416 // Android calls this only on version 8 and newer
    public override void OnPictureInPictureModeChanged(bool isInPictureInPictureMode, Configuration? newConfig)
    {
        base.OnPictureInPictureModeChanged(isInPictureInPictureMode, newConfig);
        PictureInPicture.OnModeChanged(isInPictureInPictureMode);
    }
#pragma warning restore CA1416

    /// <summary>Passes on what a widget asked to open.</summary>
    private static void Read(Intent? intent)
    {
        var what = intent?.GetStringExtra(WidgetIntents.What);
        if (what == null) return;
        LaunchRequests.Add(new LaunchRequests.Request(what, intent!.GetStringExtra(WidgetIntents.Name) ?? "", intent.GetIntExtra(WidgetIntents.ItemId, 0)));
    }
}

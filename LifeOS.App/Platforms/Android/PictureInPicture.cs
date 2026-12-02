using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics.Drawables;
using Android.Util;
using LifeOS.App.Services;

namespace LifeOS.App;

/// <summary>
/// The small floating window of the running timer (picture-in-picture). The app itself shrinks into it and
/// shows only the timer; pause, stop and cancel are the window's own buttons.
/// </summary>
public static class PictureInPicture
{
    private const string Prefs = "lifecraft_timer";
    private const string AutoKey = "float.auto";
    private static string? _last;

    public static bool Supported =>
        OperatingSystem.IsAndroidVersionAtLeast(26)
        && Android.App.Application.Context.PackageManager!.HasSystemFeature(PackageManager.FeaturePictureInPicture);

    /// <summary>The window is open right now.</summary>
    public static bool Active { get; private set; }
    public static event Action? Changed;

    public static bool Automatic
    {
        get => Android.App.Application.Context.GetSharedPreferences(Prefs, FileCreationMode.Private)!.GetBoolean(AutoKey, true);
        set => Android.App.Application.Context.GetSharedPreferences(Prefs, FileCreationMode.Private)!.Edit()!.PutBoolean(AutoKey, value)!.Apply();
    }

    private static FocusTimer? Timer => IPlatformApplication.Current?.Services.GetService<FocusTimer>();

    /// <summary>Tells Android what the window should look like. Called whenever the timer starts, pauses or stops.</summary>
    public static void Update(Activity? activity)
    {
        if (activity == null || !Supported || !OperatingSystem.IsAndroidVersionAtLeast(26)) return;
        var timer = Timer;
        if (timer == null) return;

        // The time changes every second; the window only has to hear about a change of state.
        var state = $"{activity.GetHashCode()}|{timer.IsActive}|{timer.IsRunning}|{timer.JustFinished}|{Automatic}";
        if (state == _last) return;
        try
        {
            activity.SetPictureInPictureParams(Params(activity, timer));
            _last = state;
        }
        catch (Exception ex) { Log.Warn("LifeCraft", "Floating timer: " + ex.Message); }
    }

    /// <summary>Opens the window now.</summary>
    public static void Enter(Activity? activity)
    {
        if (activity == null || !Supported || !OperatingSystem.IsAndroidVersionAtLeast(26)) return;
        var timer = Timer;
        if (timer == null) return;
        try { activity.EnterPictureInPictureMode(Params(activity, timer)); }
        catch (Exception ex) { Log.Warn("LifeCraft", "Floating timer: " + ex.Message); }
    }

    /// <summary>The user is leaving the app. Android 12 and newer open the window by themselves.</summary>
    public static void OnLeaving(Activity activity)
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(31)) return;
        if (Automatic && Timer?.IsRunning == true) Enter(activity);
    }

    public static void OnModeChanged(bool inWindow)
    {
        Active = inWindow;
        Changed?.Invoke();
    }

    private static PictureInPictureParams Params(Activity activity, FocusTimer timer)
    {
#pragma warning disable CA1416 // only reached on Android 8 and newer
        var builder = new PictureInPictureParams.Builder();
        builder.SetAspectRatio(new Rational(16, 9));

        var actions = new List<RemoteAction>();
        void Add(int icon, string title, string action, int code)
        {
            var pending = PendingIntent.GetService(activity, code, new Intent(activity, typeof(TimerService)).SetAction(action),
                PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;
            actions.Add(new RemoteAction(Icon.CreateWithResource(activity, icon), title, title, pending));
        }
        if (timer.IsActive)
        {
            if (timer.IsRunning) Add(Resource.Drawable.ic_timer_pause, "Pause", TimerService.ActionPause, 11);
            else Add(Resource.Drawable.ic_timer_play, "Resume", TimerService.ActionResume, 12);
            Add(Resource.Drawable.ic_timer_save, "Stop and save", TimerService.ActionStop, 13);
            Add(Resource.Drawable.ic_timer_cancel, "Cancel", TimerService.ActionCancel, 14);
        }
        builder.SetActions(actions);

        if (OperatingSystem.IsAndroidVersionAtLeast(31))
        {
            builder.SetAutoEnterEnabled(Automatic && timer.IsRunning);
            builder.SetSeamlessResizeEnabled(false);
        }
        return builder.Build()!;
#pragma warning restore CA1416
    }
}

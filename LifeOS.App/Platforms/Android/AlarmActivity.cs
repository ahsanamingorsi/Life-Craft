using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.OS;
using Android.Text;
using Android.Views;
using Android.Widget;
using LifeOS.App.Services;
using LifeOS.App.Widgets;
using LifeOS.MVC.Data;
using LifeOS.MVC.Models;
using LifeOS.MVC.Services;
using Color = Android.Graphics.Color;
using Button = Android.Widget.Button;
using View = Android.Views.View;
using ScrollView = Android.Widget.ScrollView;

namespace LifeOS.App;

/// <summary>
/// The full-screen alarm: Start, Snooze (twice at most) or Skip with a written reason.
/// A plain Android screen, so it appears at once even when the app was closed.
/// </summary>
[Activity(Name = "com.lifecraft.app.AlarmActivity", Theme = "@android:style/Theme.Material.NoActionBar", Exported = false,
    ExcludeFromRecents = true, LaunchMode = LaunchMode.SingleInstance, TaskAffinity = "com.lifecraft.app.alarm",
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.KeyboardHidden | ConfigChanges.UiMode)]
public class AlarmActivity : Activity
{
    private static readonly Color Go = Color.ParseColor("#9DEE4F");
    private static readonly Color OnGo = Color.ParseColor("#0B1602");
    private static readonly Color Alarm = Color.ParseColor("#FF6A45");
    private static readonly Color Panel = Color.ParseColor("#1C232B");
    private static readonly Color Text = Color.ParseColor("#EEF4F1");
    private static readonly Color Muted = Color.ParseColor("#A7B6BD");

    private int _code;
    private string _key = "";
    private DateTime _day;
    private bool _busy;

    private LinearLayout _choices = null!;
    private LinearLayout _skipping = null!;
    private Button _snooze = null!;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        ShowOnLockScreen();
        // The back gesture must not close the alarm.
        if (OperatingSystem.IsAndroidVersionAtLeast(33))
            OnBackInvokedDispatcher.RegisterOnBackInvokedCallback(0, new Back(Remind));
        Show(Intent);
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        Intent = intent;
        Show(intent);
    }

#pragma warning disable CS0672, CA1422 // Android 12 and older still use this
    public override void OnBackPressed() => Remind();
#pragma warning restore CS0672, CA1422

    private void Remind() => Toast.MakeText(this, "Choose Start, Snooze or Skip", ToastLength.Short)!.Show();

    private void ShowOnLockScreen()
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(27))
        {
            SetShowWhenLocked(true);
            SetTurnScreenOn(true);
        }
#pragma warning disable CA1422 // the old way, for Android 8.0 and older
        else Window!.AddFlags(WindowManagerFlags.ShowWhenLocked | WindowManagerFlags.TurnScreenOn);
#pragma warning restore CA1422
        Window!.AddFlags(WindowManagerFlags.KeepScreenOn);
    }

    private void Show(Intent? intent)
    {
        _code = intent?.GetIntExtra(StrictAlarmClock.CodeExtra, 0) ?? 0;
        _key = intent?.GetStringExtra(StrictAlarmClock.KeyExtra) ?? "";
        long at = intent?.GetLongExtra(StrictAlarmClock.AtExtra, 0) ?? 0;
        var time = at > 0 ? DateTimeOffset.FromUnixTimeMilliseconds(at).LocalDateTime : DateTime.Now;
        _day = time.Date;
        _busy = false;

        var page = new LinearLayout(this) { Orientation = Android.Widget.Orientation.Vertical };
        page.SetGravity(GravityFlags.Center);
        page.SetPadding(Dp(26), Dp(40), Dp(26), Dp(40));

        page.AddView(Label($"{time:h:mm tt}  ·  STRICT ALARM", 13, Alarm, true));
        page.AddView(Label(intent?.GetStringExtra(StrictAlarmClock.TitleExtra) ?? "", 34, Text, true), Space(14));
        page.AddView(Label(intent?.GetStringExtra(StrictAlarmClock.DetailExtra) ?? "", 15, Muted, false), Space(10));

        _choices = new LinearLayout(this) { Orientation = Android.Widget.Orientation.Vertical };
        _choices.AddView(Action("Start now", Go, OnGo, () => Run(StartAsync)), Space(36));
        _snooze = Action($"Snooze {DaySystem.SnoozeMinutes} min", Panel, Text, () => Run(SnoozeAsync));
        _choices.AddView(_snooze, Space(12));
        _choices.AddView(Action("Skip…", Panel, Text, () => Skipping(true)), Space(12));
        _choices.AddView(Label("This screen stays until you choose.", 12, Muted, false), Space(16));
        page.AddView(_choices, Full());

        _skipping = new LinearLayout(this) { Orientation = Android.Widget.Orientation.Vertical, Visibility = ViewStates.Gone };
        _skipping.AddView(Label("Why are you skipping?", 20, Text, true), Space(30));
        var reason = new EditText(this) { Hint = "Write the real reason" };
        reason.SetTextColor(Text);
        reason.SetHintTextColor(Muted);
        reason.SetMinLines(3);
        reason.Gravity = GravityFlags.Top;
        reason.InputType = InputTypes.ClassText | InputTypes.TextFlagMultiLine | InputTypes.TextFlagCapSentences;
        reason.SetFilters(new IInputFilter[] { new InputFilterLengthFilter(500) });
        reason.Background = Round(Panel);
        reason.SetPadding(Dp(14), Dp(14), Dp(14), Dp(14));
        _skipping.AddView(reason, Space(14));
        _skipping.AddView(Label($"At least {DaySystem.MinReasonLength} letters.", 12, Muted, false), Space(8));
        var skip = Action("Skip it", Alarm, Color.ParseColor("#1D0600"), () => Run(() => SkipAsync(reason.Text ?? "")));
        skip.Enabled = false;
        skip.Alpha = .45f;
        reason.TextChanged += (_, _) =>
        {
            skip.Enabled = (reason.Text ?? "").Trim().Length >= DaySystem.MinReasonLength;
            skip.Alpha = skip.Enabled ? 1f : .45f;
        };
        _skipping.AddView(skip, Space(14));
        _skipping.AddView(Action("Go back, I will do it", Panel, Text, () => Skipping(false)), Space(12));
        page.AddView(_skipping, Full());

        var scroll = new ScrollView(this) { FillViewport = true };
        scroll.Background = new GradientDrawable(GradientDrawable.Orientation.TopBottom,
            new[] { Color.ParseColor("#4A1507").ToArgb(), Color.ParseColor("#0D0503").ToArgb() });
        scroll.AddView(page);
        // The keyboard must not cover the "Skip it" button.
        if (OperatingSystem.IsAndroidVersionAtLeast(30)) scroll.SetOnApplyWindowInsetsListener(new AboveKeyboard());
        SetContentView(scroll);

        _ = ShowSnoozesAsync();
    }

    private void Skipping(bool on)
    {
        _skipping.Visibility = on ? ViewStates.Visible : ViewStates.Gone;
        _choices.Visibility = on ? ViewStates.Gone : ViewStates.Visible;
    }

    private bool IsTest => _key == StrictAlarm.TestKey;

    private async Task ShowSnoozesAsync()
    {
        var services = IPlatformApplication.Current?.Services;
        if (IsTest || services == null) return;
        try
        {
            var button = _snooze;
            using var scope = services.CreateScope();
            var block = await StrictAlarmClock.BlockAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), _day, _key);
            if (block == null) return;
            int left = Math.Max(0, DaySystem.MaxSnoozes - block.Snoozes);
            RunOnUiThread(() =>
            {
                button.Text = left == 0 ? "No snoozes left" : $"Snooze {DaySystem.SnoozeMinutes} min ({left} left)";
                button.Enabled = left > 0;
                button.Alpha = left > 0 ? 1f : .45f;
            });
        }
        catch (Exception ex) { Android.Util.Log.Warn("LifeCraft", "Alarm screen: " + ex); }
    }

    /// <summary>Does what was chosen, stops the ringing, sets the next alarms and closes.</summary>
    private async void Run(Func<Task<string>> action)
    {
        if (_busy) return;
        _busy = true;
        try
        {
            var message = IsTest ? "The test alarm works." : await action();
            StrictAlarmClock.Stop(this, _code);
            Toast.MakeText(this, message, ToastLength.Long)!.Show();
            Finish();
        }
        catch (Exception ex)
        {
            Android.Util.Log.Warn("LifeCraft", "Alarm action failed: " + ex);
            // Never trap the user on this screen.
            StrictAlarmClock.Stop(this, _code);
            OpenApp();
            Finish();
        }
    }

    private async Task<string> StartAsync()
    {
        var message = await ChangeAsync(async (sp, block) =>
        {
            await SystemActions.StartNowAsync(sp, _day, block);
            return "Started: " + block.Title;
        });
        OpenApp();
        return message;
    }

    private Task<string> SnoozeAsync() => ChangeAsync(async (sp, block) =>
    {
        var at = await DaySystem.SnoozeAsync(sp.GetRequiredService<AppDbContext>(), _day, block, DateTime.Now);
        return at == null ? "No snoozes left" : "It rings again at " + TimeText.Of(at.Value);
    });

    private Task<string> SkipAsync(string reason) => ChangeAsync(async (sp, block) =>
    {
        await DaySystem.SkipAsync(sp.GetRequiredService<AppDbContext>(), _day, block, reason);
        return "Skipped. Saved with your reason.";
    });

    private async Task<string> ChangeAsync(Func<IServiceProvider, SystemBlock, Task<string>> change)
    {
        var services = IPlatformApplication.Current!.Services;
        string message;
        using (var scope = services.CreateScope())
        {
            var block = await StrictAlarmClock.BlockAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), _day, _key);
            if (block == null) return "This is no longer in your day.";
            message = await change(scope.ServiceProvider, block);
        }
        // Open pages, widgets and the next alarms follow.
        services.GetRequiredService<AppUi>().NotifyDataChanged();
        await services.GetRequiredService<ReminderScheduler>().RefreshAsync();
        WidgetUpdater.Request();
        return message;
    }

    private void OpenApp()
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(26))
            ((KeyguardManager?)GetSystemService(KeyguardService))?.RequestDismissKeyguard(this, null);
        StartActivity(WidgetIntents.ForApp(this, new LaunchRequests.Request("page", "")));
    }

    // ── small view helpers ──────────────────────────────────────────

    private int Dp(int value) => (int)(value * Resources!.DisplayMetrics!.Density);

    private static LinearLayout.LayoutParams Full() => new(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent);

    private LinearLayout.LayoutParams Space(int top)
    {
        var p = Full();
        p.TopMargin = Dp(top);
        return p;
    }

    private TextView Label(string text, int size, Color color, bool bold)
    {
        var view = new TextView(this) { Text = text, Gravity = GravityFlags.Center };
        view.SetTextSize(Android.Util.ComplexUnitType.Sp, size);
        view.SetTextColor(color);
        if (bold) view.SetTypeface(Typeface.DefaultBold, TypefaceStyle.Bold);
        return view;
    }

    private GradientDrawable Round(Color color)
    {
        var shape = new GradientDrawable();
        shape.SetColor(color);
        shape.SetCornerRadius(Dp(16));
        return shape;
    }

    private Button Action(string text, Color background, Color color, Action tapped)
    {
        var button = new Button(this) { Text = text };
        button.SetAllCaps(false);
        button.SetTextSize(Android.Util.ComplexUnitType.Sp, 17);
        button.SetTypeface(Typeface.DefaultBold, TypefaceStyle.Bold);
        button.SetTextColor(color);
        button.Background = Round(background);
        button.SetMinHeight(Dp(58));
        button.StateListAnimator = null;
        button.Click += (_, _) => tapped();
        return button;
    }

    /// <summary>Makes room for the keyboard, so everything can be scrolled into view.</summary>
    private sealed class AboveKeyboard : Java.Lang.Object, View.IOnApplyWindowInsetsListener
    {
        public WindowInsets OnApplyWindowInsets(View v, WindowInsets insets)
        {
            if (OperatingSystem.IsAndroidVersionAtLeast(30))
                v.SetPadding(0, 0, 0, insets.GetInsets(WindowInsets.Type.Ime()).Bottom);
            return insets;
        }
    }

    private sealed class Back : Java.Lang.Object, Android.Window.IOnBackInvokedCallback
    {
        private readonly Action _action;
        public Back(Action action) => _action = action;
        public void OnBackInvoked() => _action();
    }
}

using Android.App;
using Android.Appwidget;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using Android.Widget;
using LifeOS.App.Services;
// The app also knows controls with these names (from MAUI); here the Android ones are meant.
using CheckBox = Android.Widget.CheckBox;
using ScrollView = Android.Widget.ScrollView;

namespace LifeOS.App.Widgets;

/// <summary>The settings screen of one widget: theme, colour, transparency and finished items.</summary>
[Activity(Name = "com.lifecraft.app.WidgetConfigActivity", Label = "@string/widget_settings_title", Theme = "@style/LifeCraft.WidgetSettings",
    Exported = true, ExcludeFromRecents = true, TaskAffinity = "",
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize)]
[IntentFilter(new[] { "android.appwidget.action.APPWIDGET_CONFIGURE" })]
public class WidgetConfigActivity : Activity
{
    private static readonly (string Label, string Value)[] Themes = { ("Same as phone", "phone"), ("Light", "light"), ("Dark", "dark") };

    private static readonly (string Label, string Value)[] Colors =
    {
        ("App colour", "app"), ("Green", ""), ("Blue", "#2563eb"), ("Purple", "#7c3aed"), ("Pink", "#db2777"),
        ("Red", "#dc2626"), ("Orange", "#ea580c"), ("Teal", "#0d9488"),
    };

    private int _widgetId;
    private Spinner _theme = null!, _color = null!;
    private SeekBar _transparency = null!;
    private CheckBox? _done;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        _widgetId = Intent?.GetIntExtra(AppWidgetManager.ExtraAppwidgetId, AppWidgetManager.InvalidAppwidgetId) ?? AppWidgetManager.InvalidAppwidgetId;
        // Leaving without saving must not add a half set up widget.
        SetResult(Result.Canceled, ResultIntent());
        var kind = _widgetId == AppWidgetManager.InvalidAppwidgetId ? null : WidgetKinds.Of(this, _widgetId);
        if (kind == null) { Finish(); return; }

        var settings = WidgetSettings.Load(this, _widgetId);
        var page = new LinearLayout(this) { Orientation = Android.Widget.Orientation.Vertical };
        page.SetPadding(Dp(20), Dp(16), Dp(20), Dp(24));

        _theme = Choice(page, "Theme", Themes, settings.Theme);
        _color = Choice(page, "Colour", Colors, settings.Color);

        var amount = Label(page, "");
        _transparency = new SeekBar(this) { Max = WidgetSettings.MaxTransparency, Progress = settings.Transparency, ContentDescription = "Background transparency" };
        _transparency.SetMinimumHeight(Dp(48));
        void ShowAmount() => amount.Text = $"Background transparency: {_transparency.Progress}%";
        _transparency.ProgressChanged += (_, _) => ShowAmount();
        ShowAmount();
        page.AddView(_transparency);

        if (kind is WidgetKind.Today or WidgetKind.Tasks or WidgetKind.Travel or WidgetKind.Habits)
        {
            _done = new CheckBox(this) { Text = "Show finished items", Checked = settings.ShowDone };
            _done.SetMinimumHeight(Dp(48));
            page.AddView(_done);
        }

        var save = new Android.Widget.Button(this) { Text = "Save" };
        save.SetMinimumHeight(Dp(48));
        save.Click += (_, _) => Save();
        var space = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent, ViewGroup.LayoutParams.WrapContent) { TopMargin = Dp(20) };
        page.AddView(save, space);

        var scroll = new ScrollView(this);
        scroll.SetFitsSystemWindows(true);
        scroll.AddView(page);
        SetContentView(scroll);
    }

    private int Dp(int value) => (int)(value * Resources!.DisplayMetrics!.Density + 0.5f);

    private TextView Label(LinearLayout page, string text)
    {
        var label = new TextView(this) { Text = text, TextSize = 15 };
        label.SetPadding(0, Dp(16), 0, Dp(4));
        page.AddView(label);
        return label;
    }

    private Spinner Choice(LinearLayout page, string title, (string Label, string Value)[] options, string chosen)
    {
        Label(page, title);
        var spinner = new Spinner(this) { ContentDescription = title };
        var adapter = new ArrayAdapter<string>(this, Android.Resource.Layout.SimpleSpinnerItem, options.Select(o => o.Label).ToList());
        adapter.SetDropDownViewResource(Android.Resource.Layout.SimpleSpinnerDropDownItem);
        spinner.Adapter = adapter;
        spinner.SetSelection(Math.Max(0, Array.FindIndex(options, o => o.Value == chosen)));
        spinner.SetMinimumHeight(Dp(48));
        page.AddView(spinner);
        return spinner;
    }

    private Intent ResultIntent() => new Intent().PutExtra(AppWidgetManager.ExtraAppwidgetId, _widgetId);

    private void Save()
    {
        new WidgetSettings(
            Themes[Math.Max(0, _theme.SelectedItemPosition)].Value,
            Colors[Math.Max(0, _color.SelectedItemPosition)].Value,
            _transparency.Progress,
            _done?.Checked ?? true).Save(this, _widgetId);
        WidgetUpdater.Request();
        SetResult(Result.Ok, ResultIntent());
        Finish();
    }
}

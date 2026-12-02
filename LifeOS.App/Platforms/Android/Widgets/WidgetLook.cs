using Android.Content;
using Android.Content.Res;
using Android.Widget;
using LifeOS.App.Services;

namespace LifeOS.App.Widgets;

/// <summary>The settings of one widget on the home screen.</summary>
public sealed record WidgetSettings(string Theme, string Color, int Transparency, bool ShowDone)
{
    /// <summary>Theme: "phone", "light" or "dark". Color: "app" for the app colour, "" for green, or "#rrggbb".</summary>
    public static readonly WidgetSettings Default = new("phone", "app", 0, true);
    public const int MaxTransparency = 80;

    private const string File = "lifecraft_widgets";
    private const string AppColorKey = "app.color";

    private static ISharedPreferences Store(Context context) => context.GetSharedPreferences(File, FileCreationMode.Private)!;

    public static WidgetSettings Load(Context context, int widgetId)
    {
        var p = Store(context);
        return new WidgetSettings(
            p.GetString($"{widgetId}.theme", Default.Theme)!,
            p.GetString($"{widgetId}.color", Default.Color)!,
            p.GetInt($"{widgetId}.transparency", Default.Transparency),
            p.GetBoolean($"{widgetId}.done", Default.ShowDone));
    }

    public void Save(Context context, int widgetId) => Store(context).Edit()!
        .PutString($"{widgetId}.theme", Theme)!
        .PutString($"{widgetId}.color", Color)!
        .PutInt($"{widgetId}.transparency", Transparency)!
        .PutBoolean($"{widgetId}.done", ShowDone)!
        .Apply();

    public static void Remove(Context context, int widgetId) => Store(context).Edit()!
        .Remove($"{widgetId}.theme")!.Remove($"{widgetId}.color")!.Remove($"{widgetId}.transparency")!.Remove($"{widgetId}.done")!.Apply();

    public static string AppColor(Context context) => Store(context).GetString(AppColorKey, "")!;

    public static void SaveAppColor(Context context, string color) => Store(context).Edit()!.PutString(AppColorKey, color)!.Apply();
}

public enum Paint { Surface, Surface2, Border, Text, Text2, Primary, OnPrimary, Warn }

/// <summary>Paints the views of a widget in the chosen theme and colour.</summary>
public sealed class WidgetLook
{
    private readonly WidgetPalette _light, _dark;
    private readonly string _theme;
    private readonly bool _phoneIsDark;

    public WidgetSettings Settings { get; }

    public WidgetLook(Context context, WidgetSettings settings)
    {
        Settings = settings;
        _theme = settings.Theme;
        var color = settings.Color == "app" ? WidgetSettings.AppColor(context) : settings.Color;
        _light = WidgetPalette.For(false, color);
        _dark = WidgetPalette.For(true, color);
        _phoneIsDark = (context.Resources!.Configuration!.UiMode & UiMode.NightMask) == UiMode.NightYes;
    }

    private static int Pick(WidgetPalette p, Paint paint) => paint switch
    {
        Paint.Surface => p.Surface, Paint.Surface2 => p.Surface2, Paint.Border => p.Border, Paint.Text => p.Text,
        Paint.Text2 => p.Text2, Paint.Primary => p.Primary, Paint.OnPrimary => p.OnPrimary, _ => p.Warn,
    };

    private void Set(RemoteViews views, int id, string method, Paint paint)
    {
        // Android 12 and newer switch between the two colours by themselves when the phone changes its theme.
        if (_theme == "phone" && OperatingSystem.IsAndroidVersionAtLeast(31))
        {
            views.SetColorInt(id, method, Pick(_light, paint), Pick(_dark, paint));
            return;
        }
        bool dark = _theme == "dark" || (_theme == "phone" && _phoneIsDark);
        views.SetInt(id, method, Pick(dark ? _dark : _light, paint));
    }

    public void Text(RemoteViews views, int id, Paint paint) => Set(views, id, "setTextColor", paint);

    /// <summary>Colours an icon or a rounded background shape.</summary>
    public void Tint(RemoteViews views, int id, Paint paint) => Set(views, id, "setColorFilter", paint);

    /// <summary>The card behind the whole widget, with the chosen transparency.</summary>
    public void Background(RemoteViews views, int id)
    {
        Tint(views, id, Paint.Surface);
        int see = Math.Clamp(Settings.Transparency, 0, WidgetSettings.MaxTransparency);
        views.SetInt(id, "setImageAlpha", 255 - 255 * see / 100);
    }
}

using Android.Content;
using Android.Graphics;
using Android.Views;
using Android.Widget;
using LifeOS.App.Services;

namespace LifeOS.App.Widgets;

/// <summary>Draws one line of a list widget.</summary>
public static class WidgetRows
{
    public static RemoteViews Draw(Context context, WidgetLook look, WidgetRow row, DateTime day)
    {
        var views = new RemoteViews(context.PackageName, Resource.Layout.widget_row);
        bool faded = row.Done || row.Cancelled;

        look.Tint(views, Resource.Id.row_background, Paint.Surface2);

        // The round tick, or a dot for things that cannot be ticked (classes and trips).
        views.SetViewVisibility(Resource.Id.row_check, row.CanToggle ? ViewStates.Visible : ViewStates.Gone);
        views.SetViewVisibility(Resource.Id.row_dot_box, row.CanToggle ? ViewStates.Gone : ViewStates.Visible);
        look.Tint(views, Resource.Id.row_dot, row.Cancelled ? Paint.Text2 : Paint.Primary);
        views.SetViewVisibility(Resource.Id.row_ring, row.Done ? ViewStates.Gone : ViewStates.Visible);
        views.SetViewVisibility(Resource.Id.row_fill, row.Done ? ViewStates.Visible : ViewStates.Gone);
        views.SetViewVisibility(Resource.Id.row_tick, row.Done ? ViewStates.Visible : ViewStates.Gone);
        look.Tint(views, Resource.Id.row_ring, Paint.Text2);
        look.Tint(views, Resource.Id.row_fill, Paint.Primary);
        look.Tint(views, Resource.Id.row_tick, Paint.OnPrimary);
        views.SetContentDescription(Resource.Id.row_check, $"{(row.Done ? "Mark not done" : "Mark done")}: {row.Title}");

        Text(views, Resource.Id.row_time, row.Time);
        look.Text(views, Resource.Id.row_time, faded ? Paint.Text2 : Paint.Primary);
        views.SetTextViewText(Resource.Id.row_title, row.Title);
        look.Text(views, Resource.Id.row_title, faded ? Paint.Text2 : Paint.Text);
        var flags = PaintFlags.AntiAlias;
        if (faded) flags |= PaintFlags.StrikeThruText;
        views.SetInt(Resource.Id.row_title, "setPaintFlags", (int)flags);
        Text(views, Resource.Id.row_detail, row.Detail);
        look.Text(views, Resource.Id.row_detail, row.Cancelled ? Paint.Warn : Paint.Text2);
        Text(views, Resource.Id.row_badge, row.Badge);
        look.Text(views, Resource.Id.row_badge, Paint.Primary);

        // Tapping the circle ticks; tapping the rest opens the item. A habit row ticks wherever you tap.
        bool habit = row.Kind == "Habit";
        var open = row.CanToggle
            ? Fill("edit", row.Kind, row.Id, day)
            : Fill("page", row.Kind == "Class" ? "university" : "travel", 0, day);
        if (row.CanToggle) views.SetOnClickFillInIntent(Resource.Id.row_check, Fill(WidgetIntents.Toggle, row.Kind, row.Id, day));
        views.SetOnClickFillInIntent(Resource.Id.row_body, habit ? Fill(WidgetIntents.Toggle, row.Kind, row.Id, day) : open);
        return views;
    }

    private static void Text(RemoteViews views, int id, string text)
    {
        views.SetTextViewText(id, text);
        views.SetViewVisibility(id, text.Length == 0 ? ViewStates.Gone : ViewStates.Visible);
    }

    /// <summary>What a tap on this row adds to the list's intent.</summary>
    private static Intent Fill(string what, string name, int id, DateTime day)
    {
        var intent = new Intent();
        intent.PutExtra(WidgetIntents.What, what);
        intent.PutExtra(WidgetIntents.Name, name);
        intent.PutExtra(WidgetIntents.ItemId, id);
        intent.PutExtra(WidgetIntents.Day, day.Ticks);
        return intent;
    }
}

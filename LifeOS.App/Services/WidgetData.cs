using LifeOS.MVC.Data;
using LifeOS.MVC.Models;
using LifeOS.MVC.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LifeOS.App.Services
{
    /// <summary>The home screen widgets of the phone app.</summary>
    public enum WidgetKind { NextUp, Today, Tasks, Travel, Habits, Prayers, QuickAdd }

    /// <summary>One line in a list widget. Kind is a timeline kind, a task kind or "Habit".</summary>
    public record WidgetRow(string Kind, int Id, string Time, string Title, string Detail, bool Done, bool CanToggle, bool Cancelled = false, string Badge = "");

    /// <summary>The content of a list widget: the line under its title, its rows and the text for an empty list.</summary>
    public record WidgetList(string Subtitle, List<WidgetRow> Rows, string Empty);

    public record NextUp(string Label, string Title, string Time, string Detail, string Extra);

    /// <summary>On is false when prayer tracking is switched off.</summary>
    public record PrayerState(bool On, bool[] Done);

    /// <summary>What the widgets show and what a tap on them changes. Uses the same rules as the app's own pages.</summary>
    public static class WidgetData
    {
        public static async Task<NextUp> NextUpAsync(AppDbContext db, DateTime now)
        {
            var days = await TimelineService.BuildRangeAsync(db, now.Date, 2);
            int minute = (int)now.TimeOfDay.TotalMinutes;

            var open = days[0].Open.Where(i => i.End > minute).ToList();
            var item = open.FirstOrDefault(i => i.Start <= minute) ?? open.FirstOrDefault();
            string label;
            if (item != null) label = item.Start <= minute ? "Now" : "Next";
            else
            {
                item = days[1].Open.FirstOrDefault();
                if (item == null)
                    return new NextUp(days[0].Holiday != null ? "Holiday" : "Today", "Nothing else planned", "", "Enjoy the free time.", "");
                label = "Tomorrow";
            }

            string extra = "";
            if (item.Kind == "Travel")
            {
                int left = (await TimelineService.TravelTasksAsync(db, label == "Tomorrow" ? now.Date.AddDays(1) : now.Date)).Count(t => !t.IsDone);
                if (left > 0) extra = left == 1 ? "1 travel task" : $"{left} travel tasks";
            }
            return new NextUp(label, item.Title, TimeText.Range(item.Start, item.End)!, item.Detail, extra);
        }

        public static async Task<WidgetList> TodayAsync(AppDbContext db, DateTime now, bool showDone)
        {
            var day = await TimelineService.BuildAsync(db, now.Date);
            var rows = day.Items.Where(i => showDone || !i.IsDone)
                .Select(i => new WidgetRow(i.Kind, i.Id, TimeText.Of(i.Start), i.Title,
                    i.IsCancelled ? "Cancelled" : i.Detail, i.IsDone, i.CanToggle && !i.IsCancelled, i.IsCancelled))
                .ToList();
            var subtitle = now.ToString("ddd, d MMM") + (day.Holiday != null ? " · Holiday" : "");
            return new WidgetList(subtitle, rows, day.Items.Count == 0 ? "Nothing planned for today." : "All done for today.");
        }

        /// <summary>The same tasks as the home page: due today or repeated today, open overdue ones, study and job tasks.</summary>
        public static async Task<WidgetList> TasksAsync(IServiceProvider sp, DateTime now, bool showDone)
        {
            var db = sp.GetRequiredService<AppDbContext>();
            var today = now.Date;
            var rows = new List<WidgetRow>();

            foreach (var d in await sp.GetRequiredService<TaskService>().GetForDayAsync(today, includeOverdue: true))
            {
                var text = d.IsOverdue ? "Overdue · " + d.Task.DueDate!.Value.ToString("dd MMM")
                    : d.Task.IsRepeated ? TaskService.RepeatText(d.Task) : "Due today";
                rows.Add(new WidgetRow("Task", d.Task.Id, "", d.Task.Title, Join(text, TimeText.Range(d.Task.StartMinutes, d.Task.EndMinutes)), d.IsDone, true));
            }

            bool Due(DateTime? due, bool done, DateTime? completedAt) =>
                due.HasValue && due.Value.Date <= today && (!done || completedAt?.Date == today);
            string When(DateTime due, bool done) => !done && due.Date < today ? "Overdue · " + due.ToString("dd MMM") : "Due today";

            foreach (var s in (await StudyTaskItems.LoadAllAsync(db)).Where(s => Due(s.DueDate, s.IsCompleted, s.CompletedAt)))
                rows.Add(new WidgetRow("StudyTask", s.Id, "", s.Title,
                    Join("Study: " + s.StudySubject?.Name, When(s.DueDate!.Value, s.IsCompleted), TimeText.Range(s.StartMinutes, s.EndMinutes)), s.IsCompleted, true));
            foreach (var j in (await JobTaskItems.LoadAllAsync(db)).Where(j => Due(j.DueDate, j.IsCompleted, j.CompletedAt)))
                rows.Add(new WidgetRow("JobTask", j.Id, "", j.Title,
                    Join("Job: " + j.Job?.Name, When(j.DueDate!.Value, j.IsCompleted), TimeText.Range(j.StartMinutes, j.EndMinutes)), j.IsCompleted, true));

            return List(rows, showDone, "No tasks for today.");
        }

        public static async Task<WidgetList> TravelAsync(AppDbContext db, DateTime now, bool showDone)
        {
            var rows = (await TimelineService.TravelTasksAsync(db, now.Date))
                .Select(t => new WidgetRow(t.Kind, t.Id, "", t.Title, t.Detail, t.IsDone, true)).ToList();
            return List(rows, showDone, "No travel tasks.");
        }

        public static async Task<WidgetList> HabitsAsync(AppDbContext db, DateTime now, bool showDone)
        {
            var today = now.Date;
            var habits = (await db.Habits.AsNoTracking().Where(h => !h.IsArchived).OrderBy(h => h.SortOrder).ThenBy(h => h.Id).ToListAsync())
                .Where(h => HabitMath.IsActiveOn(h, today)).ToList();
            var values = await db.HabitLogs.AsNoTracking().Where(l => l.Date == today).ToDictionaryAsync(l => l.HabitId, l => l.Value);
            var rows = habits.Select(h =>
            {
                int value = values.GetValueOrDefault(h.Id);
                bool count = h.Kind == "Count";
                return new WidgetRow("Habit", h.Id, "", h.Name, count ? Join($"{value} of {h.Target}", h.Unit) : "",
                    HabitMath.IsDone(h, value), true, false, count && value < h.Target ? "+1" : "");
            }).ToList();
            return List(rows, showDone, "No habits for today.");
        }

        public static async Task<PrayerState> PrayersAsync(AppDbContext db, DateTime now)
        {
            if (!await Features.PrayersOnAsync(db)) return new PrayerState(false, new bool[5]);
            var today = now.Date;
            var entry = await db.SpiritualEntries.AsNoTracking().FirstOrDefaultAsync(s => s.Date == today);
            return new PrayerState(true, entry?.Prayers ?? new bool[5]);
        }

        /// <summary>A tick on a list widget, for today.</summary>
        public static async Task ToggleAsync(IServiceProvider sp, string kind, int id, DateTime day)
        {
            if (kind != "Habit")
            {
                await TaskActions.ToggleAsync(sp, kind, id, day.Date);
                return;
            }

            // The same one-tap rule as the home page: done / not done, or +1 for a counting habit (back to 0 after the target).
            var db = sp.GetRequiredService<AppDbContext>();
            var habit = await db.Habits.AsNoTracking().FirstOrDefaultAsync(h => h.Id == id);
            if (habit == null) return;
            var date = day.Date;
            var log = await db.HabitLogs.FirstOrDefaultAsync(l => l.HabitId == id && l.Date == date);
            int current = log?.Value ?? 0;
            int next = habit.Kind == "Count" ? (current >= habit.Target ? 0 : current + 1) : (current > 0 ? 0 : 1);
            if (next == 0) { if (log != null) db.HabitLogs.Remove(log); }
            else if (log == null) db.HabitLogs.Add(new HabitLog { HabitId = id, Date = date, Value = next });
            else log.Value = next;
            await db.SaveChangesAsync();
        }

        public static async Task TogglePrayerAsync(AppDbContext db, int index, DateTime day)
        {
            if (index is < 0 or > 4 || !await Features.PrayersOnAsync(db)) return;
            var date = day.Date;
            var existing = await db.SpiritualEntries.FirstOrDefaultAsync(x => x.Date == date);
            var target = existing ?? new SpiritualEntry { Date = date };
            bool[] flags = { target.Fajr, target.Dhuhr, target.Asr, target.Maghrib, target.Isha };
            flags[index] = !flags[index];
            target.Fajr = flags[0]; target.Dhuhr = flags[1]; target.Asr = flags[2]; target.Maghrib = flags[3]; target.Isha = flags[4];
            target.PrayersTotal = 5;
            target.PrayersDone = flags.Count(x => x);
            if (existing == null) db.SpiritualEntries.Add(target);
            await db.SaveChangesAsync();
        }

        /// <summary>The next moment at which a widget shows something else: a start or end time today, or midnight.</summary>
        public static async Task<DateTime> NextChangeAsync(AppDbContext db, DateTime now)
        {
            int minute = (int)now.TimeOfDay.TotalMinutes;
            var next = (await TimelineService.BuildAsync(db, now.Date)).Items
                .SelectMany(i => new[] { i.Start, i.End }).Where(m => m > minute).DefaultIfEmpty(24 * 60).Min();
            return now.Date.AddMinutes(next);
        }

        private static WidgetList List(List<WidgetRow> rows, bool showDone, string empty)
        {
            int done = rows.Count(r => r.Done), total = rows.Count;
            var shown = rows.Where(r => showDone || !r.Done).OrderBy(r => r.Done).ToList();
            return new WidgetList(total == 0 ? "Today" : $"{done} of {total} done", shown, total == 0 ? empty : "All done. Nice work!");
        }

        private static string Join(params string?[] parts) => string.Join(" · ", parts.Where(p => !string.IsNullOrWhiteSpace(p)));
    }
}

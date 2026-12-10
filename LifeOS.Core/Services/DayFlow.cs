using LifeOS.MVC.Data;
using LifeOS.MVC.Models;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.MVC.Services
{
    /// <summary>Something that can be one of the day's 3 must-do things.</summary>
    /// <param name="Kind">A block kind (Plan, Task, Routine, ...), or <see cref="DayFlow.NewKind"/> for a typed one.</param>
    public record MustChoice(string Kind, int? Id, string Title, string Detail = "")
    {
        public string Key => Id == null ? Kind + ":" + Title : Kind + ":" + Id;
    }

    /// <summary>What the morning screen shows.</summary>
    public class MorningPlan
    {
        public int Classes { get; set; }
        public int Prayers { get; set; }
        public int WorkMinutes { get; set; }
        public int RoutineMinutes { get; set; }
        /// <summary>What you wrote last night to do better today.</summary>
        public string? LastNote { get; set; }
        public List<MustChoice> Choices { get; } = new();
        /// <summary>The promise is made: removing a must-do needs a reason.</summary>
        public bool Locked { get; set; }
        /// <summary>Keys of the choices that are must-do already.</summary>
        public HashSet<string> Chosen { get; } = new();
    }

    /// <summary>One thing that is still open at night.</summary>
    /// <param name="Moves">It goes to tomorrow when the day is closed.</param>
    public record OpenItem(string Title, bool Moves);

    /// <summary>The start and the end of a day: choose 3 must-do things in the morning, close the day at night.</summary>
    public static class DayFlow
    {
        public const string NewKind = "New";
        /// <summary>Setting that holds the date of the last finished morning start.</summary>
        public const string MorningKey = "sys.morning";
        public const int MustDoCount = 3;
        /// <summary>Record kind that remembers why the locked plan was changed.</summary>
        public const string ChangeKind = "PlanChange";
        private const int Evening = 20 * 60;

        private static string Stamp(DateTime day) => day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

        public static async Task<bool> MorningDoneAsync(AppDbContext db, DateTime today)
        {
            var row = await db.AppSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == MorningKey);
            if (row?.Value == Stamp(today.Date)) return true;
            // Chosen last night or on the other device: nothing left to ask.
            var day = today.Date;
            return await db.PlanItems.CountAsync(p => p.Date == day && p.IsMit) >= MustDoCount;
        }

        /// <summary>Is this reason long enough to change the locked plan?</summary>
        public static bool IsReason(string? reason) => (reason ?? "").Trim().Length >= DaySystem.MinReasonLength;

        /// <summary>Remembers that a must-do was taken out of the locked plan, and why. The caller saves.</summary>
        public static void LogChange(AppDbContext db, DateTime today, string title, string reason)
        {
            reason = reason.Trim();
            db.BlockRecords.Add(new BlockRecord
            {
                Date = today.Date, SourceKind = ChangeKind, Status = "Changed",
                // Every change is its own record, also after a sync.
                Slot = Guid.NewGuid().ToString("N")[..20],
                Title = title.Length > 200 ? title[..200] : title,
                Reason = reason.Length > 500 ? reason[..500] : reason,
                UpdatedAt = DateTime.Now,
            });
        }

        public static async Task<MorningPlan> MorningAsync(AppDbContext db, DateTime today, DateTime now)
        {
            var day = today.Date;
            var built = await DaySystem.BuildAsync(db, day, now);
            var plan = new MorningPlan
            {
                Classes = built.Blocks.Count(b => b.Kind == "Class"),
                Prayers = built.Blocks.Count(b => b.Kind == "Prayer"),
                WorkMinutes = built.Blocks.Where(b => b.Kind is not ("Class" or "Travel" or "Prayer" or "Routine")).Sum(b => b.End - b.Start),
                RoutineMinutes = built.Blocks.Where(b => b.Kind == "Routine").Sum(b => b.End - b.Start),
            };
            plan.Locked = await MorningDoneAsync(db, day);
            plan.LastNote = (await db.DayReflections.AsNoTracking().Where(r => r.Date < day && r.Notes != null && r.Notes != "")
                .OrderByDescending(r => r.Date).FirstOrDefaultAsync())?.Notes;

            foreach (var b in built.Blocks.Where(b => b.Kind is not ("Class" or "Travel" or "Prayer") && b.State != BlockState.Done))
                plan.Choices.Add(new MustChoice(b.Kind, b.Id, b.Title, TimeText.Of(b.Start)));

            // Tasks of today that have no time.
            foreach (var t in await new TaskService(db).GetForDayAsync(day, includeOverdue: true))
                if (!t.IsDone && !plan.Choices.Any(c => c.Kind == "Task" && c.Id == t.Task.Id))
                    plan.Choices.Add(new MustChoice("Task", t.Task.Id, t.Task.Title, t.IsOverdue ? "Overdue" : "Any time"));

            // Must-do things chosen before (last night, or on the Daily plan page).
            foreach (var mit in await db.PlanItems.AsNoTracking().Where(p => p.Date == day && p.IsMit).OrderBy(p => p.Id).ToListAsync())
            {
                var match = plan.Choices.FirstOrDefault(c => Matches(mit, c));
                if (match == null)
                {
                    match = new MustChoice("Plan", mit.Id, mit.Title, "In your plan");
                    plan.Choices.Insert(0, match);
                }
                plan.Chosen.Add(match.Key);
            }
            return plan;
        }

        private static bool Matches(PlanItem item, MustChoice choice) =>
            choice.Id != null && ((choice.Kind == "Plan" && item.Id == choice.Id) || (item.SourceKind == choice.Kind && item.SourceId == choice.Id));

        /// <summary>
        /// Makes exactly these the day's must-do things and locks the plan.
        /// Returns false, and saves nothing, when this removes a locked must-do without a reason.
        /// </summary>
        public static async Task<bool> SaveMustDoAsync(AppDbContext db, DateTime today, IReadOnlyList<MustChoice> choices, string? reason = null)
        {
            var day = today.Date;
            var items = await db.PlanItems.Where(p => p.Date == day).ToListAsync();
            var picked = choices.Take(MustDoCount).ToList();

            // Others stop being must-do; they stay in the plan.
            var removed = items.Where(i => i.IsMit && !picked.Any(c => Matches(i, c))).ToList();
            if (removed.Count > 0 && await MorningDoneAsync(db, day))
            {
                if (!IsReason(reason)) return false;
                foreach (var item in removed) LogChange(db, day, item.Title, reason!);
            }
            foreach (var item in removed)
                item.IsMit = false;

            foreach (var choice in picked)
            {
                var item = items.FirstOrDefault(i => Matches(i, choice));
                if (item != null) { item.IsMit = true; continue; }
                var title = choice.Title.Trim();
                db.PlanItems.Add(new PlanItem
                {
                    Date = day, IsMit = true, Title = title.Length > 200 ? title[..200] : title,
                    SourceKind = choice.Kind == NewKind || choice.Id == null ? "Free" : choice.Kind,
                    SourceId = choice.Kind == NewKind ? null : choice.Id,
                });
            }

            var setting = await db.AppSettings.FirstOrDefaultAsync(s => s.Key == MorningKey);
            if (setting == null) db.AppSettings.Add(new AppSetting { Key = MorningKey, Value = Stamp(day) });
            else setting.Value = Stamp(day);
            await db.SaveChangesAsync();
            return true;
        }

        /// <summary>"Move it to tonight": 8 in the evening, or half an hour from now when it is later.</summary>
        public static int Tonight(DateTime now) => Math.Min(Math.Max(Evening, (int)now.TimeOfDay.TotalMinutes + 30), 24 * 60 - 1);

        /// <summary>The block you are doing, once its time is over.</summary>
        public static SystemBlock? CheckInDue(SystemDay day, DateTime now) =>
            day.Active is { } active && active.End <= (int)now.TimeOfDay.TotalMinutes ? active : null;

        public static async Task<bool> IsClosedAsync(AppDbContext db, DateTime today)
        {
            var day = today.Date;
            return await db.DayReflections.AnyAsync(r => r.Date == day);
        }

        /// <summary>Everything still open: what a closed day would move, and what is simply not finished.</summary>
        public static async Task<List<OpenItem>> OpenItemsAsync(AppDbContext db, DateTime today, DateTime now)
        {
            var (blocks, tasks, plans) = await OpenAsync(db, today.Date, now);
            var moving = tasks.Select(t => t.Title).Concat(plans.Select(p => p.Title)).ToList();
            var list = moving.Distinct().Select(t => new OpenItem(t, true)).ToList();
            list.AddRange(blocks.Where(b => b.Kind is not ("Task" or "Plan") && !moving.Contains(b.Title)).Select(b => new OpenItem(b.Title, false)));
            return list;
        }

        private static async Task<(List<SystemBlock> Blocks, List<PersonalTask> Tasks, List<PlanItem> Plans)> OpenAsync(AppDbContext db, DateTime day, DateTime now)
        {
            var blocks = (await DaySystem.BuildAsync(db, day, now)).Blocks
                .Where(b => b.State is BlockState.Waiting or BlockState.Active or BlockState.Missed && b.Detail != DaySystem.MovedDetail)
                .ToList();
            var skipped = (await db.BlockRecords.AsNoTracking().Where(r => r.Date == day && r.Status == "Skipped" && r.SourceKind == "Task").ToListAsync())
                .Select(r => r.SourceId).ToHashSet();

            var next = day.AddDays(1);
            // One-time tasks due today or earlier. A skipped one stays where it is.
            var tasks = (await db.PersonalTasks.Where(t => t.Repeat == "None" && !t.IsCompleted && t.DueDate < next).ToListAsync())
                .Where(t => !skipped.Contains(t.Id)).ToList();
            // Plan items. A link to a routine or a prayer belongs to this day only.
            var plans = await db.PlanItems.Where(p => p.Date == day && !p.IsDone && (p.SourceKind == "Free" || p.SourceKind == "Task")).ToListAsync();
            var doneBlocks = (await db.BlockRecords.AsNoTracking().Where(r => r.Date == day && (r.Status == "Done" || r.Status == "Skipped") && r.SourceKind == "Plan").ToListAsync())
                .Select(r => r.SourceId).ToHashSet();
            var openTaskIds = tasks.Select(t => t.Id).ToHashSet();
            plans = plans.Where(p => !doneBlocks.Contains(p.Id) && (p.SourceKind != "Task" || (p.SourceId is int id && openTaskIds.Contains(id)))).ToList();
            return (blocks, tasks, plans);
        }

        /// <summary>Night shutdown: moves the open tasks to tomorrow and saves the day. Returns how many moved.</summary>
        public static async Task<int> CloseDayAsync(AppDbContext db, DateTime today, DateTime now, int mood, string note)
        {
            var day = today.Date;
            var tomorrow = day.AddDays(1);
            var (blocks, tasks, plans) = await OpenAsync(db, day, now);
            var records = await db.BlockRecords.Where(r => r.Date == day).ToListAsync();

            // Today still remembers that these were not finished, so closing does not raise the score.
            void Remember(SystemBlock b)
            {
                var record = records.FirstOrDefault(r => r.SourceKind == b.Kind && r.SourceId == b.Id && r.Slot == b.Slot);
                if (record == null)
                {
                    record = new BlockRecord { Date = day, SourceKind = b.Kind, SourceId = b.Id, Slot = b.Slot };
                    db.BlockRecords.Add(record);
                }
                record.Title = b.Title.Length > 200 ? b.Title[..200] : b.Title;
                record.Status = DaySystem.MovedStatus;
                record.StartMinutes = b.Start;
                record.IsMustDo = b.IsMustDo;
                record.UpdatedAt = DateTime.Now;
            }

            foreach (var b in blocks.Where(b => b.Level == SystemLevel.Strict))
                if ((b.Kind == "Task" && tasks.Any(t => t.Id == b.Id)) || (b.Kind == "Plan" && plans.Any(p => p.Id == b.Id)))
                    Remember(b);

            foreach (var t in tasks) t.DueDate = tomorrow;
            int mustDo = await db.PlanItems.CountAsync(p => p.Date == tomorrow && p.IsMit);
            foreach (var p in plans)
            {
                p.Date = tomorrow;
                if (!p.IsMit) continue;
                if (mustDo >= MustDoCount) p.IsMit = false;
                else mustDo++;
            }

            var reflection = await db.DayReflections.FirstOrDefaultAsync(r => r.Date == day);
            if (reflection == null)
            {
                reflection = new DayReflection { Date = day };
                db.DayReflections.Add(reflection);
            }
            if (mood > 0) reflection.Mood = mood;
            note = (note ?? "").Trim();
            if (note.Length > 0) reflection.Notes = note.Length > 2000 ? note[..2000] : note;

            await db.SaveChangesAsync();
            return tasks.Count + plans.Count(p => p.SourceKind == "Free");
        }
    }
}

using LifeOS.MVC.Data;
using LifeOS.MVC.Models;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.MVC.Services
{
    /// <summary>One thing that happens at a time of day.</summary>
    public class TimelineItem
    {
        /// <summary>Class | Travel | Plan | Task | ProjectTask | StudyTask | JobTask</summary>
        public string Kind { get; set; } = "";
        public int Id { get; set; }
        public string Title { get; set; } = "";
        public string Detail { get; set; } = "";
        public int Start { get; set; }
        public int End { get; set; }
        public bool IsDone { get; set; }
        public bool IsCancelled { get; set; }
        public bool IsTravelTask { get; set; }
        /// <summary>For a plan item: what it points to.</summary>
        public string? SourceKind { get; set; }
        public int? SourceId { get; set; }
        /// <summary>Titles of other items that use the same time.</summary>
        public List<string> Clashes { get; } = new();

        public bool CanToggle => Kind != "Class" && Kind != "Travel";
        public string Key => Kind + ":" + Id;
    }

    /// <summary>A task to do while travelling.</summary>
    public record TravelTask(string Kind, int Id, string Title, string Detail, bool IsDone);

    public class DayTimeline
    {
        public DateTime Date { get; set; }
        public List<TimelineItem> Items { get; } = new();
        /// <summary>Set when the whole day is a holiday.</summary>
        public ClassOff? Holiday { get; set; }

        /// <summary>Items that still take up time: not cancelled and not done.</summary>
        public IEnumerable<TimelineItem> Open => Items.Where(i => !i.IsCancelled && !i.IsDone);
    }

    /// <summary>Puts classes, travel, timed tasks and planned blocks of one day on a single line of time.</summary>
    public static class TimelineService
    {
        public static bool OnWeekday(int daysMask, DateTime day) => (daysMask & TaskService.DayBit(day.DayOfWeek)) != 0;

        public static async Task<DayTimeline> BuildAsync(AppDbContext db, DateTime date) =>
            (await BuildRangeAsync(db, date, 1))[0];

        /// <summary>Several days at once, reading each table only one time.</summary>
        public static async Task<List<DayTimeline>> BuildRangeAsync(AppDbContext db, DateTime from, int days)
        {
            from = from.Date;
            var to = from.AddDays(days);

            var classes = await db.ClassSlots.AsNoTracking().Include(c => c.Semester).Include(c => c.StudySubject).ToListAsync();
            var offs = await db.ClassOffs.AsNoTracking().Where(o => o.Date >= from && o.Date < to).ToListAsync();
            var travel = await db.TravelBlocks.AsNoTracking().ToListAsync();
            var plans = await db.PlanItems.AsNoTracking().Where(p => p.Date >= from && p.Date < to).ToListAsync();
            var tasks = await db.PersonalTasks.AsNoTracking().Include(t => t.Completions).Where(t => t.StartMinutes != null).ToListAsync();
            var projectTasks = await db.ProjectTasks.AsNoTracking().Include(t => t.Project)
                .Where(t => t.StartMinutes != null && t.DueDate >= from && t.DueDate < to).ToListAsync();
            var studyTasks = await db.StudyTasks.AsNoTracking().Include(t => t.StudySubject)
                .Where(t => t.StartMinutes != null && t.DueDate >= from && t.DueDate < to).ToListAsync();
            var jobTasks = await db.JobTasks.AsNoTracking().Include(t => t.Job)
                .Where(t => t.StartMinutes != null && t.DueDate >= from && t.DueDate < to && t.Job!.Status != "Ended").ToListAsync();

            var result = new List<DayTimeline>();
            for (var day = from; day < to; day = day.AddDays(1))
            {
                var line = new DayTimeline { Date = day, Holiday = offs.FirstOrDefault(o => o.Date.Date == day && o.ClassSlotId == null) };

                foreach (var c in classes.Where(c => c.Semester != null && day >= c.Semester.StartDate.Date && day <= c.Semester.EndDate.Date && OnWeekday(c.DaysMask, day)))
                {
                    var off = line.Holiday ?? offs.FirstOrDefault(o => o.Date.Date == day && o.ClassSlotId == c.Id);
                    line.Items.Add(new TimelineItem
                    {
                        Kind = "Class", Id = c.Id, Title = c.Title, Start = c.StartMinutes, End = c.EndMinutes, IsCancelled = off != null,
                        Detail = Join(c.ClassType, string.IsNullOrWhiteSpace(c.Room) ? null : "Room " + c.Room, c.Teacher, off?.Note),
                    });
                }

                bool hasClass = line.Items.Any(i => !i.IsCancelled);
                foreach (var t in travel.Where(t => OnWeekday(t.DaysMask, day) && (!t.OnlyOnClassDays || hasClass)))
                    line.Items.Add(new TimelineItem { Kind = "Travel", Id = t.Id, Title = t.Title, Detail = "Travel", Start = t.StartMinutes, End = t.EndMinutes });

                var dayPlans = plans.Where(p => p.Date.Date == day).ToList();
                foreach (var p in dayPlans.Where(p => p.StartMinutes != null))
                    line.Items.Add(new TimelineItem
                    {
                        Kind = "Plan", Id = p.Id, Title = p.Title, Start = p.StartMinutes!.Value, End = p.EndMinutes ?? p.StartMinutes.Value + 30, IsDone = p.IsDone,
                        Detail = p.IsMit ? "Most important" : "Planned", SourceKind = p.SourceKind, SourceId = p.SourceId,
                    });

                // A task that already has its own timed plan item is not listed twice.
                var planned = dayPlans.Where(p => p.StartMinutes != null && p.SourceId != null).Select(p => (p.SourceKind, p.SourceId!.Value)).ToHashSet();
                void AddTask(string kind, int id, string title, string detail, int? start, int? end, bool done, bool travelTask)
                {
                    if (start == null || planned.Contains((kind, id))) return;
                    line.Items.Add(new TimelineItem { Kind = kind, Id = id, Title = title, Detail = detail, Start = start.Value, End = end ?? start.Value + 30, IsDone = done, IsTravelTask = travelTask });
                }

                foreach (var t in tasks.Where(t => TaskService.OccursOn(t, day)))
                    AddTask("Task", t.Id, t.Title, t.IsRepeated ? "Repeated task" : "Task", t.StartMinutes, t.EndMinutes,
                        t.IsRepeated ? t.Completions.Any(c => c.Date.Date == day) : t.IsCompleted, t.IsTravelTask);
                foreach (var t in projectTasks.Where(t => t.DueDate!.Value.Date == day))
                    AddTask("ProjectTask", t.Id, t.Title, Join("Project", t.Project?.Title), t.StartMinutes, t.EndMinutes, t.IsCompleted, t.IsTravelTask);
                foreach (var t in studyTasks.Where(t => t.DueDate!.Value.Date == day))
                    AddTask("StudyTask", t.Id, t.Title, Join("Study", t.StudySubject?.Name), t.StartMinutes, t.EndMinutes, t.IsCompleted, t.IsTravelTask);
                foreach (var t in jobTasks.Where(t => t.DueDate!.Value.Date == day))
                    AddTask("JobTask", t.Id, t.Title, Join("Job", t.Job?.Name), t.StartMinutes, t.EndMinutes, t.IsCompleted, t.IsTravelTask);

                var sorted = line.Items.OrderBy(i => i.Start).ThenBy(i => i.End).ToList();
                line.Items.Clear();
                line.Items.AddRange(sorted);
                MarkClashes(line);
                result.Add(line);
            }
            return result;
        }

        private static void MarkClashes(DayTimeline line)
        {
            var open = line.Open.ToList();
            for (int i = 0; i < open.Count; i++)
                for (int j = i + 1; j < open.Count; j++)
                {
                    var a = open[i];
                    var b = open[j];
                    if (a.Start >= b.End || b.Start >= a.End) continue;
                    // A travel task during travel is the plan, not a clash.
                    if ((a.Kind == "Travel" && b.IsTravelTask) || (b.Kind == "Travel" && a.IsTravelTask)) continue;
                    a.Clashes.Add(b.Title);
                    b.Clashes.Add(a.Title);
                }
        }

        /// <summary>
        /// Travel tasks for one day: open ones that are due by then (or have no date), repeated ones that occur,
        /// and the ones finished that day, so they can be unticked.
        /// </summary>
        public static async Task<List<TravelTask>> TravelTasksAsync(AppDbContext db, DateTime date)
        {
            var day = date.Date;
            var list = new List<TravelTask>();
            bool Shows(DateTime? due, bool done, DateTime? completedAt) =>
                done ? completedAt?.Date == day : due == null || due.Value.Date <= day;
            string Due(DateTime? due, int? start, int? end) => Join(due?.ToString("dd MMM"), TimeText.Range(start, end));

            foreach (var t in await db.PersonalTasks.AsNoTracking().Include(t => t.Completions).Where(t => t.IsTravelTask).ToListAsync())
            {
                if (t.IsRepeated)
                {
                    if (TaskService.OccursOn(t, day))
                        list.Add(new TravelTask("Task", t.Id, t.Title, Join(TaskService.RepeatText(t), TimeText.Range(t.StartMinutes, t.EndMinutes)), t.Completions.Any(c => c.Date.Date == day)));
                }
                else if (Shows(t.DueDate, t.IsCompleted, t.CompletedAt))
                    list.Add(new TravelTask("Task", t.Id, t.Title, Due(t.DueDate, t.StartMinutes, t.EndMinutes), t.IsCompleted));
            }
            foreach (var t in await db.ProjectTasks.AsNoTracking().Include(t => t.Project).Where(t => t.IsTravelTask).ToListAsync())
                if (Shows(t.DueDate, t.IsCompleted, t.CompletedAt))
                    list.Add(new TravelTask("ProjectTask", t.Id, t.Title, Join("Project: " + t.Project?.Title, Due(t.DueDate, t.StartMinutes, t.EndMinutes)), t.IsCompleted));
            foreach (var t in await db.StudyTasks.AsNoTracking().Include(t => t.StudySubject).Where(t => t.IsTravelTask).ToListAsync())
                if (Shows(t.DueDate, t.IsCompleted, t.CompletedAt))
                    list.Add(new TravelTask("StudyTask", t.Id, t.Title, Join("Study: " + t.StudySubject?.Name, Due(t.DueDate, t.StartMinutes, t.EndMinutes)), t.IsCompleted));
            foreach (var t in await db.JobTasks.AsNoTracking().Include(t => t.Job).Where(t => t.IsTravelTask && t.Job!.Status != "Ended").ToListAsync())
                if (Shows(t.DueDate, t.IsCompleted, t.CompletedAt))
                    list.Add(new TravelTask("JobTask", t.Id, t.Title, Join("Job: " + t.Job?.Name, Due(t.DueDate, t.StartMinutes, t.EndMinutes)), t.IsCompleted));

            return list.OrderBy(t => t.IsDone).ThenBy(t => t.Title).ToList();
        }

        private static string Join(params string?[] parts) => string.Join(" · ", parts.Where(p => !string.IsNullOrWhiteSpace(p)));
    }
}

using LifeOS.MVC.Data;
using LifeOS.MVC.Models;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.MVC.Services
{
    /// <summary>The score of one day of the week; null = the system was not used that day (or it is still to come).</summary>
    public record ReportDay(DateTime Date, int? Score);

    /// <summary>The thing skipped most, and the reason written for it most often.</summary>
    public record Skips(string Title, int Count, string Reason, string Kind, int? Id);

    /// <summary>Move a routine you keep skipping to the time when you get things done.</summary>
    public record TimeFix(int RoutineId, string Title, int From, int To);

    /// <summary>The honest report of a week, made from what you did with each block.</summary>
    public class WeekReport
    {
        /// <summary>How far back the best time of day is looked for.</summary>
        private const int BestTimeDays = 28;
        /// <summary>Fewer finished things than this say nothing about your best time.</summary>
        private const int BestTimeNeeds = 3;
        /// <summary>A routine is only worth moving after it was skipped this often.</summary>
        private const int FixNeedsSkips = 2;
        private const int Window = 120;

        public DateTime From { get; set; }
        public List<ReportDay> Days { get; } = new();
        public int? Average { get; set; }
        public int Done { get; set; }
        public int Skipped { get; set; }
        public Skips? MostSkipped { get; set; }
        /// <summary>Start of the two hours in which you finish the most, in minutes since midnight.</summary>
        public int? BestTime { get; set; }
        public TimeFix? Fix { get; set; }

        /// <summary>Monday of the week that holds this day.</summary>
        public static DateTime WeekStart(DateTime day) => day.Date.AddDays(-(((int)day.DayOfWeek + 6) % 7));

        public static async Task<WeekReport> BuildAsync(AppDbContext db, DateTime today, DateTime now)
        {
            today = today.Date;
            var report = new WeekReport { From = WeekStart(today) };
            var end = report.From.AddDays(7);
            var since = today.AddDays(-BestTimeDays);

            var records = await db.BlockRecords.AsNoTracking()
                .Where(r => r.Date >= since && r.Date < end && r.SourceKind != DayFlow.ChangeKind).ToListAsync();
            var week = records.Where(r => r.Date >= report.From).ToList();
            var routines = await db.Routines.AsNoTracking().ToListAsync();

            for (int i = 0; i < 7; i++)
            {
                var date = report.From.AddDays(i);
                if (date > today || !week.Any(r => r.Date.Date == date))
                {
                    report.Days.Add(new ReportDay(date, null));
                    continue;
                }
                var built = await DaySystem.BuildAsync(db, date, now);
                // A routine made later was not missed on this day.
                built.Blocks.RemoveAll(b => b.Kind == "Routine" && b.State == BlockState.Missed
                    && routines.Any(r => r.Id == b.Id && r.CreatedAt.Date > date));
                report.Days.Add(new ReportDay(date, built.Score));
                report.Done += built.Done;
                report.Skipped += built.Skipped;
            }
            var scores = report.Days.Where(d => d.Score != null).Select(d => d.Score!.Value).ToList();
            if (scores.Count > 0) report.Average = (int)Math.Round(scores.Average());

            var skipped = week.Where(r => r.Status == "Skipped")
                .GroupBy(r => (r.SourceKind, r.SourceId, r.Slot))
                .OrderByDescending(g => g.Count()).ThenByDescending(g => g.Max(r => r.UpdatedAt))
                .FirstOrDefault();
            if (skipped != null)
            {
                var latest = skipped.OrderByDescending(r => r.UpdatedAt).First();
                var reason = skipped.Where(r => !string.IsNullOrWhiteSpace(r.Reason))
                    .GroupBy(r => r.Reason!.Trim(), StringComparer.OrdinalIgnoreCase)
                    .OrderByDescending(g => g.Count()).ThenByDescending(g => g.Max(r => r.UpdatedAt))
                    .Select(g => g.Key).FirstOrDefault() ?? "";
                report.MostSkipped = new Skips(latest.Title, skipped.Count(), reason, latest.SourceKind, latest.SourceId);
            }

            // When things get finished. Prayers have fixed times, so they say nothing about this.
            var finished = records.Where(r => r.Status == "Done" && r.SourceKind != "Prayer" && r.UpdatedAt.Date == r.Date.Date)
                .Select(r => r.UpdatedAt.Hour).ToList();
            if (finished.Count >= BestTimeNeeds)
                report.BestTime = Enumerable.Range(0, 23)
                    .OrderByDescending(h => finished.Count(f => f == h || f == h + 1))
                    .ThenByDescending(h => finished.Count(f => f == h))
                    .First() * 60;

            if (report.MostSkipped is { Kind: "Routine" } worst && worst.Count >= FixNeedsSkips && report.BestTime is int best
                && routines.FirstOrDefault(r => r.Id == worst.Id) is { } routine
                && Math.Abs(routine.StartMinutes - best) >= Window / 2)
                report.Fix = new TimeFix(routine.Id, routine.Title, routine.StartMinutes, best);

            return report;
        }

        public static async Task ApplyAsync(AppDbContext db, TimeFix fix)
        {
            var routine = await db.Routines.FindAsync(fix.RoutineId);
            if (routine == null) return;
            routine.StartMinutes = fix.To;
            await db.SaveChangesAsync();
        }
    }
}

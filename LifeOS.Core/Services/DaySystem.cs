using LifeOS.MVC.Data;
using LifeOS.MVC.Models;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.MVC.Services
{
    public enum BlockState { Waiting, Active, Done, Skipped, Missed }

    /// <summary>One block of the day, with what happened to it.</summary>
    public class SystemBlock
    {
        /// <summary>Class | Travel | Plan | Task | ProjectTask | StudyTask | JobTask | Routine | Prayer</summary>
        public string Kind { get; set; } = "";
        public int? Id { get; set; }
        /// <summary>For a prayer: its name.</summary>
        public string Slot { get; set; } = "";
        public string Title { get; set; } = "";
        public string Detail { get; set; } = "";
        /// <summary>University | Travel | Prayer | Study | Work | Health | Life</summary>
        public string Area { get; set; } = "Life";
        public int Start { get; set; }
        public int End { get; set; }
        /// <summary>When its alarm should ring: later than Start when a class or a prayer is on.</summary>
        public int AlarmAt { get; set; }
        /// <summary>See <see cref="SystemLevel"/>.</summary>
        public string Level { get; set; } = SystemLevel.Strict;
        public BlockState State { get; set; }
        public string? Reason { get; set; }
        public int Snoozes { get; set; }
        public bool IsMustDo { get; set; }

        public string Key => $"{Kind}:{Id}{Slot}";
        public bool IsOpen => State is BlockState.Waiting or BlockState.Active;
        /// <summary>Is "done" stored on the thing itself (a task or a prayer tick), not only in the system?</summary>
        public bool HasOwnTick => Kind is not ("Class" or "Travel" or "Routine");
    }

    /// <summary>The whole day as the system sees it.</summary>
    public class SystemDay
    {
        public DateTime Date { get; set; }
        public List<SystemBlock> Blocks { get; } = new();

        public SystemBlock? Active => Blocks.FirstOrDefault(b => b.State == BlockState.Active);
        public IEnumerable<SystemBlock> Upcoming => Blocks.Where(b => b.State == BlockState.Waiting).OrderBy(b => b.AlarmAt).ThenBy(b => b.Start);

        private IEnumerable<SystemBlock> Strict => Blocks.Where(b => b.Level == SystemLevel.Strict);
        public int Done => Strict.Count(b => b.State == BlockState.Done);
        public int Skipped => Strict.Count(b => b.State == BlockState.Skipped);
        public int Missed => Strict.Count(b => b.State == BlockState.Missed);
        public int Total => Strict.Count();

        /// <summary>Done out of everything that is already decided (done, skipped or missed). 100 before anything is.</summary>
        public int Score => Done + Skipped + Missed == 0 ? 100 : (int)Math.Round(Done * 100.0 / (Done + Skipped + Missed));
    }

    /// <summary>
    /// The daily system: builds each day from the timetable, travel, timed tasks, routines and prayers,
    /// and remembers what you did with every block.
    /// </summary>
    public static class DaySystem
    {
        public const int MaxSnoozes = 2;
        public const int SnoozeMinutes = 10;
        public const int MinReasonLength = 10;
        private const int LastMinute = 24 * 60 - 1;
        /// <summary>Record status of a task that was moved to the next day at night shutdown.</summary>
        public const string MovedStatus = "Moved";
        public const string MovedDetail = "Moved to tomorrow";

        /// <summary>Setting that holds the level of one group: Class, Travel, Prayer or Task.</summary>
        public static string LevelKey(string group) => "sys.level." + group;

        public static async Task<SystemDay> BuildAsync(AppDbContext db, DateTime date, DateTime now)
        {
            var day = date.Date;
            var settings = await db.AppSettings.AsNoTracking().ToDictionaryAsync(s => s.Key, s => s.Value);
            string Level(string group) => settings.TryGetValue(LevelKey(group), out var v) ? v : SystemLevel.Strict;

            var result = new SystemDay { Date = day };

            // 1) classes, travel, planned blocks and timed tasks
            foreach (var item in (await TimelineService.BuildAsync(db, day)).Items.Where(i => !i.IsCancelled))
                result.Blocks.Add(new SystemBlock
                {
                    Kind = item.Kind, Id = item.Id, Title = item.Title, Detail = item.Detail, Start = item.Start, End = item.End,
                    Area = item.Kind switch { "Class" => "University", "Travel" => "Travel", "StudyTask" => "Study", "ProjectTask" or "JobTask" => "Work", _ => "Life" },
                    Level = Level(item.Kind switch { "Class" => "Class", "Travel" => "Travel", _ => "Task" }),
                    State = item.IsDone ? BlockState.Done : BlockState.Waiting,
                });

            // 2) routines
            foreach (var r in (await db.Routines.AsNoTracking().ToListAsync()).Where(r => r.Level != SystemLevel.Off && TimelineService.OnWeekday(r.DaysMask, day)))
                result.Blocks.Add(new SystemBlock
                {
                    Kind = "Routine", Id = r.Id, Title = r.Title, Detail = "Routine", Area = r.Area, Level = r.Level,
                    Start = r.StartMinutes, End = r.StartMinutes + r.DurationMinutes,
                });

            // 3) the five prayers
            if (await Features.PrayersOnAsync(db))
            {
                var next = day.AddDays(1);
                var entry = await db.SpiritualEntries.AsNoTracking().FirstOrDefaultAsync(e => e.Date >= day && e.Date < next);
                for (int i = 0; i < SpiritualEntry.PrayerNames.Length; i++)
                {
                    var name = SpiritualEntry.PrayerNames[i];
                    int start = PrayerSchedule.Start(settings, i);
                    result.Blocks.Add(new SystemBlock
                    {
                        Kind = "Prayer", Slot = name, Title = name + " prayer", Detail = "Prayer", Area = "Prayer", Level = Level("Prayer"),
                        Start = start, End = start + PrayerSchedule.Minutes,
                        State = entry != null && entry.Prayers[i] ? BlockState.Done : BlockState.Waiting,
                    });
                }
            }

            // 4) the day's must-do things
            var mits = await db.PlanItems.AsNoTracking().Where(p => p.Date == day && p.IsMit).ToListAsync();
            foreach (var b in result.Blocks)
                b.IsMustDo = mits.Any(m => (b.Kind == "Plan" && m.Id == b.Id) || (m.SourceKind == b.Kind && m.SourceId == b.Id));

            // 5) what was already done with them
            var records = await db.BlockRecords.AsNoTracking().Where(r => r.Date == day).ToListAsync();
            foreach (var b in result.Blocks)
            {
                var record = records.Where(r => r.SourceKind == b.Kind && r.SourceId == b.Id && r.Slot == b.Slot)
                    .OrderByDescending(r => r.UpdatedAt).FirstOrDefault();
                if (record == null) continue;

                int length = b.End - b.Start;
                b.Start = record.StartMinutes ?? b.Start;
                b.End = b.Start + length + record.ExtraMinutes;
                b.Snoozes = record.Snoozes;
                if (b.State == BlockState.Done) continue; // ticked on the task or prayer itself

                if (record.Status == "Skipped") { b.State = BlockState.Skipped; b.Reason = record.Reason; }
                else if (record.Status == "Active") b.State = BlockState.Active;
                // A task or prayer that was unticked again is open, even if the record says done.
                else if (record.Status == "Done" && !b.HasOwnTick) b.State = BlockState.Done;
            }

            // Things moved away at night shutdown still count as not finished on this day.
            var moved = records.Where(r => r.Status == MovedStatus
                && !result.Blocks.Any(b => b.Kind == r.SourceKind && b.Id == r.SourceId && b.Slot == r.Slot)).ToList();
            foreach (var r in moved)
                result.Blocks.Add(new SystemBlock
                {
                    Kind = r.SourceKind, Id = r.SourceId, Slot = r.Slot, Title = r.Title, Detail = MovedDetail, IsMustDo = r.IsMustDo,
                    Start = r.StartMinutes ?? 0, End = (r.StartMinutes ?? 0) + 30, State = BlockState.Missed,
                });

            // 6) missed, and when the alarms should ring
            int minuteNow = day < now.Date ? int.MaxValue : day > now.Date ? -1 : (int)now.TimeOfDay.TotalMinutes;
            foreach (var b in result.Blocks) b.AlarmAt = QuietUntil(result.Blocks, b);
            // A block whose alarm had to wait still gets its full time after it rings.
            foreach (var b in result.Blocks)
                if (b.State == BlockState.Waiting && Math.Max(b.End, b.AlarmAt + (b.End - b.Start)) <= minuteNow) b.State = BlockState.Missed;

            var sorted = result.Blocks.OrderBy(b => b.Start).ThenBy(b => b.End).ToList();
            result.Blocks.Clear();
            result.Blocks.AddRange(sorted);
            return result;
        }

        /// <summary>Other alarms stay silent during a class or a prayer. A class always rings on time.</summary>
        private static int QuietUntil(List<SystemBlock> all, SystemBlock block)
        {
            int at = block.Start;
            if (block.Kind == "Class") return at;
            while (true)
            {
                var busy = all.FirstOrDefault(o => o != block && o.State != BlockState.Skipped
                    && (o.Kind == "Class" || (o.Kind == "Prayer" && block.Kind != "Prayer"))
                    && o.Start <= at && at < o.End);
                if (busy == null) return at;
                at = busy.End;
            }
        }

        /// <summary>
        /// Days in a row with at least one block done and no must-do skipped.
        /// A today with nothing done yet does not break the streak.
        /// </summary>
        public static async Task<int> StreakAsync(AppDbContext db, DateTime today)
        {
            today = today.Date;
            var from = today.AddDays(-730);
            var next = today.AddDays(1);
            var days = (await db.BlockRecords.AsNoTracking().Where(r => r.Date >= from && r.Date < next)
                    .Select(r => new { r.Date, r.Status, r.IsMustDo }).ToListAsync())
                .GroupBy(r => r.Date.Date)
                .ToDictionary(g => g.Key, g => (Done: g.Any(r => r.Status == "Done"), Broke: g.Any(r => r.Status == "Skipped" && r.IsMustDo)));

            int streak = 0;
            for (var d = today; d >= from; d = d.AddDays(-1))
            {
                days.TryGetValue(d, out var info);
                if (info.Broke) break;
                if (info.Done) streak++;
                else if (d != today) break;
            }
            return streak;
        }

        // ── actions ──────────────────────────────────────────────────────

        /// <summary>Starts a block. Only one block is active at a time.</summary>
        public static async Task StartAsync(AppDbContext db, DateTime date, SystemBlock block)
        {
            var day = date.Date;
            foreach (var other in await db.BlockRecords.Where(r => r.Date == day && r.Status == "Active").ToListAsync())
            {
                other.Status = "Waiting";
                other.UpdatedAt = DateTime.Now;
            }
            var record = await RecordAsync(db, day, block);
            record.Status = "Active";
            record.Reason = null;
            await db.SaveChangesAsync();
        }

        /// <summary>
        /// Records a block as done. A prayer is also ticked on the Spiritual page.
        /// Tasks must be ticked by the caller first (see SystemActions in the app).
        /// </summary>
        public static async Task DoneAsync(AppDbContext db, DateTime date, SystemBlock block)
        {
            var day = date.Date;
            if (block.Kind == "Prayer") await TickPrayerAsync(db, day, block.Slot);
            var record = await RecordAsync(db, day, block);
            record.Status = "Done";
            record.Reason = null;
            await db.SaveChangesAsync();
        }

        /// <summary>Skipping needs a real reason. Returns false when it is too short or the block is already done.</summary>
        public static async Task<bool> SkipAsync(AppDbContext db, DateTime date, SystemBlock block, string reason)
        {
            reason = (reason ?? "").Trim();
            if (reason.Length < MinReasonLength || block.State == BlockState.Done) return false;
            var record = await RecordAsync(db, date.Date, block);
            record.Status = "Skipped";
            record.Reason = reason.Length > 500 ? reason[..500] : reason;
            await db.SaveChangesAsync();
            return true;
        }

        /// <summary>Rings again in 10 minutes. Returns the new time, or null when no snooze is left.</summary>
        public static async Task<int?> SnoozeAsync(AppDbContext db, DateTime date, SystemBlock block, DateTime now)
        {
            var record = await RecordAsync(db, date.Date, block);
            if (block.Level == SystemLevel.Strict && record.Snoozes >= MaxSnoozes) return null;
            int from = Math.Max(block.AlarmAt, date.Date == now.Date ? (int)now.TimeOfDay.TotalMinutes : 0);
            record.Snoozes++;
            record.Status = "Waiting";
            record.StartMinutes = Math.Min(from + SnoozeMinutes, LastMinute);
            await db.SaveChangesAsync();
            return record.StartMinutes;
        }

        /// <summary>Moves a block to another time of the same day; it will ring again.</summary>
        public static async Task MoveAsync(AppDbContext db, DateTime date, SystemBlock block, int startMinutes)
        {
            var record = await RecordAsync(db, date.Date, block);
            record.Status = "Waiting";
            record.StartMinutes = Math.Clamp(startMinutes, 0, LastMinute);
            record.ExtraMinutes = 0;
            await db.SaveChangesAsync();
        }

        /// <summary>"I need more time."</summary>
        public static async Task ExtendAsync(AppDbContext db, DateTime date, SystemBlock block, int minutes)
        {
            var record = await RecordAsync(db, date.Date, block);
            record.ExtraMinutes += Math.Max(0, minutes);
            await db.SaveChangesAsync();
        }

        /// <summary>The record of this block on this day, made when needed. The caller saves.</summary>
        private static async Task<BlockRecord> RecordAsync(AppDbContext db, DateTime day, SystemBlock block)
        {
            var record = await db.BlockRecords
                .Where(r => r.Date == day && r.SourceKind == block.Kind && r.SourceId == block.Id && r.Slot == block.Slot)
                .OrderByDescending(r => r.UpdatedAt).FirstOrDefaultAsync();
            if (record == null)
            {
                record = new BlockRecord { Date = day, SourceKind = block.Kind, SourceId = block.Id, Slot = block.Slot };
                db.BlockRecords.Add(record);
            }
            record.Title = block.Title.Length > 200 ? block.Title[..200] : block.Title;
            record.IsMustDo = block.IsMustDo;
            record.UpdatedAt = DateTime.Now;
            return record;
        }

        private static async Task TickPrayerAsync(AppDbContext db, DateTime day, string name)
        {
            var next = day.AddDays(1);
            var entry = await db.SpiritualEntries.FirstOrDefaultAsync(e => e.Date >= day && e.Date < next);
            if (entry == null)
            {
                entry = new SpiritualEntry { Date = day };
                db.SpiritualEntries.Add(entry);
            }
            switch (name)
            {
                case "Fajr": entry.Fajr = true; break;
                case "Dhuhr": entry.Dhuhr = true; break;
                case "Asr": entry.Asr = true; break;
                case "Maghrib": entry.Maghrib = true; break;
                case "Isha": entry.Isha = true; break;
            }
            entry.PrayersDone = entry.Prayers.Count(p => p);
        }
    }
}

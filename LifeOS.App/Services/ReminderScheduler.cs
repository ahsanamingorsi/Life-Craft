using LifeOS.MVC.Data;
using LifeOS.MVC.Services;

namespace LifeOS.App.Services
{
    /// <summary>A notification that must appear at a set time, even when the app is closed.</summary>
    public record ScheduledReminder(string Id, DateTime At, string Title, string Body);

    /// <summary>Hands reminders to the operating system.</summary>
    public interface IBackgroundReminders
    {
        /// <summary>Forgets everything scheduled before and schedules these instead.</summary>
        void ReplaceAll(IReadOnlyList<ScheduledReminder> reminders);
    }

    public sealed class NullBackgroundReminders : IBackgroundReminders
    {
        public void ReplaceAll(IReadOnlyList<ScheduledReminder> reminders) { }
    }

    /// <summary>
    /// Builds the class, travel and task reminders of the coming days and keeps the system's list up to date.
    /// Runs after every change and again from the reminder timer.
    /// </summary>
    public sealed class ReminderScheduler
    {
        /// <summary>How far ahead reminders are scheduled. Opening the app moves the window forward.</summary>
        private const int DaysAhead = 14;
        private const int MaxReminders = 150;

        private readonly IServiceScopeFactory _scopes;
        private readonly IBackgroundReminders _system;
        private readonly IStrictAlarms _alarms;
        private readonly SemaphoreSlim _one = new(1, 1);
        private string? _last;
        private string? _lastAlarms;

        public ReminderScheduler(IServiceScopeFactory scopes, IBackgroundReminders system, IStrictAlarms alarms, AppUi ui)
        {
            _scopes = scopes;
            _system = system;
            _alarms = alarms;
            ui.DataChanged += () => _ = RefreshAsync();
        }

        public async Task RefreshAsync()
        {
            await _one.WaitAsync();
            try
            {
                List<ScheduledReminder> list;
                List<StrictAlarm> alarms = new();
                using (var scope = _scopes.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    list = await BuildAsync(db, DateTime.Now);
                    if (_alarms.Supported) alarms = await StrictAlarmPlan.BuildAsync(db, DateTime.Now);
                }

                if (_alarms.Supported)
                {
                    var wanted = string.Join("\n", alarms.Select(a => $"{a.Key}|{a.At.Ticks}|{a.Title}|{a.Detail}"));
                    if (wanted != _lastAlarms)
                    {
                        await Task.Run(() => _alarms.ReplaceAll(alarms));
                        _lastAlarms = wanted;
                    }
                }

                var signature = string.Join("\n", list.Select(r => $"{r.Id}|{r.At.Ticks}|{r.Title}|{r.Body}"));
                if (signature == _last) return;
                await Task.Run(() => _system.ReplaceAll(list));
                _last = signature;
            }
            catch
            {
                // A reminder problem must never crash the app.
            }
            finally { _one.Release(); }
        }

        public static async Task<List<ScheduledReminder>> BuildAsync(AppDbContext db, DateTime now)
        {
            var s = await SettingsStore.AllAsync(db);
            bool On(string key, bool fallback = true) => (s.TryGetValue(key, out var v) ? v : fallback ? "1" : "0") == "1";
            var result = new List<ScheduledReminder>();
            if (!On(ReminderKeys.Master, false)) return result;
            int lead = s.TryGetValue(ReminderKeys.Lead, out var text) && int.TryParse(text, out var n) ? Math.Clamp(n, 0, 120) : ReminderKeys.DefaultLead;

            foreach (var day in await TimelineService.BuildRangeAsync(db, now.Date, DaysAhead))
                foreach (var item in day.Open)
                {
                    var key = item.Kind switch { "Class" => ReminderKeys.ClassOn, "Travel" => ReminderKeys.TravelOn, _ => ReminderKeys.BlockOn };
                    if (!On(key)) continue;
                    var at = day.Date.AddMinutes(item.Start - lead);
                    if (at <= now.AddSeconds(5)) continue;

                    string soon = lead == 0 ? "now" : $"in {TimeText.Duration(lead)}";
                    string title = item.Kind switch { "Class" => $"Class {soon}", "Travel" => $"Time to leave {soon}", _ => $"Starting {soon}" };
                    string body = $"{item.Title} · {TimeText.Of(item.Start)}";
                    if (item.Kind == "Class" && item.Detail.Length > 0) body += " · " + item.Detail;
                    result.Add(new ScheduledReminder($"{day.Date:yyyyMMdd}-{item.Key}", at, title, body));
                }

            return result.OrderBy(r => r.At).Take(MaxReminders).ToList();
        }
    }
}

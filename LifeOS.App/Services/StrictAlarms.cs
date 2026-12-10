using LifeOS.MVC.Data;
using LifeOS.MVC.Models;
using LifeOS.MVC.Services;

namespace LifeOS.App.Services
{
    /// <summary>One full-screen alarm of the daily system.</summary>
    /// <param name="Key">The block it belongs to (<see cref="SystemBlock.Key"/>), or <see cref="TestKey"/>.</param>
    public record StrictAlarm(DateTime At, string Key, string Title, string Detail)
    {
        public const string TestKey = "test";
    }

    /// <summary>The phone's permissions an alarm needs to be hard to miss.</summary>
    public record AlarmAccess(bool Notifications, bool FullScreen, bool OnTop, bool Battery);

    public enum AlarmPermission { Notifications, FullScreen, OnTop, Battery }

    /// <summary>Full-screen alarms, on the phone and on the PC.</summary>
    public interface IStrictAlarms
    {
        bool Supported { get; }
        /// <summary>The device needs the user to allow things first (the phone does).</summary>
        bool HasPermissions { get; }
        AlarmAccess Access { get; }
        /// <summary>Opens the phone's own page where the user can allow it.</summary>
        void Open(AlarmPermission permission);
        /// <summary>Forgets every alarm set before and sets these instead.</summary>
        void ReplaceAll(IReadOnlyList<StrictAlarm> alarms);
        /// <summary>Rings a harmless test alarm after a few seconds.</summary>
        void Test(int seconds);
    }

    public sealed class NoStrictAlarms : IStrictAlarms
    {
        public bool Supported => false;
        public bool HasPermissions => false;
        public AlarmAccess Access => new(false, false, false, false);
        public void Open(AlarmPermission permission) { }
        public void ReplaceAll(IReadOnlyList<StrictAlarm> alarms) { }
        public void Test(int seconds) { }
    }

    /// <summary>Which alarms the coming days need.</summary>
    public static class StrictAlarmPlan
    {
        /// <summary>"1" = the user switched strict alarms on, on this device.</summary>
        public const string EnabledKey = "sys.alarms";

        /// <summary>Opening the app moves this window forward.</summary>
        private const int DaysAhead = 7;
        private const int Max = 100;

        public static async Task<bool> IsOnAsync(AppDbContext db) => await SettingsStore.GetAsync(db, EnabledKey, "0") == "1";

        public static async Task<List<StrictAlarm>> BuildAsync(AppDbContext db, DateTime now)
        {
            var list = new List<StrictAlarm>();
            if (!await IsOnAsync(db)) return list;

            for (int i = 0; i < DaysAhead && list.Count < Max; i++)
            {
                var day = await DaySystem.BuildAsync(db, now.Date.AddDays(i), now);
                foreach (var b in day.Blocks.Where(b => b.State == BlockState.Waiting && b.Level == SystemLevel.Strict))
                {
                    var at = day.Date.AddMinutes(b.AlarmAt);
                    if (at <= now) continue;
                    var detail = TimeText.Range(b.Start, b.End) + (b.Detail.Length > 0 ? " · " + b.Detail : "");
                    list.Add(new StrictAlarm(at, b.Key, b.Title, detail));
                }
            }
            return list.OrderBy(a => a.At).Take(Max).ToList();
        }
    }
}

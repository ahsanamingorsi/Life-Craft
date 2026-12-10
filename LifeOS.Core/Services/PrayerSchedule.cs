using LifeOS.MVC.Models;

namespace LifeOS.MVC.Services
{
    /// <summary>The prayer times the user typed in Settings, with their defaults.</summary>
    public static class PrayerSchedule
    {
        public static readonly string[] Defaults = { "05:00", "12:30", "15:45", "18:00", "19:45" };

        /// <summary>Minutes a prayer takes in the day plan.</summary>
        public const int Minutes = 20;

        public static string SettingKey(string name) => "time.prayer." + name;

        /// <summary>Start of the prayer number <paramref name="index"/>, in minutes since midnight.</summary>
        public static int Start(IReadOnlyDictionary<string, string> settings, int index)
        {
            var text = settings.TryGetValue(SettingKey(SpiritualEntry.PrayerNames[index]), out var v) ? v : Defaults[index];
            if (!TimeSpan.TryParse(text, out var time)) time = TimeSpan.Parse(Defaults[index]);
            return (int)time.TotalMinutes;
        }
    }
}

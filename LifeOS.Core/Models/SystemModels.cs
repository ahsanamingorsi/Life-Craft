using System.ComponentModel.DataAnnotations;

namespace LifeOS.MVC.Models
{
    /// <summary>How hard the daily system pushes for one thing.</summary>
    public static class SystemLevel
    {
        /// <summary>Full-screen alarm, limited snooze, skipping needs a reason. Counts in the day score.</summary>
        public const string Strict = "Strict";
        /// <summary>A normal notification only. Does not count in the day score.</summary>
        public const string Soft = "Soft";
        /// <summary>No reminder at all.</summary>
        public const string Off = "Off";
    }

    /// <summary>A rule of the daily system: something that repeats at the same time, for example "Gym" or "Wake up".</summary>
    public class Routine
    {
        public int Id { get; set; }

        [Required, MaxLength(150)]
        public string Title { get; set; } = "";

        /// <summary>Health | Study | Work | Life</summary>
        [MaxLength(20)]
        public string Area { get; set; } = "Life";

        /// <summary>Minutes since midnight.</summary>
        public int StartMinutes { get; set; } = 9 * 60;

        [Range(1, 1440)]
        public int DurationMinutes { get; set; } = 30;

        /// <summary>Weekdays as bit flags, same as tasks: Monday = 1 ... Sunday = 64 (127 = every day).</summary>
        [Range(1, 127)]
        public int DaysMask { get; set; } = 127;

        /// <summary>See <see cref="SystemLevel"/>.</summary>
        [MaxLength(10)]
        public string Level { get; set; } = SystemLevel.Strict;

        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }

    /// <summary>What happened to one block of one day: started, done, skipped, snoozed or moved.</summary>
    public class BlockRecord
    {
        public int Id { get; set; }
        public DateTime Date { get; set; } = DateTime.Today;

        /// <summary>Class | Travel | Plan | Task | ProjectTask | StudyTask | JobTask | Routine | Prayer</summary>
        [MaxLength(20)]
        public string SourceKind { get; set; } = "";
        public int? SourceId { get; set; }

        /// <summary>For a prayer: its name. Empty for everything else.</summary>
        [MaxLength(20)]
        public string Slot { get; set; } = "";

        /// <summary>The name at that time, so reports still read well after the source is deleted.</summary>
        [MaxLength(200)]
        public string Title { get; set; } = "";

        /// <summary>Waiting | Active | Done | Skipped</summary>
        [MaxLength(10)]
        public string Status { get; set; } = "Waiting";

        /// <summary>Why it was skipped.</summary>
        [MaxLength(500)]
        public string? Reason { get; set; }

        public int Snoozes { get; set; }

        /// <summary>New start time for this day only, after a snooze or a move.</summary>
        public int? StartMinutes { get; set; }

        /// <summary>Extra time added at a check-in.</summary>
        public int ExtraMinutes { get; set; }

        /// <summary>It was one of the day's 3 must-do things.</summary>
        public bool IsMustDo { get; set; }

        public DateTime UpdatedAt { get; set; } = DateTime.Now;
    }
}

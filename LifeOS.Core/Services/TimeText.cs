namespace LifeOS.MVC.Services
{
    /// <summary>Times of day are stored as minutes since midnight.</summary>
    public static class TimeText
    {
        public static string Of(int minutes) => DateTime.Today.AddMinutes(minutes).ToString("h:mm tt");

        /// <summary>"8:30 AM – 10:00 AM", or null when there is no time.</summary>
        public static string? Range(int? start, int? end) =>
            start == null ? null : end == null ? Of(start.Value) : $"{Of(start.Value)} – {Of(end.Value)}";

        /// <summary>"1 h 30 min"</summary>
        public static string Duration(int minutes) =>
            minutes < 60 ? $"{minutes} min" : minutes % 60 == 0 ? $"{minutes / 60} h" : $"{minutes / 60} h {minutes % 60} min";

        /// <summary>The rule for an optional task time: both or neither, end after start, and a date to sit on.</summary>
        public static string? Validate(int? start, int? end, DateTime? date)
        {
            if (start == null && end == null) return null;
            if (start == null || end == null) return "Enter both a start time and an end time, or leave both empty.";
            if (end <= start) return "End time must be after start time.";
            if (date == null) return "Choose a date for a task that has a time.";
            return null;
        }
    }
}

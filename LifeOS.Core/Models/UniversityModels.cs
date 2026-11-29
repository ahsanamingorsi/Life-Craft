using System.ComponentModel.DataAnnotations;

namespace LifeOS.MVC.Models
{
    /// <summary>A university term. Classes only appear between its start and end dates.</summary>
    public class Semester
    {
        public int Id { get; set; }

        [Required, MaxLength(100)]
        public string Name { get; set; } = "";

        public DateTime StartDate { get; set; } = DateTime.Today;
        public DateTime EndDate { get; set; } = DateTime.Today.AddMonths(4);
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public ICollection<ClassSlot> Classes { get; set; } = new List<ClassSlot>();
    }

    /// <summary>A weekly class: the same time on one or more weekdays.</summary>
    public class ClassSlot
    {
        public int Id { get; set; }

        public int SemesterId { get; set; }
        public Semester? Semester { get; set; }

        [Required, MaxLength(150)]
        public string Title { get; set; } = "";

        /// <summary>Lecture | Lab | Tutorial</summary>
        [MaxLength(20)]
        public string ClassType { get; set; } = "Lecture";

        /// <summary>Weekdays as bit flags, same as tasks: Monday = 1 ... Sunday = 64.</summary>
        [Range(1, 127)]
        public int DaysMask { get; set; } = 1;

        /// <summary>Minutes since midnight.</summary>
        public int StartMinutes { get; set; } = 8 * 60 + 30;
        public int EndMinutes { get; set; } = 10 * 60;

        [MaxLength(50)]
        public string? Room { get; set; }

        [MaxLength(100)]
        public string? Teacher { get; set; }

        /// <summary>The matching subject on the Studies page (optional).</summary>
        public int? StudySubjectId { get; set; }
        public StudySubject? StudySubject { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public ICollection<ClassOff> Offs { get; set; } = new List<ClassOff>();
    }

    /// <summary>A day without class: one cancelled class, or a holiday (no class chosen).</summary>
    public class ClassOff
    {
        public int Id { get; set; }
        public DateTime Date { get; set; } = DateTime.Today;

        /// <summary>Null = holiday: every class on that day is off.</summary>
        public int? ClassSlotId { get; set; }
        public ClassSlot? ClassSlot { get; set; }

        [MaxLength(200)]
        public string? Note { get; set; }
    }

    /// <summary>A regular journey, for example "Home to university".</summary>
    public class TravelBlock
    {
        public int Id { get; set; }

        [Required, MaxLength(150)]
        public string Title { get; set; } = "";

        [Range(1, 127)]
        public int DaysMask { get; set; } = 31;

        public int StartMinutes { get; set; } = 7 * 60 + 30;
        public int EndMinutes { get; set; } = 8 * 60 + 15;

        /// <summary>Show it only on days that have at least one class (skips holidays).</summary>
        public bool OnlyOnClassDays { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}

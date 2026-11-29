using System.ComponentModel.DataAnnotations;

namespace LifeOS.MVC.Models
{
    /// <summary>A job you work on (full-time, freelance, a client ...). You create it yourself.</summary>
    public class Job
    {
        public int Id { get; set; }

        [Required, MaxLength(150)]
        public string Name { get; set; } = "";

        [MaxLength(150)]
        public string? Company { get; set; }

        [MaxLength(150)]
        public string? Role { get; set; }

        [MaxLength(20)]
        public string Status { get; set; } = "Active"; // Active | Paused | Ended

        /// <summary>Hours you plan per week; 0 = no weekly target (used by the productivity score).</summary>
        [Range(0, 168)]
        public double WeeklyTargetHours { get; set; }

        [MaxLength(1000)]
        public string? Notes { get; set; }

        public double HoursLogged { get; set; }

        [Range(0, 100)]
        public int ProgressPercent { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public ICollection<JobTask> Tasks { get; set; } = new List<JobTask>();
        public ICollection<JobLog> Logs { get; set; } = new List<JobLog>();
    }

    /// <summary>Something to do for a job ("build the new product", "send the report").</summary>
    public class JobTask
    {
        public int Id { get; set; }
        public int JobId { get; set; }

        [Required, MaxLength(200)]
        public string Title { get; set; } = "";

        [MaxLength(1000)]
        public string? Notes { get; set; }

        public DateTime? DueDate { get; set; }
        /// <summary>Time of day (optional): minutes since midnight.</summary>
        public int? StartMinutes { get; set; }
        public int? EndMinutes { get; set; }
        /// <summary>A task you do while travelling.</summary>
        public bool IsTravelTask { get; set; }
        public bool IsCompleted { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime? CompletedAt { get; set; }

        public Job? Job { get; set; }
    }

    /// <summary>Hours worked for a job (from the focus timer or added by hand).</summary>
    public class JobLog
    {
        public int Id { get; set; }
        public int JobId { get; set; }
        public DateTime LogDate { get; set; } = DateTime.Today;
        public double Hours { get; set; }

        [MaxLength(300)]
        public string? Note { get; set; }

        public DateTime LoggedAt { get; set; } = DateTime.Now;

        public Job? Job { get; set; }
    }
}

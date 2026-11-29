using LifeOS.MVC.Data;
using LifeOS.MVC.Models;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.App.Services
{
    /// <summary>Keeps a job's hours and progress in step with its logs and tasks.</summary>
    public static class JobProgress
    {
        public static async Task RecalculateAsync(AppDbContext db, int jobId)
        {
            var job = await db.Jobs.FindAsync(jobId);
            if (job == null) return;
            job.HoursLogged = await db.JobLogs.Where(l => l.JobId == jobId).SumAsync(l => (double?)l.Hours) ?? 0;
            var done = await db.JobTasks.Where(t => t.JobId == jobId).Select(t => t.IsCompleted).ToListAsync();
            job.ProgressPercent = done.Count == 0 ? 0 : (int)Math.Round(done.Count(d => d) * 100.0 / done.Count);
            await db.SaveChangesAsync();
        }
    }

    /// <summary>Job tasks, so they can sit next to normal tasks on Tasks, My day and the Dashboard.</summary>
    public static class JobTaskItems
    {
        public static async Task<List<JobTask>> LoadAllAsync(AppDbContext db) =>
            await db.JobTasks.AsNoTracking().Include(t => t.Job).Where(t => t.Job!.Status != "Ended").ToListAsync();

        public static async Task<(bool Done, string Title)?> ToggleAsync(AppDbContext db, int jobTaskId)
        {
            var task = await db.JobTasks.FindAsync(jobTaskId);
            if (task == null) return null;
            task.IsCompleted = !task.IsCompleted;
            task.CompletedAt = task.IsCompleted ? DateTime.Now : null;
            await db.SaveChangesAsync();
            await JobProgress.RecalculateAsync(db, task.JobId);
            return (task.IsCompleted, task.Title);
        }

        public static async Task DeleteAsync(AppDbContext db, int jobTaskId)
        {
            var task = await db.JobTasks.FindAsync(jobTaskId);
            if (task == null) return;
            int jobId = task.JobId;
            db.JobTasks.Remove(task);
            await db.SaveChangesAsync();
            await JobProgress.RecalculateAsync(db, jobId);
        }
    }

    /// <summary>
    /// Study tasks and job tasks appear in task lists with a negative id (so they never clash with real task ids):
    /// study task = -id, job task = -(100000000 + id).
    /// </summary>
    public static class MixedTasks
    {
        public const int JobBase = 100_000_000;

        public static int ForJobTask(int jobTaskId) => -(JobBase + jobTaskId);
        public static bool IsJob(int mixedId) => mixedId <= -JobBase;
        public static int RealId(int mixedId) => IsJob(mixedId) ? -mixedId - JobBase : -mixedId;

        public static Task<(bool Done, string Title)?> ToggleAsync(AppDbContext db, int mixedId) =>
            IsJob(mixedId) ? JobTaskItems.ToggleAsync(db, RealId(mixedId)) : StudyTaskItems.ToggleAsync(db, RealId(mixedId));

        public static Task DeleteAsync(AppDbContext db, int mixedId) =>
            IsJob(mixedId) ? JobTaskItems.DeleteAsync(db, RealId(mixedId)) : StudyTaskItems.DeleteAsync(db, RealId(mixedId));
    }
}

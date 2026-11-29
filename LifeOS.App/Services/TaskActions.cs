using LifeOS.MVC.Data;
using LifeOS.MVC.Services;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.App.Services
{
    /// <summary>The saved time of any kind of task, so a plan item can start with it.</summary>
    public static class TaskTimes
    {
        public static async Task<(int? Start, int? End)> OfAsync(AppDbContext db, string kind, int id)
        {
            var q = kind switch
            {
                "Task" => db.PersonalTasks.Where(t => t.Id == id).Select(t => new { t.StartMinutes, t.EndMinutes }),
                "ProjectTask" => db.ProjectTasks.Where(t => t.Id == id).Select(t => new { t.StartMinutes, t.EndMinutes }),
                "StudyTask" => db.StudyTasks.Where(t => t.Id == id).Select(t => new { t.StartMinutes, t.EndMinutes }),
                "JobTask" => db.JobTasks.Where(t => t.Id == id).Select(t => new { t.StartMinutes, t.EndMinutes }),
                _ => null,
            };
            var row = q == null ? null : await q.FirstOrDefaultAsync();
            return (row?.StartMinutes, row?.EndMinutes);
        }
    }

    /// <summary>Ticks any kind of task (or a plan item) from a timeline or travel list, and opens its editor.</summary>
    public static class TaskActions
    {
        /// <summary>Returns the new state, or null when it cannot be ticked for that day.</summary>
        public static async Task<bool?> ToggleAsync(IServiceProvider sp, string kind, int id, DateTime day)
        {
            var db = sp.GetRequiredService<AppDbContext>();
            switch (kind)
            {
                case "Plan":
                    return await PlanService.ToggleAsync(sp, id);
                case "Task":
                    var title = await db.PersonalTasks.Where(t => t.Id == id).Select(t => t.Title).FirstOrDefaultAsync();
                    var state = await sp.GetRequiredService<TaskService>().ToggleAsync(id, day);
                    if (state != null)
                    {
                        string action = state.Value ? "Completed" : "Reopened";
                        await sp.GetRequiredService<ProductivityService>().LogActivityAsync("PersonalTask", id, action, $"Task '{title}' {action.ToLower()}");
                    }
                    return state;
                case "ProjectTask":
                    var pt = await db.ProjectTasks.FindAsync(id);
                    if (pt == null) return null;
                    pt.IsCompleted = !pt.IsCompleted;
                    pt.Status = pt.IsCompleted ? "Done" : "Todo";
                    pt.CompletedAt = pt.IsCompleted ? DateTime.Now : null;
                    await db.SaveChangesAsync();
                    await ProjectProgress.RecalculateAsync(db, pt.ProjectId);
                    return pt.IsCompleted;
                case "StudyTask":
                    return (await StudyTaskItems.ToggleAsync(db, id))?.Done;
                case "JobTask":
                    return (await JobTaskItems.ToggleAsync(db, id))?.Done;
                default:
                    return null;
            }
        }

        public static void Edit(AppUi ui, string kind, int id, DateTime day)
        {
            switch (kind)
            {
                case "Class": ui.Open("class", id); break;
                case "Travel": ui.Open("travel", id); break;
                case "Plan": ui.Open("plan-item", id, day.Year * 10000 + day.Month * 100 + day.Day); break;
                case "Task": ui.Open("task", id); break;
                case "ProjectTask": ui.Open("project-task-edit", id); break;
                case "StudyTask": ui.Open("study-task-edit", id); break;
                case "JobTask": ui.Open("job-task-edit", id); break;
            }
        }
    }
}

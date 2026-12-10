using LifeOS.MVC.Data;
using LifeOS.MVC.Services;

namespace LifeOS.App.Services
{
    /// <summary>Daily system actions that need more than <see cref="DaySystem"/> itself.</summary>
    public static class SystemActions
    {
        /// <summary>"Done": ticks the real task too, so every page agrees.</summary>
        public static async Task DoneAsync(IServiceProvider sp, DateTime day, SystemBlock block)
        {
            // Prayers are ticked by DaySystem; classes, travel and routines have nothing else to tick.
            if (block.HasOwnTick && block.Kind != "Prayer" && block.State != BlockState.Done && block.Id is int id)
                await TaskActions.ToggleAsync(sp, block.Kind, id, day);

            await DaySystem.DoneAsync(sp.GetRequiredService<AppDbContext>(), day, block);
        }

        /// <summary>
        /// "Start now". A block that is early or already over moves to this minute (same length),
        /// so its countdown is right.
        /// </summary>
        public static async Task StartNowAsync(IServiceProvider sp, DateTime day, SystemBlock block)
        {
            var db = sp.GetRequiredService<AppDbContext>();
            int now = (int)DateTime.Now.TimeOfDay.TotalMinutes;
            if (now < block.Start || now >= block.End) await DaySystem.MoveAsync(db, day, block, now);
            await DaySystem.StartAsync(db, day, block);
        }
    }

    /// <summary>The colour of each part of life, defined in css/system.css.</summary>
    public static class SystemColors
    {
        public static string Of(string area) => area switch
        {
            "University" or "Study" => "var(--sy-uni)",
            "Prayer" => "var(--sy-soul)",
            "Work" => "var(--sy-work)",
            "Travel" => "var(--sy-travel)",
            _ => "var(--sy-health)",
        };
    }
}

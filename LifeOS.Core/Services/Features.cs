using LifeOS.MVC.Data;
using Microsoft.EntityFrameworkCore;

namespace LifeOS.MVC.Services
{
    /// <summary>Optional parts of Life Craft that the user can switch off. Saved per device.</summary>
    public static class Features
    {
        public const string PrayersKey = "mod.prayers";

        /// <summary>Prayer tracking is on unless the user switched it off.</summary>
        public static async Task<bool> PrayersOnAsync(AppDbContext db) =>
            await db.AppSettings.AsNoTracking().Where(s => s.Key == PrayersKey).Select(s => s.Value).FirstOrDefaultAsync() != "0";
    }
}

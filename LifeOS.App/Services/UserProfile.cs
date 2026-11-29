using LifeOS.MVC.Data;

namespace LifeOS.App.Services
{
    /// <summary>The name the user typed on first start. It stays on this device only (settings are not synced).</summary>
    public static class UserProfile
    {
        private const string NameKey = "user.name";
        public const int MaxLength = 40;
        /// <summary>"1" = this install may be counted once, "0" = no, missing = not asked yet.</summary>
        public const string CountKey = "stats.allow";

        public static Task<string> GetNameAsync(AppDbContext db) => SettingsStore.GetAsync(db, NameKey, "");

        public static Task SetNameAsync(AppDbContext db, string name)
        {
            name = name.Trim();
            return SettingsStore.SetAsync(db, NameKey, name.Length > MaxLength ? name[..MaxLength] : name);
        }
    }
}

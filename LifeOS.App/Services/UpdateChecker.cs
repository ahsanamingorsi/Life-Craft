using System.Text.Json;
using LifeOS.MVC.Data;

namespace LifeOS.App.Services
{
    public record AppUpdate(string Version, string Url);

    /// <summary>
    /// The Android app is installed from GitHub, so it asks there (at most once a day) whether a newer
    /// version exists. The Windows version is updated by the Microsoft Store.
    /// LIFEOS_UPDATE_URL points the check at a test server.
    /// </summary>
    public sealed class UpdateChecker : IDisposable
    {
        private const string LatestRelease = "https://api.github.com/repos/ahsanamingorsi/Life-Craft/releases/latest";
        private const string ApkName = "LifeCraft-Android.apk";
        private const string DayKey = "update.day";
        private const string VersionKey = "update.version";
        private const string UrlKey = "update.url";

        private readonly IServiceScopeFactory _scopes;
        private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(15) };
        private readonly SemaphoreSlim _one = new(1, 1);
        private System.Threading.Timer? _timer;

        public UpdateChecker(IServiceScopeFactory scopes)
        {
            _scopes = scopes;
            // GitHub refuses requests without a client name.
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("LifeCraft-App");
        }

        private static string? TestAddress => Environment.GetEnvironmentVariable("LIFEOS_UPDATE_URL") is { Length: > 0 } url ? url : null;

        public static bool Supported => OperatingSystem.IsAndroid() || TestAddress != null;

        /// <summary>The newer version, or null.</summary>
        public AppUpdate? Available { get; private set; }
        public event Action? Changed;

        public void Start()
        {
            if (Supported) _timer ??= new System.Threading.Timer(_ => _ = CheckAsync(force: false), null, TimeSpan.FromSeconds(5), TimeSpan.FromHours(6));
        }

        /// <summary>Returns false when GitHub could not be asked (offline, for example).</summary>
        public async Task<bool> CheckAsync(bool force)
        {
            if (!Supported) return false;
            await _one.WaitAsync();
            try
            {
                using var scope = _scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var today = DateTime.Today.ToString("yyyy-MM-dd");

                // What the last check found, so the button is there right after opening the app.
                Show(await SettingsStore.GetAsync(db, VersionKey, ""), await SettingsStore.GetAsync(db, UrlKey, ""));
                if (!force && await SettingsStore.GetAsync(db, DayKey, "") == today) return true;

                using var json = JsonDocument.Parse(await _http.GetStringAsync(TestAddress ?? LatestRelease));
                var version = json.RootElement.GetProperty("tag_name").GetString()?.TrimStart('v', 'V') ?? "";
                var url = json.RootElement.GetProperty("assets").EnumerateArray()
                    .Where(a => a.GetProperty("name").GetString() == ApkName)
                    .Select(a => a.GetProperty("browser_download_url").GetString())
                    .FirstOrDefault() ?? "";

                await SettingsStore.SetAsync(db, DayKey, today);
                await SettingsStore.SetAsync(db, VersionKey, version);
                await SettingsStore.SetAsync(db, UrlKey, url);
                Show(version, url);
                return true;
            }
            catch
            {
                return false;
            }
            finally { _one.Release(); }
        }

        private void Show(string version, string url)
        {
            // Only a newer version, and only a download from this project's own releases.
            bool newer = Version.TryParse(version, out var latest) && Version.TryParse(AppVersion.Text, out var mine) && latest > mine
                         && url.StartsWith(AppLinks.Releases + "/download/", StringComparison.OrdinalIgnoreCase);
            var next = newer ? new AppUpdate(version, url) : null;
            if (next == Available) return;
            Available = next;
            Changed?.Invoke();
        }

        public void Dispose() { _timer?.Dispose(); _http.Dispose(); }
    }
}

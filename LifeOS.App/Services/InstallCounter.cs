using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using LifeOS.MVC.Data;

namespace LifeOS.App.Services
{
    /// <summary>
    /// Counts this install one time, only when the user allowed it. It sends a one-way hashed device code,
    /// the platform and the app version. Without internet it simply tries again later.
    /// Debug builds and test copies never send (unless LIFEOS_COUNTER_URL points at a test server).
    /// </summary>
    public sealed class InstallCounter : IDisposable
    {
        /// <summary>The hashed code that was sent, so a restored backup on another device is counted again.</summary>
        public const string SentKey = "stats.sent";

        /// <summary>No address, no question: the app only offers the count when it can really send it.</summary>
        public static bool Configured =>
            AppLinks.Counter.Length > 0 || Environment.GetEnvironmentVariable("LIFEOS_COUNTER_URL") is { Length: > 0 };

        private readonly IServiceScopeFactory _scopes;
        private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(10) };
        private readonly SemaphoreSlim _one = new(1, 1);
        private System.Threading.Timer? _timer;
        private DateTime _lastTry = DateTime.MinValue;

        public InstallCounter(IServiceScopeFactory scopes, AppUi ui)
        {
            _scopes = scopes;
            // Right after the first-start screen is saved.
            ui.DataChanged += () => _ = TryAsync();
        }

        private static string? Address
        {
            get
            {
                var test = Environment.GetEnvironmentVariable("LIFEOS_COUNTER_URL");
                if (!string.IsNullOrWhiteSpace(test)) return test;
#if DEBUG
                return null;
#else
                if (Environment.GetEnvironmentVariable("LIFEOS_DATA_DIR") is { Length: > 0 }) return null;
                return AppLinks.Counter.Length == 0 ? null : AppLinks.Counter;
#endif
            }
        }

        public void Start() => _timer ??= new System.Threading.Timer(_ => _ = TryAsync(), null, TimeSpan.FromSeconds(15), TimeSpan.FromMinutes(30));

        private async Task TryAsync()
        {
            var address = Address;
            if (address == null || !await _one.WaitAsync(0)) return;
            try
            {
                using var scope = _scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                if (await SettingsStore.GetAsync(db, UserProfile.CountKey, "") != "1") return;

                var device = DeviceCode();
                if (device == null || await SettingsStore.GetAsync(db, SentKey, "") == device) return;
                if (DateTime.UtcNow - _lastTry < TimeSpan.FromMinutes(1)) return;
                _lastTry = DateTime.UtcNow;

                string platform = OperatingSystem.IsAndroid() ? "android" : "windows";
                using var response = await _http.PostAsJsonAsync(address.TrimEnd('/') + "/v1/install",
                    new { device, platform, version = AppVersion.Text });
                if (response.IsSuccessStatusCode) await SettingsStore.SetAsync(db, SentKey, device);
            }
            catch
            {
                // Offline or server problem: nothing to show, try again later.
            }
            finally { _one.Release(); }
        }

        /// <summary>The same for this device after a reinstall; cannot be turned back into the original id.</summary>
        private static string? DeviceCode()
        {
            string? raw = null;
#if WINDOWS
            using (var machine = Microsoft.Win32.RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryView.Registry64))
            using (var key = machine.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography"))
                raw = key?.GetValue("MachineGuid") as string;
#elif ANDROID
            raw = Android.Provider.Settings.Secure.GetString(Android.App.Application.Context.ContentResolver, Android.Provider.Settings.Secure.AndroidId);
#endif
            if (string.IsNullOrWhiteSpace(raw)) return null;
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("lifeos-install-v1:" + raw))).ToLowerInvariant();
        }

        public void Dispose() { _timer?.Dispose(); _http.Dispose(); }
    }
}

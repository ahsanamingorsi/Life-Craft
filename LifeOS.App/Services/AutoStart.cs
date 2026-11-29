namespace LifeOS.App.Services
{
    /// <summary>
    /// "Start with Windows": opens Life Craft minimized after sign-in.
    /// The Store package uses its startup task; the plain build uses a per-user Run entry.
    /// </summary>
    public static class AutoStart
    {
#if WINDOWS
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "LifeCraft";
        /// <summary>Must match the TaskId in Package.appxmanifest.</summary>
        private const string TaskId = "LifeCraftStartup";
        public static bool Supported => true;

        public static async Task<bool> IsEnabledAsync()
        {
            try
            {
                if (PackageInfo.IsStorePackage)
                {
                    var task = await Windows.ApplicationModel.StartupTask.GetAsync(TaskId);
                    return task.State is Windows.ApplicationModel.StartupTaskState.Enabled or Windows.ApplicationModel.StartupTaskState.EnabledByPolicy;
                }
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey);
                return key?.GetValue(ValueName) != null;
            }
            catch { return false; }
        }

        /// <summary>Returns the state after the change. Windows may refuse when the user switched it off in Task Manager.</summary>
        public static async Task<bool> SetAsync(bool enabled)
        {
            try
            {
                if (PackageInfo.IsStorePackage)
                {
                    var task = await Windows.ApplicationModel.StartupTask.GetAsync(TaskId);
                    if (enabled) await task.RequestEnableAsync();
                    else task.Disable();
                }
                else
                {
                    using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
                    if (key != null)
                    {
                        var exe = Environment.ProcessPath;
                        if (!enabled) key.DeleteValue(ValueName, throwOnMissingValue: false);
                        else if (!string.IsNullOrEmpty(exe)) key.SetValue(ValueName, $"\"{exe}\" --minimized");
                    }
                }
            }
            catch { }
            return await IsEnabledAsync();
        }

        /// <summary>Was the app opened by Windows at sign-in?</summary>
        public static bool StartedAtSignIn()
        {
            if (Environment.GetCommandLineArgs().Contains("--minimized")) return true;
            if (!PackageInfo.IsStorePackage) return false;
            try
            {
                return Microsoft.Windows.AppLifecycle.AppInstance.GetCurrent().GetActivatedEventArgs().Kind
                    == Microsoft.Windows.AppLifecycle.ExtendedActivationKind.StartupTask;
            }
            catch { return false; }
        }
#else
        public static bool Supported => false;
        public static Task<bool> IsEnabledAsync() => Task.FromResult(false);
        public static Task<bool> SetAsync(bool enabled) => Task.FromResult(false);
#endif
    }
}

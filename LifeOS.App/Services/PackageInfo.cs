namespace LifeOS.App.Services
{
    /// <summary>Whether this copy runs as an installed Windows package (the Microsoft Store version).</summary>
    public static class PackageInfo
    {
        public static bool IsStorePackage { get; } = Detect();

        private static bool Detect()
        {
#if WINDOWS
            try { return Windows.ApplicationModel.Package.Current.Id != null; }
            catch (InvalidOperationException) { return false; }
#else
            return false;
#endif
        }
    }
}

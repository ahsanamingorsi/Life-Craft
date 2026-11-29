namespace LifeOS.App.Services
{
    public static class AppVersion
    {
        /// <summary>"2.0.0", the same on every platform.</summary>
        public static string Text { get; } = typeof(AppVersion).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";
    }

    /// <summary>Public web addresses of Life Craft, in one place.</summary>
    public static class AppLinks
    {
        public const string Repository = "https://github.com/ahsanamingorsi/Life-Craft";
        public const string Releases = Repository + "/releases";
        public const string License = Repository + "/blob/main/LICENSE";
        public const string Issues = Repository + "/issues";
        /// <summary>Served by GitHub Pages from the docs folder.</summary>
        public const string Privacy = "https://ahsanamingorsi.github.io/Life-Craft/privacy.html";
        public const string Website = "https://ahsanamingorsi.com";
        /// <summary>The install counter (see the counter folder). Empty = nothing is ever sent.</summary>
        public static readonly string Counter = "";
    }
}

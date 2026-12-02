namespace LifeOS.App.Services
{
    /// <summary>Things only the phone app has: home screen widgets, the floating timer window and live notifications.</summary>
    public interface IPhoneFeatures
    {
        /// <summary>False on the PC: nothing of this is shown there.</summary>
        bool Available { get; }

        // ── Widgets ────────────────────────────────────────────────
        /// <summary>The phone can show an "Add to home screen" question for a widget.</summary>
        bool CanPinWidgets { get; }
        bool PinWidget(WidgetKind kind);
        /// <summary>Widgets use the app colour too.</summary>
        void SaveAppColor(string color);

        // ── Floating timer (picture-in-picture) ────────────────────
        bool HasFloatingTimer { get; }
        /// <summary>The window opens by itself when you leave the app while the timer runs.</summary>
        bool FloatAutomatically { get; set; }
        /// <summary>The app is shown as the small floating window right now.</summary>
        bool InFloatingWindow { get; }
        event Action? FloatingChanged;
        void FloatTimer();

        // ── Live notifications (status bar, lock screen, Samsung Now Bar) ──
        bool HasLiveNotifications { get; }
        bool LiveNotificationsAllowed { get; }
        void OpenLiveNotificationSettings();
    }

    public sealed class NoPhoneFeatures : IPhoneFeatures
    {
        public bool Available => false;
        public bool CanPinWidgets => false;
        public bool PinWidget(WidgetKind kind) => false;
        public void SaveAppColor(string color) { }
        public bool HasFloatingTimer => false;
        public bool FloatAutomatically { get => false; set { } }
        public bool InFloatingWindow => false;
        public event Action? FloatingChanged { add { } remove { } }
        public void FloatTimer() { }
        public bool HasLiveNotifications => false;
        public bool LiveNotificationsAllowed => false;
        public void OpenLiveNotificationSettings() { }
    }

    /// <summary>
    /// Something a widget asked the app to open. Kept until the page is ready to show it,
    /// which matters when the tap also starts the app.
    /// </summary>
    public static class LaunchRequests
    {
        /// <summary>What: "page" (Name = address), "form" (Name = form kind), "edit" (Name = task kind, Id) or "timer".</summary>
        public record Request(string What, string Name = "", int Id = 0);

        private static Request? _pending;
        public static event Action? Arrived;

        public static void Add(Request request)
        {
            _pending = request;
            Arrived?.Invoke();
        }

        public static Request? Take() => Interlocked.Exchange(ref _pending, null);
    }
}

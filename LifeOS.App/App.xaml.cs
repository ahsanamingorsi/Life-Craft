namespace LifeOS.App;

public partial class App : Application
{
	public App()
	{
		InitializeComponent();
	}

	protected override Window CreateWindow(IActivationState? activationState)
	{
		var window = new Window(new MainPage()) { Title = "Life Craft", MinimumWidth = 360, MinimumHeight = 480 };
#if WINDOWS
		// The icon near the clock, and "close" keeping the app running for its alarms.
		window.Created += (_, _) =>
		{
			if (window.Handler?.PlatformView is Microsoft.UI.Xaml.Window native) LifeOS.App.WinUI.DesktopShell.Attach(native);
		};
		// Started by "Start with Windows": open minimized so only reminders are active.
		if (LifeOS.App.Services.AutoStart.StartedAtSignIn())
		{
			bool done = false;
			window.Activated += (_, _) =>
			{
				if (done) return;
				done = true;
				if (window.Handler?.PlatformView is Microsoft.UI.Xaml.Window native
					&& native.AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter)
					presenter.Minimize();
			};
		}
#endif
		// While a timer or stopwatch runs, its time is in the window title, so you also see it on the Windows taskbar.
		var timer = IPlatformApplication.Current?.Services.GetService<LifeOS.App.Services.FocusTimer>();
		if (timer != null)
		{
			string lastTitle = "";
			timer.Changed += () =>
			{
				string title = timer.IsActive
					? $"{timer.Display}{(string.IsNullOrWhiteSpace(timer.Label) ? "" : " · " + timer.Label)} - Life Craft"
					: "Life Craft";
				if (title == lastTitle) return;
				lastTitle = title;
				window.Dispatcher.Dispatch(() => window.Title = title);
			};
		}
		return window;
	}
}

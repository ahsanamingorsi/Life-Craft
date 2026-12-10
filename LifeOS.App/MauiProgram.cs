using LifeOS.App.Services;
using LifeOS.Data.Sqlite;
using LifeOS.MVC.Data;
using LifeOS.MVC.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace LifeOS.App;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder.UseMauiApp<App>();

		builder.Services.AddMauiBlazorWebView();

#if ANDROID
		// Allow the camera inside the page (QR scanning for sync).
		Microsoft.AspNetCore.Components.WebView.Maui.BlazorWebViewHandler.BlazorWebViewMapper.AppendToMapping("LifeOSCamera", (handler, view) =>
		{
			handler.PlatformView.Settings.MediaPlaybackRequiresUserGesture = false;
			handler.PlatformView.SetWebChromeClient(new CameraChromeClient());
		});
#endif

		// Local database: one SQLite file per Windows user, in the app's data folder.
		var databasePath = Path.Combine(AppPaths.DataDirectory, SqliteDatabase.FileName);
		builder.Services.AddDbContext<AppDbContext>(options => SqliteDatabase.Configure(options, databasePath));

		// Shared Life Craft logic (same code the website uses).
		builder.Services.AddScoped<TaskService>();
		builder.Services.AddScoped<ProductivityService>();
		builder.Services.AddScoped<DashboardService>();

		// App-wide focus timer.
		builder.Services.AddSingleton<FocusTimer>();
		builder.Services.AddSingleton<AppUi>();

		// Reminders (system notifications).
#if WINDOWS
		builder.Services.AddSingleton<INotifier, WindowsNotifier>();
		builder.Services.AddSingleton<IBackgroundReminders, WindowsBackgroundReminders>();
#elif ANDROID
		builder.Services.AddSingleton<INotifier, AndroidNotifier>();
		builder.Services.AddSingleton<IBackgroundReminders, AndroidBackgroundReminders>();
		builder.Services.AddSingleton<ITimerOngoing, AndroidTimerOngoing>();
#else
		builder.Services.AddSingleton<INotifier, NullNotifier>();
		builder.Services.AddSingleton<IBackgroundReminders, NullBackgroundReminders>();
#endif
		// Full-screen alarms of the daily system.
#if ANDROID
		builder.Services.AddSingleton<IStrictAlarms, AndroidStrictAlarms>();
#elif WINDOWS
		builder.Services.AddSingleton<IStrictAlarms, LifeOS.App.WinUI.WindowsStrictAlarms>();
#else
		builder.Services.AddSingleton<IStrictAlarms, NoStrictAlarms>();
#endif
		builder.Services.AddSingleton<ReminderScheduler>();
		builder.Services.AddSingleton<ReminderService>();

		// Widgets, floating timer and live notifications exist on the phone only.
#if ANDROID
		builder.Services.AddSingleton<IPhoneFeatures, AndroidPhoneFeatures>();
#else
		builder.Services.AddSingleton<IPhoneFeatures, NoPhoneFeatures>();
#endif

		// One-time install count (only if the user allowed it).
		builder.Services.AddSingleton<InstallCounter>();

		// "Update available" for the Android app installed from GitHub.
		builder.Services.AddSingleton<UpdateChecker>();

		// Phone <-> PC sync over Wi-Fi.
		builder.Services.AddSingleton<LifeOS.App.Services.Sync.SyncServer>();
		builder.Services.AddSingleton<LifeOS.App.Services.Sync.SyncClient>();

#if DEBUG
		builder.Services.AddBlazorWebViewDeveloperTools();
		builder.Logging.AddDebug();
#endif

		var app = builder.Build();

		// Create the database on first run, or update it to the newest version.
		using (var scope = app.Services.CreateScope())
			SqliteDatabase.Migrate(scope.ServiceProvider.GetRequiredService<AppDbContext>());

		// Creating it connects widgets and the floating timer to the app's changes.
		app.Services.GetRequiredService<IPhoneFeatures>();

		app.Services.GetRequiredService<ReminderService>().Start();
		// Creating it starts the watch for alarm times.
		app.Services.GetRequiredService<IStrictAlarms>();
		app.Services.GetRequiredService<InstallCounter>().Start();
		app.Services.GetRequiredService<UpdateChecker>().Start();
		_ = app.Services.GetRequiredService<LifeOS.App.Services.Sync.SyncServer>().StartIfEnabledAsync();
		app.Services.GetRequiredService<LifeOS.App.Services.Sync.SyncClient>().StartAuto();

		return app;
	}
}

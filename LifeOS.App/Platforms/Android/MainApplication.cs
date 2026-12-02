using Android.App;
using Android.Content.Res;
using Android.Runtime;

namespace LifeOS.App;

[Application]
public class MainApplication : MauiApplication
{
	public MainApplication(IntPtr handle, JniHandleOwnership ownership)
		: base(handle, ownership)
	{
	}

	protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();

	// For example the phone switching between light and dark: older Android versions need the widgets drawn again.
	public override void OnConfigurationChanged(Configuration newConfig)
	{
		base.OnConfigurationChanged(newConfig);
		Widgets.WidgetUpdater.Request();
	}
}

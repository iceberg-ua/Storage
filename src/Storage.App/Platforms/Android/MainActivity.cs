using System.Globalization;
using Android.App;
using Android.Content.PM;
using Android.OS;
using AndroidX.Core.View;
using Storage.App.Services;

namespace Storage.App;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
	protected override void OnCreate(Bundle? savedInstanceState)
	{
		ApplyLanguage();
		base.OnCreate(savedInstanceState);
		WatchSystemBars();
	}

	// Keeps SystemBars up to date with the space the status bar, the gesture or button bar
	// and any camera cutout take, for the pages that pad themselves by it (VOL-84). Read
	// after each layout pass rather than through a window-insets listener: a view has only
	// one listener, and MAUI sets its own. Rotation, switching between gesture and button
	// navigation, and the first layout all run a layout pass. The keyboard is left out, as
	// MAUI's own page padding leaves it out.
	private void WatchSystemBars()
	{
		if (Window?.DecorView is not { ViewTreeObserver: { } observer } decor)
			return;

		observer.GlobalLayout += (_, _) =>
		{
			if (ViewCompat.GetRootWindowInsets(decor) is not { } insets)
				return;

			var bars = insets.GetInsets(WindowInsetsCompat.Type.SystemBars() | WindowInsetsCompat.Type.DisplayCutout());
			var density = decor.Resources?.DisplayMetrics?.Density ?? 1f;
			SystemBars.Current.Update(new Thickness(
				bars.Left / density, bars.Top / density, bars.Right / density, bars.Bottom / density));
		};
	}

	// The app's text comes from AppResources in the current UI culture. .NET takes that
	// from the phone's language when the process starts, but Android 13 and later also
	// lets the app have a language of its own (Settings › Apps › Storage › Language), and
	// changing it recreates this activity without restarting the process. So the culture
	// is set from the activity's own configuration, which carries the app's language,
	// every time the activity is made, before MAUI builds the window and its pages.
	//
	// Of the phone's languages, the first the app has, as Android itself would choose:
	// with Russian then Ukrainian, Ukrainian rather than English. The languages with an
	// AppResources file, as in locales_config.xml (ResourceTests checks both).
	private static readonly string[] Supported = ["en", "uk", "de"];

	private void ApplyLanguage()
	{
		var configuration = Resources?.Configuration;
		var locale = OperatingSystem.IsAndroidVersionAtLeast(24)
			? configuration?.Locales.GetFirstMatch(Supported) ?? configuration?.Locales.Get(0)
#pragma warning disable CA1422 // Configuration.Locale is the only way below Android 7.
			: configuration?.Locale;
#pragma warning restore CA1422
		if (locale?.ToLanguageTag() is not { Length: > 0 } tag)
			return;

		CultureInfo culture;
		try
		{
			culture = CultureInfo.GetCultureInfo(tag);
		}
		catch (CultureNotFoundException)
		{
			return;
		}

		CultureInfo.DefaultThreadCurrentCulture = culture;
		CultureInfo.DefaultThreadCurrentUICulture = culture;
		CultureInfo.CurrentCulture = culture;
		CultureInfo.CurrentUICulture = culture;
	}
}

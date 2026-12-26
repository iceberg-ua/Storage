using System.Runtime.Versioning;
using Android.Window;

namespace Storage.App;

// Lets the splash animation (drawable/splash_animated.xml) finish. Android takes the splash
// down as soon as the app has drawn its first page, which on a fast phone is halfway through.
// With this set, Android hands the splash over instead, still running and on top of the page,
// and it is ours to remove: after what is left of the animation, with a short fade. A start
// slower than the animation waits for nothing extra. With animations turned off in the
// phone's settings, the wait and the fade are skipped as well.
[SupportedOSPlatform("android31.0")]
internal sealed class SplashExit : Java.Lang.Object, ISplashScreenOnExitAnimationListener
{
	private const long FadeMilliseconds = 150;

	public void OnSplashScreenExit(SplashScreenView view)
	{
		var fade = view.Animate();
		if (fade is null)
		{
			view.Remove();
			return;
		}

		fade.Alpha(0f)
			.SetStartDelay(MillisecondsLeft(view))
			.SetDuration(FadeMilliseconds)
			.WithEndAction(new Java.Lang.Runnable(view.Remove))
			.Start();
	}

	private static long MillisecondsLeft(SplashScreenView view)
	{
		// Neither is there when Android showed the splash without its icon, as it can when
		// the app is started from somewhere other than the launcher.
		if (view.IconAnimationStart is not { } start || view.IconAnimationDuration is not { } duration)
			return 0;

		var total = duration.ToMillis();
		var elapsed = Java.Lang.JavaSystem.CurrentTimeMillis() - start.ToEpochMilli();
		return Math.Clamp(total - elapsed, 0, total);
	}
}
